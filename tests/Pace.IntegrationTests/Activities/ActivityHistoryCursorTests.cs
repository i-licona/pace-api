using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Activities;
using Pace.Domain.Activities;
using Pace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityHistoryCursorTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Mixed_pending_discarded_and_active_history_traverses_once_with_default_and_changed_limits_across_hosts()
    {
        var ct = TestContext.Current.CancellationToken;
        using var keys = new ActivityCursorKeyFixture();
        using var first = new PaceApiFactory(postgres.ConnectionString, settings: keys.Settings);
        var owner = await ActivityTestData.RegisterAsync(first, ct);
        using var writer = owner.Client(first);
        var pending = new List<ActivityProcessingTestData>();
        for (var i = 0; i < 3; i++) pending.Add(await ActivityProcessingTestData.CreateAsync(first, writer));
        await Seed(first, owner, 105);
        var active = await ActivityLifecycleEndpointTests.Start(first, writer, owner);
        var before = await ActivityProcessingTestData.CaptureAsync(first, active.Id);
        using var second = new PaceApiFactory(postgres.ConnectionString, settings: keys.Settings);
        using var reader = owner.Client(second);
        var ids = new List<Guid>();
        string? cursor = null;
        var pageNumber = 0;
        do
        {
            var query = pageNumber == 0 ? "" : "?limit=" + (pageNumber == 1 ? 1 : 100) + "&cursor=" + Uri.EscapeDataString(cursor!);
            using var response = await (pageNumber % 2 == 0 ? writer : reader).GetAsync("/api/v1/activities" + query, ct);
            Assert.Equal(200, (int)response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var items = page.GetProperty("items").EnumerateArray().ToArray();
            if (pageNumber == 0) Assert.Equal(20, items.Length);
            if (pageNumber == 1) Assert.Single(items);
            ids.AddRange(items.Select(x => x.GetProperty("id").GetGuid()));
            cursor = page.GetProperty("nextCursor").GetString();
            Assert.Equal(cursor is not null, page.GetProperty("hasMore").GetBoolean());
            pageNumber++;
        } while (cursor is not null);
        Assert.Equal(109, ids.Count);
        Assert.Equal(109, ids.Distinct().Count());
        await using var scope = second.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var expected = await db.RunningActivities.AsNoTracking().Where(x => x.AthleteId == owner.AthleteId)
            .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        Assert.Equal(expected, ids);
        foreach (var old in pending) Assert.Equal(old.Persisted, await ActivityProcessingTestData.CaptureAsync(second, old.Start.ActivityId));
        Assert.Equal(before, await ActivityProcessingTestData.CaptureAsync(second, active.Id));
    }
    internal static async Task Seed(PaceApiFactory factory,ActivityTestData owner,int count)
    {
        var ct=TestContext.Current.CancellationToken;await using var scope=factory.Services.CreateAsyncScope();var repo=scope.ServiceProvider.GetRequiredService<IActivityRepository>();
        var start=StartActivityEndpointTests.Now().AddHours(-2);
        for(var i=0;i<count;i++)
        {
            var root=RunningActivity.Start(Guid.NewGuid(),owner.AthleteId,start,StartActivityEndpointTests.Now());
            var first=new AcceptedActivityOperation(owner.Identity.IdentityId,Guid.NewGuid(),new(root.Id,ActivityOperationType.Start,1,start),root.CreatedAtUtc,false,ActivitySnapshot.From(root,start),root.Version);
            Assert.True((await repo.SaveNewAsync(root,first,ct)).IsSuccess);
            var old=root.Version;var changes=root.Discard(2,start.AddMinutes(10),StartActivityEndpointTests.Now());
            var last=new AcceptedActivityOperation(owner.Identity.IdentityId,Guid.NewGuid(),new(root.Id,ActivityOperationType.Discard,2,start.AddMinutes(10)),root.UpdatedAtUtc,false,ActivitySnapshot.From(root,start.AddMinutes(10)),root.Version);
            Assert.True((await repo.SaveMutationAsync(root,old,changes,last,ct)).IsSuccess);
        }
    }
    [Fact]
    public async Task Traverses_105_tied_rows_once_across_hosts_and_binds_owner_filters_not_page_size()
    {
        var ct=TestContext.Current.CancellationToken;using var keys=new ActivityCursorKeyFixture();using var first=new PaceApiFactory(postgres.ConnectionString,settings:keys.Settings);
        var owner=await ActivityTestData.RegisterAsync(first,ct);await Seed(first,owner,105);using var a=owner.Client(first);
        using var second=new PaceApiFactory(postgres.ConnectionString,settings:keys.Settings);using var b=owner.Client(second);
        var other=await ActivityTestData.RegisterAsync(first,ct);using var outsider=other.Client(second);
        List<Guid> ids=[];string? cursor=null;var pageNumber=0;string? firstCursor=null;
        do
        {
            var limit=pageNumber==0?20:17;var url="/api/v1/activities?status=Discarded&limit="+limit+(cursor is null?"":"&cursor="+Uri.EscapeDataString(cursor));
            using var response=await (pageNumber%2==0?a:b).GetAsync(url,ct);Assert.Equal(200,(int)response.StatusCode);
            var page=await response.Content.ReadFromJsonAsync<JsonElement>(ct);var items=page.GetProperty("items").EnumerateArray().ToArray();Assert.True(items.Length<=limit);
            ids.AddRange(items.Select(x=>x.GetProperty("id").GetGuid()));cursor=page.GetProperty("nextCursor").GetString();Assert.Equal(cursor is not null,page.GetProperty("hasMore").GetBoolean());
            if(pageNumber==0)firstCursor=cursor;pageNumber++;
        }while(cursor is not null);
        Assert.Equal(105,ids.Count);Assert.Equal(105,ids.Distinct().Count());Assert.Equal(ids.OrderByDescending(id=>id.ToString("N"),StringComparer.Ordinal),ids);
        Assert.NotNull(firstCursor);
        foreach(var pair in new[]{(Client:a,Query:"status=InProgress&cursor="+Uri.EscapeDataString(firstCursor)),(Client:outsider,Query:"status=Discarded&cursor="+Uri.EscapeDataString(firstCursor)),(Client:a,Query:"status=Discarded&cursor="+Uri.EscapeDataString(firstCursor[..^1]+(firstCursor[^1]=='A'?"B":"A")))})
        {
            using var denied=await pair.Client.GetAsync("/api/v1/activities?"+pair.Query,ct);await ProblemContractAssertions.AssertProblem(denied,422,"validation_error");
        }
        using var oversized=await a.GetAsync("/api/v1/activities?cursor="+new string('a',4097),ct);await ProblemContractAssertions.AssertProblem(oversized,400,"invalid_request");
    }
    [Fact]
    public async Task New_host_decrypts_old_and_new_keys_after_certificate_rotation_with_expired_prior_private_key()
    {
        var ct=TestContext.Current.CancellationToken;using var old=new ActivityCursorKeyFixture(expired:true);using var next=new ActivityCursorKeyFixture();
        using var first=new PaceApiFactory(postgres.ConnectionString,settings:old.Settings);var owner=await ActivityTestData.RegisterAsync(first,ct);await Seed(first,owner,3);using var a=owner.Client(first);
        using var response=await a.GetAsync("/api/v1/activities?limit=1",ct);Assert.Equal(200,(int)response.StatusCode);var cursor=(await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("nextCursor").GetString()!;
        var settings=next.Settings;settings["Activities:Cursor:KeyRingPath"]=Path.Combine(old.DirectoryPath,"ring");settings["Activities:Cursor:PreviousDecryptionCertificates:0:Path"]=old.CertificatePath;settings["Activities:Cursor:PreviousDecryptionCertificates:0:Password"]=old.Password;
        using var active=X509CertificateLoader.LoadPkcs12FromFile(next.CertificatePath,next.Password);using var prior=X509CertificateLoader.LoadPkcs12FromFile(old.CertificatePath,old.Password);
        var services=new ServiceCollection();services.AddDataProtection().SetApplicationName("PACE.Tests").PersistKeysToFileSystem(new DirectoryInfo(settings["Activities:Cursor:KeyRingPath"]!)).ProtectKeysWithCertificate(active).UnprotectKeysWithAnyCertificate(active,prior);
        using(var provider=services.BuildServiceProvider())provider.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow,DateTimeOffset.UtcNow.AddDays(90));
        using var second=new PaceApiFactory(postgres.ConnectionString,settings:settings);using var b=owner.Client(second);
        using var oldPage=await b.GetAsync("/api/v1/activities?limit=1&cursor="+Uri.EscapeDataString(cursor),ct);Assert.Equal(200,(int)oldPage.StatusCode);
        var nextCursor=(await oldPage.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("nextCursor").GetString()!;
        using var restarted=new PaceApiFactory(postgres.ConnectionString,settings:settings);using var c=owner.Client(restarted);
        using var newPage=await c.GetAsync("/api/v1/activities?limit=1&cursor="+Uri.EscapeDataString(nextCursor),ct);Assert.Equal(200,(int)newPage.StatusCode);
    }
}
