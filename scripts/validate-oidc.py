#!/usr/bin/env python3
"""Disposable Keycloak protocol smoke test. No credentials or tokens are printed."""
import base64
import hashlib
import http.cookiejar
import json
import secrets
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from html.parser import HTMLParser
from pathlib import Path

IMAGE = 'quay.io/keycloak/keycloak:26.4.7'

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None

class LoginForm(HTMLParser):
    action = None
    def handle_starttag(self, tag, attrs):
        fields = dict(attrs)
        if tag == 'form' and fields.get('id') == 'kc-form-login':
            self.action = fields['action']

def request(url, data=None, token=None, opener=None):
    headers = {'Authorization': 'Bearer ' + token} if token else {}
    payload = None
    if isinstance(data, dict):
        payload = json.dumps(data).encode()
        headers['Content-Type'] = 'application/json'
    elif data is not None:
        payload = urllib.parse.urlencode(data).encode()
        headers['Content-Type'] = 'application/x-www-form-urlencoded'
    req = urllib.request.Request(url, payload, headers)
    return (opener or urllib.request.build_opener()).open(req, timeout=10)

def main():
    password = secrets.token_urlsafe(24)
    admin_password = secrets.token_urlsafe(24)
    name = 'pace-spec002-oidc-' + secrets.token_hex(4)
    redirect = 'http://127.0.0.1:54321/callback'
    realm = {
        'realm': 'pace-smoke', 'enabled': True, 'sslRequired': 'none',
        'clientScopes': [{'name': n, 'protocol': 'openid-connect', 'attributes': {'include.in.token.scope': 'true'}} for n in ['pace.identity.register', 'pace.identity.read']],
        'clients': [{'clientId': 'pace-flutter', 'enabled': True, 'publicClient': True,
            'standardFlowEnabled': True, 'implicitFlowEnabled': False, 'directAccessGrantsEnabled': False,
            'serviceAccountsEnabled': False, 'redirectUris': [redirect],
            'attributes': {'pkce.code.challenge.method': 'S256'},
            'defaultClientScopes': ['pace.identity.register', 'pace.identity.read'],
            'protocolMappers': [{'name': 'pace-audience', 'protocol': 'openid-connect', 'protocolMapper': 'oidc-audience-mapper',
                'config': {'included.custom.audience': 'pace-api', 'access.token.claim': 'true', 'id.token.claim': 'false'}}]}],
        'users': [{'username': 'smoke', 'enabled': True, 'emailVerified': True, 'email': 'smoke@example.test',
            'firstName': 'Smoke', 'lastName': 'Test', 'credentials': [{'type': 'password', 'value': password, 'temporary': False}]}]
    }
    with tempfile.TemporaryDirectory(prefix='pace-oidc-') as directory:
        path = Path(directory) / 'realm.json'
        path.write_text(json.dumps(realm))
        path.chmod(0o644)
        created = False
        try:
            subprocess.run(['docker', 'run', '-d', '--rm', '--name', name, '-p', '127.0.0.1::8080',
                '-e', 'KC_BOOTSTRAP_ADMIN_USERNAME=smoke-admin', '-e', 'KC_BOOTSTRAP_ADMIN_PASSWORD=' + admin_password,
                '-v', str(path) + ':/opt/keycloak/data/import/realm.json:ro', IMAGE, 'start-dev', '--import-realm'], check=True, stdout=subprocess.DEVNULL)
            created = True
            binding = subprocess.check_output(['docker', 'port', name, '8080/tcp'], text=True).strip()
            origin = 'http://' + binding
            issuer = origin + '/realms/pace-smoke'
            for _ in range(120):
                try:
                    with request(issuer + '/.well-known/openid-configuration') as response:
                        metadata = json.load(response)
                    break
                except (OSError, urllib.error.URLError):
                    time.sleep(1)
            else:
                raise RuntimeError('Disposable provider did not become ready.')
            assert metadata['issuer'] == issuer
            def authorize(verifier):
                challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b'=').decode()
                state, nonce = secrets.token_urlsafe(24), secrets.token_urlsafe(24)
                # Browsers treat localhost/loopback as trustworthy for Secure cookies; this harness only targets its local container.
                browser = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar(http.cookiejar.DefaultCookiePolicy(secure_protocols=("https", "http")))), NoRedirect())
                query = urllib.parse.urlencode({'client_id': 'pace-flutter', 'redirect_uri': redirect, 'response_type': 'code',
                    'scope': 'openid pace.identity.register pace.identity.read', 'code_challenge': challenge, 'code_challenge_method': 'S256', 'state': state, 'nonce': nonce})
                with request(metadata['authorization_endpoint'] + '?' + query, opener=browser) as response:
                    form = LoginForm(); form.feed(response.read().decode())
                assert form.action
                try:
                    request(form.action, [('username', 'smoke'), ('password', password)], opener=browser)
                except urllib.error.HTTPError as response:
                    if response.code not in (302, 303):
                        body = response.read().decode()
                        from re import sub
                        text = sub('<[^>]+>', ' ', body)
                        known = [phrase for phrase in ['Cookie not found', 'Invalid username or password', 'Invalid request', 'Session not found', 'HTTPS required', 'Missing parameter', 'Invalid parameter'] if phrase.lower() in text.lower()]
                        raise RuntimeError('Provider login rejected: HTTP ' + str(response.code) + '; recognized errors: ' + ', '.join(known))
                    callback = urllib.parse.parse_qs(urllib.parse.urlparse(response.headers['Location']).query)
                else:
                    raise AssertionError('Login must redirect to registered native callback.')
                assert callback['state'] == [state]
                return callback['code'][0], nonce
            verifier = secrets.token_urlsafe(48)
            code, nonce = authorize(verifier)
            with request(metadata['token_endpoint'], [('grant_type', 'authorization_code'), ('client_id', 'pace-flutter'),
                ('code', code), ('redirect_uri', redirect), ('code_verifier', verifier)]) as response:
                tokens = json.load(response)
            def payload(token):
                encoded = token.split('.')[1]
                return json.loads(base64.urlsafe_b64decode(encoded + '=' * (-len(encoded) % 4)))
            access, identity = payload(tokens['access_token']), payload(tokens['id_token'])
            assert access['iss'] == issuer and access['azp'] == 'pace-flutter' and access['typ'] == 'Bearer'
            assert 'pace-api' in ([access['aud']] if isinstance(access['aud'], str) else access['aud'])
            assert {'pace.identity.register', 'pace.identity.read'} <= set(access['scope'].split())
            assert identity['nonce'] == nonce
            bad_code, _ = authorize(secrets.token_urlsafe(48))
            try:
                request(metadata['token_endpoint'], [('grant_type', 'authorization_code'), ('client_id', 'pace-flutter'),
                    ('code', bad_code), ('redirect_uri', redirect), ('code_verifier', secrets.token_urlsafe(48))])
            except urllib.error.HTTPError as response:
                assert response.code == 400
            else:
                raise AssertionError('Wrong PKCE verifier was accepted.')
            with request(metadata['jwks_uri']) as response:
                old_keys = {key['kid'] for key in json.load(response)['keys']}
            with request(origin + '/realms/master/protocol/openid-connect/token', [('grant_type', 'password'),
                ('client_id', 'admin-cli'), ('username', 'smoke-admin'), ('password', admin_password)]) as response:
                admin = json.load(response)['access_token']
            # Password grant is restricted to disposable provider administration, never the Flutter client/API.
            with request(origin + '/admin/realms/pace-smoke', token=admin) as response:
                realm_id = json.load(response)['id']
            with request(origin + '/admin/realms/pace-smoke/components', {'name': 'smoke-rotation', 'parentId': realm_id,
                'providerId': 'rsa-generated', 'providerType': 'org.keycloak.keys.KeyProvider',
                'config': {'priority': ['200'], 'algorithm': ['RS256'], 'keySize': ['2048'], 'active': ['true'], 'enabled': ['true']}}, token=admin) as response:
                assert response.status == 201
            with request(metadata['jwks_uri']) as response:
                rotated_keys = {key['kid'] for key in json.load(response)['keys']}
            assert rotated_keys - old_keys
            print('PASS: disposable Keycloak discovery, public-client code flow, state/nonce, S256 verifier rejection, API audience/scopes/token profile and JWKS rollover.')
            print('Protocol harness only: native Flutter OS browser/deep-link/secure-storage verification belongs to the mobile app.')
        finally:
            if created:
                subprocess.run(['docker', 'stop', name], check=True, stdout=subprocess.DEVNULL)

if __name__ == '__main__':
    main()
