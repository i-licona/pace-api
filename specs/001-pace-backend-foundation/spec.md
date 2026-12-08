# Feature Specification: PACE Backend Foundation

**Feature Branch**: `001-pace-backend-foundation`

**Created**: 2026-11-04

**Status**: Draft

**Input**: User description: SPEC-001, PACE Backend Foundation (attached)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Run and inspect the backend (Priority: P1)

Como desarrollador, quiero iniciar el backend desde un checkout limpio y comprobar su estado para saber que la base de la aplicación está operativa.

**Why this priority**: Sin una aplicación ejecutable y diagnósticos básicos, las demás capacidades de la fundación no se pueden demostrar ni utilizar.

**Independent Test**: Seguir la documentación desde un entorno limpio, iniciar la API y verificar liveness, readiness e información del sistema.

**Acceptance Scenarios**:

1. **Given** un checkout limpio y la configuración documentada, **When** el desarrollador inicia el backend, **Then** la API arranca y `GET /health/live` responde correctamente sin depender de PostgreSQL.
2. **Given** PostgreSQL disponible, **When** el desarrollador consulta readiness e información del sistema, **Then** readiness confirma la dependencia y la información identifica PACE, su versión y estado sin revelar datos sensibles.
3. **Given** el backend ejecutándose en desarrollo, **When** el desarrollador consulta la documentación de la API, **Then** encuentra el contrato disponible; en producción no se expone por defecto.

---

### User Story 2 - Preparar y verificar la persistencia (Priority: P2)

Como desarrollador, quiero levantar la dependencia de datos, comprobar su disponibilidad y administrar cambios del esquema de forma controlada para preparar los próximos módulos.

**Why this priority**: La persistencia relacional y geoespacial es una dependencia central de las futuras capacidades, aunque este incremento no incorpora datos deportivos.

**Independent Test**: Iniciar el servicio de datos con el entorno local documentado, verificar PostgreSQL y PostGIS, ejecutar las operaciones de migración documentadas y confirmar que readiness refleja la conectividad.

**Acceptance Scenarios**:

1. **Given** Docker disponible, **When** el desarrollador inicia el entorno local, **Then** PostgreSQL con PostGIS informa disponibilidad y conserva sus datos al reiniciarse.
2. **Given** una configuración válida de conexión, **When** la API verifica readiness, **Then** informa que la dependencia está disponible; si la conexión falla, readiness informa que no está lista.
3. **Given** un cambio de esquema aprobado, **When** el desarrollador sigue la documentación, **Then** puede crear, inspeccionar, aplicar y generar un script de migración sin que producción aplique migraciones automáticamente al arrancar.
4. **Given** una ejecución de pruebas de integración, **When** se comprueba persistencia o funcionalidad geoespacial, **Then** se utiliza PostgreSQL real con PostGIS y no un proveedor en memoria.

---

### User Story 3 - Mantener límites y diagnosticar fallos (Priority: P3)

Como equipo de desarrollo, queremos verificar automáticamente los límites arquitectónicos y obtener errores y señales operativas consistentes para cambiar la fundación con confianza.

**Why this priority**: Las reglas de dependencia, pruebas, observabilidad y documentación evitan que la estructura inicial se degrade al añadir capacidades.

**Independent Test**: Ejecutar las pruebas unitarias, de integración y de arquitectura, comprobar una respuesta de error Problem Details y revisar los resultados del pipeline de CI.

**Acceptance Scenarios**:

1. **Given** la solución y sus pruebas, **When** una referencia viola un límite arquitectónico prohibido, **Then** la comprobación de arquitectura falla e identifica la violación.
2. **Given** un error inesperado en una solicitud, **When** la API lo procesa, **Then** responde con Problem Details sin exponer stack traces en producción y registra información correlacionable sin datos sensibles.
3. **Given** un cambio propuesto a una decisión arquitectónica significativa, **When** se prepara para implementación, **Then** su decisión, alternativas y consecuencias quedan documentadas.
4. **Given** un cambio enviado al repositorio, **When** se ejecuta CI, **Then** se restauran dependencias, se compila y se ejecutan las suites requeridas.

### Edge Cases

- La configuración de conexión falta, está mal formada o contiene credenciales inválidas: la aplicación no debe aparentar estar lista y no debe registrar secretos.
- PostgreSQL está disponible pero PostGIS no está habilitado: la verificación geoespacial debe detectarlo y reportarlo como fallo verificable.
- PostgreSQL deja de estar disponible después de iniciar la API: readiness debe reflejar la indisponibilidad sin afectar la respuesta de liveness.
- Una excepción inesperada ocurre en producción: la respuesta no incluye stack trace, secretos ni detalles internos sensibles.
- Una solicitud no supera la validación: se devuelve un error consistente antes de invocar el caso de uso.
- Se solicita OpenAPI en producción: permanece deshabilitado por defecto salvo configuración explícita aprobada.
- Se inicia el entorno desde macOS o Linux: los pasos documentados y los contenedores deben seguir siendo utilizables.
- No existe todavía un agregado que requiera persistencia: no se crean repositorios vacíos ni modelos de negocio anticipados.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: La solución MUST mantener separados los proyectos productivos de Domain, Application, Infrastructure y API. Conforme a la constitución activa y al [ADR-0001](../../docs/adr/0001-pace-project-naming.md), sus nombres serán `Pace.Domain`, `Pace.Application`, `Pace.Infrastructure` y `Pace.Api`.
- **FR-002**: Las dependencias MUST apuntar hacia las capas internas: Domain no depende de otras capas; Application depende únicamente de Domain entre los proyectos PACE; Infrastructure implementa contratos internos; API compone la aplicación. Se prohíben dependencias circulares.
- **FR-003**: El dominio MUST establecer convenciones para identidad de entidades, raíces de agregado, objetos de valor inmutables con igualdad por valor, eventos de dominio inmutables y excepciones de dominio sin conceptos HTTP. No se impondrá una clase base sin necesidad.
- **FR-004**: La aplicación MUST establecer separación conceptual entre Commands y Queries y organizar los futuros casos de uso por capacidad. Los handlers permanecerán independientes de HTTP e Infrastructure; no se requiere una biblioteca mediadora.
- **FR-005**: La aplicación MUST validar solicitudes mediante FluentValidation, mantener las invariantes dentro del dominio y representar resultados y errores de uso sin códigos HTTP. No se crearán abstracciones sin un consumidor real.
- **FR-006**: La persistencia MUST utilizar PostgreSQL y quedar preparada para PostGIS y NetTopologySuite. La configuración de conexión se obtiene de configuración externa, sin credenciales versionadas o hardcodeadas.
- **FR-007**: La integración de persistencia MUST mantener DbContext exclusivamente en Infrastructure, configurar mapeos fuera de las entidades de dominio y versionar migraciones. La documentación MUST explicar cómo crearlas, inspeccionarlas, aplicarlas y generar scripts; producción no las aplica automáticamente al iniciar.
- **FR-008**: Los repositorios concretos MUST añadirse solo cuando exista un agregado que requiera persistencia. No se introduce un repositorio genérico ni una abstracción de Unit of Work que duplique las capacidades de persistencia existentes.
- **FR-009**: La API MUST usar endpoints Minimal API ligeros, sin lógica de negocio ni acceso directo a DbContext. Los endpoints de negocio futuros se ubicarán bajo `/api/v1`; en este incremento no se implementan endpoints de negocio.
- **FR-010**: La API MUST exponer `GET /health/live`, `GET /health/ready` y `GET /api/v1/system/info`. Liveness verifica únicamente el proceso; readiness verifica PostgreSQL; la información devuelve `application: PACE`, `version: 1.0.0` y `status: Running` sin datos sensibles.
- **FR-011**: Los errores HTTP MUST utilizar respuestas RFC 9457 Problem Details cuando corresponda. El manejo global no expondrá stack traces ni detalles internos sensibles en producción, y mapeará consistentemente errores de aplicación y dominio.
- **FR-012**: La API MUST generar documentación OpenAPI, disponible en desarrollo y deshabilitada por defecto en producción.
- **FR-013**: La capa HTTP MUST validar solicitudes antes de invocar casos de uso y quedar preparada para integrar autenticación JWT y autorización posteriormente. Este incremento no implementa autenticación ficticia ni emite tokens.
- **FR-014**: La aplicación MUST utilizar logging estructurado, contexto de correlación por solicitud e instrumentación OpenTelemetry para solicitudes HTTP, cliente HTTP, métricas del runtime y operaciones de persistencia cuando exista instrumentación compatible. No se registran secretos, tokens, contraseñas, coordenadas GPS completas ni información personal innecesaria.
- **FR-015**: El entorno MUST ofrecer una imagen Docker multi-stage y un Compose local con API y PostgreSQL/PostGIS, volumen persistente y health check de PostgreSQL. La API también podrá ejecutarse desde el host; la configuración de ejemplo no contendrá secretos. El entorno será compatible con macOS con Docker Desktop y despliegues Linux.
- **FR-016**: La solución MUST incluir pruebas unitarias que no requieran PostgreSQL, pruebas de integración con Testcontainers y PostgreSQL real, y pruebas de arquitectura que verifiquen las dependencias permitidas, la ausencia de ciclos y que endpoints no dependan directamente de DbContext.
- **FR-017**: Las pruebas de integración MUST verificar conectividad, disponibilidad de PostGIS, readiness, información del sistema y respuestas Problem Details. Las suites requeridas deben poder ejecutarse mediante `dotnet test`.
- **FR-018**: CI MUST ejecutar restauración, compilación y pruebas unitarias, de integración y de arquitectura.
- **FR-019**: La documentación técnica MUST explicar arquitectura, responsabilidades, configuración, migraciones, pruebas y ejecución desde un entorno limpio. Las decisiones arquitectónicas significativas MUST contar con ADR que incluya contexto, decisión, alternativas, consecuencias y estado.
- **FR-020**: Las operaciones de acceso a datos MUST ser asíncronas y admitir cancelación cuando corresponda. La API no dependerá de estado de sesión almacenado exclusivamente en memoria del proceso.
- **FR-021**: Este incremento MUST limitarse a la fundación. No implementará registro, autenticación, contraseñas, CRUD deportivo, GPS, procesamiento de recorridos, estadísticas, funciones sociales, Redis, Kafka, RabbitMQ, microservicios ni Kubernetes.

### Key Entities *(include if feature involves data)*

- **Servicio PACE**: La aplicación ejecutable, identificada por nombre, versión y estado público no sensible.
- **Estado de salud**: Resultado operativo separado para disponibilidad del proceso y disponibilidad de dependencias requeridas.
- **Configuración de persistencia**: Parámetros externos necesarios para conectarse al servicio de datos; los secretos no forman parte de respuestas ni registros.
- **Problema de API**: Representación estandarizada y segura de un error HTTP, con tipo, título, estado y detalle no sensible.
- **Migración de esquema**: Cambio de estructura de datos versionado que puede inspeccionarse y aplicarse de forma controlada.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Un desarrollador que parte de un entorno limpio puede seguir la documentación y obtener una respuesta satisfactoria de liveness en 15 minutos o menos.
- **SC-002**: El 100% de las capacidades HTTP requeridas (liveness, readiness e información del sistema) tienen comprobaciones automatizadas para sus resultados correctos y sus fallos relevantes.
- **SC-003**: El 100% de las suites obligatorias termina correctamente en CI cuando el cambio cumple los límites y criterios de aceptación.
- **SC-004**: La indisponibilidad de PostgreSQL se refleja en readiness, mientras liveness sigue representando exclusivamente la disponibilidad del proceso.
- **SC-005**: En producción, el 100% de los errores inesperados comprobados omite stack traces y datos sensibles de las respuestas y registros.
- **SC-006**: Una persona nueva en el proyecto puede localizar en la documentación cómo configurar la ejecución local, administrar migraciones, ejecutar pruebas y entender las dependencias entre capas sin instrucciones externas al repositorio.

## Assumptions

- Las decisiones técnicas expresamente incluidas en SPEC-001 son restricciones de entrada, no una invitación a añadir dependencias o funcionalidades fuera del alcance.
- La convención de nombres `Pace.*` fue aprobada mediante la enmienda 1.1.0 de la constitución y se documenta en ADR-0001.
- La versión inicial de la información del sistema es `1.0.0` y la respuesta indica `Running` mientras la API está operativa.
- Las operaciones de migración son explícitas y controladas por el desarrollador u operador; no se ejecutan automáticamente en cada inicio de producción.
- No se requiere ningún agregado de negocio persistible en este incremento; la persistencia se prepara sin crear repositorios vacíos.
- PostgreSQL con PostGIS es una dependencia requerida para readiness; liveness no depende de ella.
- La autenticación real, la autorización de negocio y todas las capacidades deportivas se especificarán en incrementos posteriores.
