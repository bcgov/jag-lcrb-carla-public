# Public portal backend: developer guide

## Contents

- [Overview](#overview)
- [Current state](#current-state)
- [Prerequisites](#prerequisites)
- [Environment](#environment)
- [Make targets](#make-targets)
- [Health endpoints](#health-endpoints)
- [Shared integration library](#shared-integration-library)
- [Dataverse access](#dataverse-access)
- [Example: read Dataverse data in a module](#example-read-dataverse-data-in-a-module)
- [Add another library client](#add-another-library-client)
- [File manager client](#file-manager-client)
- [Errors, correlation ID and security headers](#errors-correlation-id-and-security-headers)
- [Add an endpoint](#add-an-endpoint)
- [Feature flags](#feature-flags)
- [Write tests with the shared setup](#write-tests-with-the-shared-setup)
- [Logging](#logging)
- [Layout](#layout)
- [Architecture rules enforced by tests](#architecture-rules-enforced-by-tests)
- [Code style](#code-style)
- [Adding a module or integration](#adding-a-module-or-integration)
- [Common issues](#common-issues)

## Overview

.NET 10 service for the new LCRB public portal: a modular monolith with one project per business module, one project per integration adapter, and `Portal.Host` as the only composition root.

The code is in `lcrb-public-portal/backend/`. The production image is `mcr.microsoft.com/dotnet/aspnet:10.0`, running as the non-root `app` user on port 8080.

Keep this guide up to date as part of each change: setup, Make targets, ports, layout and the current state below.

## Current state

Update this section as modules and adapters are built.

| Area | State |
|---|---|
| Host | Starts, composes every module and integration, serves the health endpoints and the internal cache clear endpoint; writes the OpenAPI contract; structured request logs, Splunk when configured; problem details, correlation ID and security headers; stops when a required setting is missing or wrong |
| Modules (10) | Project, empty layer folders and an empty `<Name>Module` registration |
| Integrations (9) | Project and an empty `<Name>Module` registration. Dataverse is built: see [Dataverse access](#dataverse-access). Documents has the generated file manager client only: see [File manager client](#file-manager-client) |
| Host folders `Authentication` and `Authorisation` | Empty |
| Platform | `OutboundCallTimingHandler` (not yet attached to any client), the data port in `Data/`, the error responses in `Http/` and the feature flags in `Features/` |
| SharedKernel | `Error` and `Result` |
| Code style | `.editorconfig` (file-scoped namespaces and no unused `using`, enforced in the build); CSharpier format check in `make public-be-test` |
| Local run | Development environment for `make public-be-dev` and both containers; live-reload container with `dotnet watch` |
| Tests | Shared fakes, test host and test users (see [Write tests with the shared setup](#write-tests-with-the-shared-setup)); architecture tests; health tests in the unit (JSON writer), integration (endpoints) and contract (field names) projects; contract and endpoint rule tests (see [Add an endpoint](#add-an-endpoint)); logging tests in the unit (Splunk switch, levels, endpoint, timing handler) and integration (request line, no personal data) projects |
| CI | `ci-cllc-public-api-gha.yml`: checks job (CSharpier check, all tests), then image `public-portal-backend` with `VERSION=1.0.<run_number>` |
| Integration library | Dataverse uses the client of the shared library. The other library clients are not referenced yet: see [Shared integration library](#shared-integration-library) |
| OpenAPI contract | `contracts/portal-api-v1.json`. It has one endpoint, `GET /v1/features`. The Postman collection is `docs/postman/portal-api.postman_collection.json` |
| Auth | Not started |

## Prerequisites

- .NET 10 SDK (10.0.300 or later feature band; pinned by `backend/global.json`, which overrides the legacy SDK 8 pin in the repository root `global.json`).
- Docker with compose, for the containers.
- CSharpier, a local dotnet tool pinned in `backend/dotnet-tools.json`. The Make targets run `dotnet tool restore` first, so no global install is needed.

## Environment

Copy `backend/.env.example` to `backend/.env` to change the defaults. Both local containers read all settings in `backend/.env`. `make public-be-dev` does not read this file: export the settings in your shell.

The backend stops at start-up when a setting is wrong. See [Common issues](#common-issues).

| Variable | Default | Use |
|---|---|---|
| `PUBLIC_BE_PORT` | 8200 | Host port of the `api` container |
| `PUBLIC_BE_DEV_PORT` | 8210 | Host port of the live-reload `dev` container |
| `PUBLIC_BE_ENVIRONMENT` | Development | `ASPNETCORE_ENVIRONMENT` of both local containers. The image default stays Production. Set `Production` to see the JSON log format |
| `DEPLOYMENT_TIER` | Not set | Loads `appsettings.{DEPLOYMENT_TIER}.json`. The current secrets workflow sets it from the namespace name. A namespace whose secret was made before that has no value, and then uses `appsettings.json` and `appsettings.{ASPNETCORE_ENVIRONMENT}.json` only. Not needed locally |
| `DYNAMICS_NATIVE_ODATA_URI` (or `DYNAMICS_ODATA_URI`), `DYNAMICS_AAD_TENANT_ID`, `DYNAMICS_APP_REG_CLIENT_ID`, `DYNAMICS_APP_REG_CLIENT_KEY` | Not set | Dataverse connection, the same keys as the legacy services. Set in OpenShift from the deployment secret. Required when `DEPLOYMENT_TIER` is set: the backend stops and names each missing setting. The URL must be an `https` address. With no tier they are optional, and Dataverse is Degraded. For the live tests, export them in your shell |
| `MANAGEMENT_PORT` | Not set (8081 in the image) | Port of the internal endpoints, such as the cache clear. The image listens on 8080 and 8081 (`ASPNETCORE_HTTP_PORTS`). No Service, route or proxy uses 8081. Not set: the internal endpoints are not mapped |
| `Dataverse__CacheMinutes`, `Dataverse__MaxRetries`, `Dataverse__RetryDelaySeconds` | 60, 3, 2 | Reference data cache time, and the retry limits of the Dataverse client for throttled calls. Defaults in `appsettings.json`. The backend does not start when a value is out of range |
| `SPLUNK_COLLECTOR_URL`, `SPLUNK_TOKEN`, `SPLUNK_CHANNEL` | Not set | Splunk HTTP Event Collector. The sink is on when the URL and the token are both set. The backend stops when only one of them is set. Set in OpenShift from the deployment secret |
| `FeatureManagement__AiAssistant` | `false` in `appsettings.json`, `true` in `appsettings.Development.json` (local runs and the dev tier) | Feature flag: `true` or `false`. The backend stops for any other text. See [Feature flags](#feature-flags) |

`make public-be-dev` takes Development and port 5200 from `src/Portal.Host/Properties/launchSettings.json`.

Tests use Microsoft.Testing.Platform, opted in through `global.json`, so run them with `dotnet test --solution Portal.slnx` or `dotnet test --project <test project>`.

## Make targets

Run from `lcrb-public-portal/`, where the `Makefile` is.

| Target | What it does |
|---|---|
| `make public-be-build` | Builds `Portal.slnx`; warnings are errors |
| `make public-be-format` | Formats all files with CSharpier |
| `make public-be-test` | CSharpier check, then builds and runs all test projects, including the architecture tests |
| `make public-be-contract` | Writes `contracts/portal-api-v1.json` from the code. Run it after each endpoint change |
| `make public-be-dev` | `dotnet run` of `Portal.Host` on http://localhost:5200, in Development |
| `make public-be-dev-up` | Starts the live-reload container on http://localhost:8210 (`PUBLIC_BE_DEV_PORT`): `dotnet watch` with polling, the source bind-mounted, build output and NuGet packages in volumes; waits until healthy |
| `make public-be-up` | Builds and starts the release-image container on http://localhost:8200 (`PUBLIC_BE_PORT`), in Development; waits until healthy |
| `make public-be-down` | Stops both containers |
| `make public-scan` | Shows the known vulnerabilities in the backend and frontend packages. Fails on a high or critical one. Run it before each release and when a package changes. See [Scan the packages for vulnerabilities](./frontend-developer-guide.md#scan-the-packages-for-vulnerabilities) |

## Health endpoints

All anonymous, JSON (`status`, `totalDuration`, `entries` keyed by check name with `status`, `duration`, `description`, `data`, `tags`).

| Path | Checks run | Use |
|---|---|---|
| `/healthz/live` | None; 200 while the process is up | Liveness probe and the compose healthcheck |
| `/healthz/ready` | Checks tagged `ready` | Readiness probe; 503 when any is unhealthy |
| `/healthz` | All registered checks | Overall status; 503 when any is unhealthy |
| `/hc/live`, `/hc/ready` | Same as `/healthz/live` and `/healthz/ready` | Legacy probe paths still used by the deployment manifests |

The `self` check returns the build version in `data.version`. The `Dockerfile` takes it from the `VERSION` build argument (default `1.0.0`), for example `docker build --build-arg VERSION=1.0.42 -f lcrb-public-portal/backend/Dockerfile .` from the repository root.

Adapters add their dependency checks with the `ready` tag (`HealthEndpoints.ReadyTag`, or the text `ready` in an integration).

The `dataverse` check:

| State | When | HTTP |
|---|---|---|
| Healthy | Settings exist and the client is ready | 200 |
| Degraded | A `DYNAMICS_*` setting is missing and there is no `DEPLOYMENT_TIER` (local runs, tests). The framework logs a Warning for each probe | 200 |
| Unhealthy | Settings exist and the client is not ready, or it failed to start. The backend makes a new client at most once a minute, so the check recovers without a restart | 503 |

The check reads the client state only. It makes no call to Dataverse.

The frontend nginx proxies `/api/` to the backend and strips the prefix, so `https://<frontend-route>/api/healthz` returns this `/healthz` report. That is the way to check the backend in OpenShift, where it has no Route.

## Shared integration library

The folder `cllc-interfaces` has the clients that all services in the repository share. The backend uses the library in place. There is no package and no copy.

```
Module repository
  -> IRecordStore                    port, Portal.Platform
  -> RecordStore                     Portal.Integrations.Dataverse
  -> DataverseConnection             makes the client on first use, and again after a failure
  -> SharedDataverseClient           small subclass that gives access to the connection
  -> DataverseClient                 cllc-interfaces/Dynamics-Dataverse
```

Rules:

- Only the integration projects reference the library. The architecture tests check this.
- Do not change the existing methods of the library. Other services use them. Additions only.
- Do not call the methods of the library `DataverseClient`. They read all columns. Use `IRecordStore`.
- Do not make a `ServiceClient` in the backend. An architecture test checks this.

.NET versions:

- The library targets .NET 8 and the backend targets .NET 10. A .NET 10 project can reference a .NET 8 project, and the library then runs on the .NET 10 runtime. You need only the .NET 10 SDK.
- The settings in `backend/Directory.Build.props` and `backend/Directory.Packages.props` do not apply to the library. Its build warnings do not stop the backend build. You see them only when the library compiles.
- The version of the Dataverse client package comes from the library. `Directory.Packages.props` sets only the patched versions of two packages that it brings.

Containers and CI:

- The build context is the repository root, not `backend/`. To build by hand, run `docker build -f lcrb-public-portal/backend/Dockerfile .` from the repository root.
- `Dockerfile.dockerignore` lists the only folders that Docker can read. Docker uses it in place of the `.dockerignore` file of the context folder.
- A change in `cllc-interfaces/` or `file-manager-service/Protos/` starts the backend CI workflow.

## Dataverse access

Modules read and write Dataverse data through the Platform port `IRecordStore` (`src/Portal.Platform/Data/`). A module repository builds a `RecordQuery` and maps the returned `Record` rows to its own types. The Dataverse integration implements the port. Modules never use Dataverse types.

| Need | Use |
|---|---|
| Read rows | `QueryAsync(new RecordQuery(table, columns...).Where(...).Join(...))`. Name the columns: a query with no columns fails. A query with joins is one FetchXML request. A read with more than one page (5000 rows) fails: use `Take` or a narrower filter |
| Read reference data | `QueryCachedAsync(query)`. Use it for fixed reference queries only: the cache key is the query. Rows stay for `Dataverse:CacheMinutes`. Expired rows are removed when a new entry is added |
| Read choice options | `GetOptionsAsync(table, column)`. Cached like reference data |
| Create one record | `CreateAsync(record)`. Set `Record.Id`. A repeat of the same create succeeds: on a duplicate fault the backend reads the row by ID, and throws the fault when the row does not exist |
| Create or update many records | `CreateManyAsync` or `UpdateManyAsync`. One table for each call. Uses `CreateMultiple` or `UpdateMultiple` when the table supports them, else one transaction for each batch of 1000 |

Conditions: `Equal`, `In`, `Null`, `NotNull`, `Between`. Values: `string`, `bool`, numbers, `DateTime` (UTC or local, sent as UTC in whole seconds; an unspecified kind fails), `Guid`, `RecordLink` (lookup), `OptionValue` (choice), `MoneyValue`. Joined columns come back as `alias.column`.

Rules:

- Do not call `IRecordStore` inside a loop. Use `In` for many keys and the bulk writes for many records.
- The Dataverse client retries throttled calls itself and waits for the `Retry-After` time. `Dataverse:MaxRetries` and `Dataverse:RetryDelaySeconds` set its limits.

Clear the reference data cache without a restart:

```bash
oc port-forward <backend-pod> 8081:8081
curl -X POST http://localhost:8081/internal/reference-data/cache/clear
```

The endpoint answers only on the management port (`MANAGEMENT_PORT`, 8081 in the image). It checks the port of the connection, not the Host header. On port 8080, and so through the frontend proxy at `/api/...`, it returns 404. Only people with OpenShift access can reach port 8081. The cache is in the memory of each pod, so call each pod.

Check it locally after `make public-be-up` (the container does not publish 8081):

```bash
docker exec lcrb-public-portal-backend-api-1 bash -c "exec 3<>/dev/tcp/127.0.0.1/8081 && printf 'POST /internal/reference-data/cache/clear HTTP/1.0\r\nContent-Length: 0\r\n\r\n' >&3 && head -1 <&3"
```

Run the live read-only tests against the dev Dataverse: export the four `DYNAMICS_*` settings in your shell, then run from `backend/`:

```bash
dotnet test --project tests/Portal.IntegrationTests -- --filter-trait "Category=Live"
```

Without the settings, these tests are skipped.

## Example: read Dataverse data in a module

This example reads the active licence types in the `ReferenceData` module. Use the same steps for each new read.

1. Find the table and column names. Open `cllc-interfaces/Dynamics-Dataverse/Generated/Entities/<table>.cs`. The names are in the `AttributeLogicalNameAttribute` lines. The choice values are in `Generated/OptionSets/`. Copy the names only: modules cannot use these classes.

2. Add the domain type in `Domain/LicenceType.cs`:

   ```csharp
   namespace Portal.ReferenceData.Domain;

   internal sealed record LicenceType(Guid Id, string Name);
   ```

3. Add the port in `Application/Ports/ILicenceTypeRepository.cs`:

   ```csharp
   using Portal.ReferenceData.Domain;

   namespace Portal.ReferenceData.Application.Ports;

   internal interface ILicenceTypeRepository
   {
       Task<IReadOnlyList<LicenceType>> ListActiveAsync(CancellationToken cancellationToken);
   }
   ```

4. Add the mapping in `Infrastructure/Mapping/LicenceTypeMapping.cs`:

   ```csharp
   using Portal.Platform.Data;
   using Portal.ReferenceData.Domain;

   namespace Portal.ReferenceData.Infrastructure.Mapping;

   internal static class LicenceTypeMapping
   {
       // Dataverse leaves out a column that has no value.
       public static LicenceType ToDomain(Record row) =>
           new(row.Id, row.Values.GetValueOrDefault("adoxio_name") as string ?? "");
   }
   ```

5. Add the repository in `Infrastructure/Repositories/LicenceTypeRepository.cs`. Name each column that you need:

   ```csharp
   using Portal.Platform.Data;
   using Portal.ReferenceData.Application.Ports;
   using Portal.ReferenceData.Domain;
   using Portal.ReferenceData.Infrastructure.Mapping;

   namespace Portal.ReferenceData.Infrastructure.Repositories;

   internal sealed class LicenceTypeRepository(IRecordStore records) : ILicenceTypeRepository
   {
       public async Task<IReadOnlyList<LicenceType>> ListActiveAsync(
           CancellationToken cancellationToken
       )
       {
           var rows = await records.QueryCachedAsync(
               new RecordQuery("adoxio_licencetype", "adoxio_name")
                   .Where("statecode", Condition.Equal, 0)
                   .OrderBy("adoxio_name"),
               cancellationToken
           );
           return rows.Select(LicenceTypeMapping.ToDomain).ToList();
       }
   }
   ```

   Use `QueryCachedAsync` for reference data only. Use `QueryAsync` for all other data.

6. Register it in `ReferenceDataModule.cs`:

   ```csharp
   public static IServiceCollection AddReferenceDataModule(this IServiceCollection services) =>
       services.AddSingleton<ILicenceTypeRepository, LicenceTypeRepository>();
   ```

7. Test the mapping in `tests/Portal.UnitTests`. Module types are internal, so first add `<InternalsVisibleTo Include="Portal.UnitTests" />` in an `ItemGroup` of the module project file:

   ```csharp
   using Portal.ReferenceData.Infrastructure.Mapping;
   using Record = Portal.Platform.Data.Record; // xUnit also has a Record type

   namespace Portal.UnitTests.ReferenceData;

   public class LicenceTypeMappingTests
   {
       [Fact]
       public void Maps_the_name()
       {
           var id = Guid.NewGuid();
           var row = new Record(
               "adoxio_licencetype",
               id,
               new Dictionary<string, object?> { ["adoxio_name"] = "Food Primary" }
           );

           var type = LicenceTypeMapping.ToDomain(row);

           Assert.Equal(id, type.Id);
           Assert.Equal("Food Primary", type.Name);
       }
   }
   ```

8. Run `make public-be-format`, then `make public-be-test`.
9. Check the query on real data. Add a read to `tests/Portal.IntegrationTests/Dataverse/LiveReadTests.cs`, export the `DYNAMICS_*` settings and run the live tests.

## Add another library client

Use these steps when an integration needs a different client, for example `cllc-interfaces/PDF`.

1. Add the project reference to the integration project only:

   ```xml
   <ProjectReference Include="..\..\..\..\..\cllc-interfaces\PDF\PDF.csproj" />
   ```

2. Add the folder in three files. Use the same path in each one:

   | File | Line |
   |---|---|
   | `Dockerfile` | `COPY cllc-interfaces/PDF/ cllc-interfaces/PDF/` |
   | `Dockerfile.dockerignore` | `!cllc-interfaces/PDF`, above the `**/bin` line |
   | `docker-compose.yml`, `dev` volumes | `../../cllc-interfaces/PDF:/src/cllc-interfaces/PDF:ro` |

3. If the client project references another project, add that folder in the same way.
4. Define a port in `Portal.Platform/<service>/`. Implement it in the integration with the library client. Module code uses the port only.
5. Register the client and the port in `<Name>Module.cs`. Add a health check with the `ready` tag.
6. For a client that uses `HttpClient`, attach `OutboundCallTimingHandler`.
7. Run `make public-be-test`, `make public-be-up` and `make public-be-dev-up`. If a package has a known vulnerability, the build stops with `NU1903`: see [Common issues](#common-issues).

The architecture tests accept a reference to any project in `cllc-interfaces` from an integration. The CI workflow does not change.

## File manager client

`Portal.Integrations.Documents` generates the gRPC client from `file-manager-service/Protos/fileManager.proto` in each build. The file manager service uses the same file. Do not copy it and do not edit it for the backend only.

| Item | State |
|---|---|
| Generated types | `FileManager.FileManagerClient` and the messages, in the namespace `Gov.Lclb.Cllb.Services.FileManager`. They are internal to the integration |
| Channel, token (`FILE_MANAGER_URI`, `FILE_MANAGER_SECRET`), certificate check | Not built. Build them with the documents adapter |
| Port for modules | Not built. Add it in `Portal.Platform/Documents/` |

## Errors, correlation ID and security headers

`src/Portal.Host/Http/` sets these up for all endpoints.

| Item | Behaviour |
|---|---|
| Error format | Problem details (`application/problem+json`) with `type`, `title`, `status` and `correlationId`. This includes unknown paths, invalid JSON and unhandled exceptions, in every environment |
| Unhandled exception | A 500 with a generic title. The exception is only in the log, on the request line |
| Health endpoints | Keep their own JSON, also for a 503 |
| Correlation ID | Read from the `X-Correlation-Id` request header when it has 1 to 64 letters, digits, `-` or `_`. If not, the backend creates one. It is in the response header, the error body and each log line of the request |
| Security headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` and `Content-Security-Policy` on each response. `Cache-Control: no-store`, unless the endpoint sets its own value |

Return an expected error from a handler as a result. The endpoint changes it into a response:

```csharp
// Handler
public async Task<Result<Licence>> HandleAsync(string id, CancellationToken cancellationToken)
{
    var licence = await licences.FindAsync(id, cancellationToken);
    return licence is null
        ? Error.NotFound("We could not find this licence.")
        : Result<Licence>.Success(licence);
}

// Endpoint
var result = await handler.HandleAsync(id, cancellationToken);
return result.IsSuccess ? Results.Ok(LicenceResponse.From(result.Value)) : result.Error.ToProblem();
```

| Error | Status | Body |
|---|---|---|
| `Error.Validation(fields)` | 400 | `errors` has the messages for each field |
| `Error.Forbidden(message)` | 403 | `detail` has the message |
| `Error.NotFound(message)` | 404 | `detail` has the message |
| `Error.Conflict(message)` | 409 | `detail` has the message |

The user can see the message. Do not put internal data in it. `Error` and `Result` are in `Portal.SharedKernel`. `ToProblem()` is in `Portal.Platform.Http`.

To find a request in the logs, search for `CorrelationId` with the ID from the response. Try it locally:

```bash
make public-be-up
curl -i localhost:8200/no-such-path -H 'X-Correlation-Id: test-123'
docker logs lcrb-public-portal-backend-api-1 | grep test-123
```

## Add an endpoint

The file `contracts/portal-api-v1.json` is the API contract, in the OpenAPI format. It comes from the code. Do not edit it by hand.

1. Write the endpoint in the `Endpoints/` folder of the module. Call it from `Map<Name>Endpoints`.
2. Start the route with the resource name, for example `/licences`. The host adds `/v1` in front.
3. State who can call it: `RequireAuthorization("<permission>")` or `AllowAnonymous()`.
4. State the errors that it can return: 400, 404 or 409. The host adds 401, 403 and 500.
5. Return `TypedResults`, or state the type with `Produces<T>()`. If not, the contract has no response fields.
6. Set a tag for the group with `WithTags`. If not, the tag is `Portal.Host`.
7. Run `make public-be-contract`.
8. Run `make public-fe-client`. It generates the frontend API client from the contract.
9. Run `make public-be-test` and `make public-fe-test`.
10. Put the code, the contract file and the client in the same pull request.

```csharp
var group = endpoints.MapGroup("/licences").WithTags("Licences").RequireAuthorization("licences.read");

group
    .MapGet("/{id}", GetLicence)
    .Produces<LicenceResponse>()
    .ProducesProblem(StatusCodes.Status404NotFound);
```

| In the contract | From |
|---|---|
| Path | The route, with `/v1` in front. No `/api`: the frontend adds it, and nginx removes it |
| `x-permission` | The permission name, or `anonymous`. An endpoint that needs two permissions shows both |
| Error 400 with fields | `ProducesValidationProblem()` |
| Errors 404 and 409 | `ProducesProblem(status)` |

| Failed test | Fix |
|---|---|
| `Saved_contract_matches_the_code` | Run `make public-be-contract` |
| `Every_endpoint_has_a_permission_or_is_approved_as_anonymous` | Add the permission. For a public endpoint, get approval and add its path to `ApprovedAnonymous` in `EndpointRuleTests` |
| `Every_endpoint_path_starts_with_the_version` | Map the endpoint in `Map<Name>Endpoints`, not on the host |

- The permission is not enforced yet, because the backend has no authorization setup. A call to an endpoint with a permission gives a 500 until then. Do not deploy such an endpoint before the setup exists.
- Send numbers in JSON as numbers. The backend returns a 400 for a number sent as text, such as `"5"`.
- The running backend does not serve the contract.

## Feature flags

A flag turns a feature on or off in each environment. It is the same for all users.

- `GET /v1/features` returns all flags. It needs no sign-in: `{ "aiAssistant": false }`.
- When a flag is off, all endpoints of the feature return 404.
- A flag hides a feature. It does not keep the feature secret, because the API contract lists the endpoints.

The value comes from the first of these places that sets it:

1. The environment variable `FeatureManagement__<Flag>`.
2. `appsettings.{DEPLOYMENT_TIER}.json`, when `DEPLOYMENT_TIER` is set.
3. `appsettings.{ASPNETCORE_ENVIRONMENT}.json`.
4. `appsettings.json`.

A change of a flag needs a restart.

To add a flag:

1. Add the name to `FeatureFlags`, also to `All`, in `Portal.Platform/Features`.
2. Add a field to `FeatureFlagsResponse` in `Portal.ReferenceData`, and fill it in `GetFeatures`. A test fails if you forget it.
3. Add the default `false` to `appsettings.json`, and the setting to `.env.example` and to [Environment](#environment).
4. Add `RequireFeature` to the endpoints of the feature:

```csharp
endpoints.MapGroup("/assistant").RequireFeature(FeatureFlags.AiAssistant);
```

5. Run `make public-be-contract` and `make public-fe-client`.
6. Remove the flag when the feature is on in all environments.

In a handler, use `IFeatureFlags`. Do not use the package `Microsoft.FeatureManagement` in a module. An architecture test checks this.

## Write tests with the shared setup

`tests/Portal.TestSupport` has the code that all test projects share. It needs no live Dataverse and no real sign-in.

| Class | Use |
|---|---|
| `FakeRecordStore` | Replaces `IRecordStore`. It keeps rows in memory |
| `FakeReferenceCache` | Replaces `IReferenceCache`. It counts the calls of `Clear` |
| `FakeFeatureFlags` | Replaces `IFeatureFlags`. Each flag is off until the test calls `TurnOn` |
| `PortalHost` | Starts the API in memory with the three fakes |
| `TestUsers` | One user for each role |
| `SampleEndpoints` | Adds endpoints that exist only in a test |

**Unit test.** Give the fake to the class that you test. This example tests the repository of [Example: read Dataverse data in a module](#example-read-dataverse-data-in-a-module):

```csharp
var records = new FakeRecordStore();
records.Add(
    new Record(
        "adoxio_licencetype",
        Guid.NewGuid(),
        new Dictionary<string, object?>
        {
            ["adoxio_name"] = "Food Primary",
            ["statecode"] = new OptionValue(0),
        }
    )
);

var types = await new LicenceTypeRepository(records).ListActiveAsync(Token);

Assert.Equal("Food Primary", Assert.Single(types).Name);
```

**API test.** Make a new `PortalHost` for each test, because the fakes keep their data:

```csharp
await using var host = new PortalHost
{
    Samples = app =>
        app.MapGet("/test/police-only", () => "ok")
            .RequireAuthorization(policy => policy.RequireRole(TestUsers.Police.Role)),
};

var response = await host.As(TestUsers.Licensee).GetAsync("/test/police-only", Token);

Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
```

- `host.As(user)` gives a client with a user. `host.CreateClient()` gives a client with no user.
- `host.Records`, `host.Cache` and `host.Flags` are the fakes of this host.
- Set `Samples` only when the test needs an endpoint that does not exist.
- The backend has no real sign-in yet. Until it does, a test has two limits:
  - A 401 or 403 has no problem details body.
  - The access check runs before the feature gate. A disabled feature with a permission gives a 401 or 403 to a user with no access, and not a 404.

`FakeRecordStore` applies the conditions, the sort order, the limit and the column list of a query. It follows the read and write rules of the real store: a read of more than 5,000 rows needs `Take`, and a bulk write saves batches of 1,000 rows. It has these limits:

- It does not know the Dataverse tables. If a column name is wrong in the code and in the test, the test passes. Check the query with the live tests.
- It does not join. Put the joined value in the row with the key `alias.column`.
- It sorts a choice column by its number. Dataverse sorts it by its label.
- It does not run Dataverse workflows or plugins.

**Add a fake.** When you add a port to `Portal.Platform`:

1. Add the fake to `tests/Portal.TestSupport/Fakes`.
2. Register it in `PortalHost`.
3. Run `make public-be-test`. `FakeTests` fails and names the port if the fake is missing.

An interface in the `Application/Ports` folder of a module is internal, so it needs no shared fake. Test the real repository of the module with `FakeRecordStore`.

**Name a test by its business rule:**

| Part | Pattern | Example |
|---|---|---|
| Folder | The feature | `Portal.UnitTests/Licences/` |
| Class, for a rule that must stay the same as in the current portal | The rule and `ParityTests` | `RenewalWindowParityTests` |
| Class, for a new rule | The rule and `Tests` | `RenewalWindowTests` |
| Method | The condition and the result | `Licence_expired_more_than_30_days_cannot_renew` |

The renewal rule is only an example of a name. If a parity test fails, do not change the expected result to make it pass. First ask if the business wants the change.

## Logging

Serilog writes the logs, set up in `src/Portal.Host/Observability/`.

| Item | Behaviour |
|---|---|
| Console format | Plain text in Development; compact JSON in every other environment |
| Splunk | HTTP Event Collector sink when `SPLUNK_COLLECTOR_URL` and `SPLUNK_TOKEN` are set; TLS certificates are checked. Delivery errors, such as a rejected token or an unreachable collector, are written to stderr through the Serilog self log, so they show in the pod logs: `oc logs <pod> \| grep -i -E 'splunk\|status code\|emitting'` |
| Levels | `Serilog:MinimumLevel` in `appsettings.json`: Information, `Microsoft.AspNetCore` at Warning. `appsettings.Development.json` sets `Portal` code to Debug. Override with environment variables such as `Serilog__MinimumLevel__Default=Debug`. `Logging:LogLevel` is not used |
| Levels for each tier | The current secrets workflow sets `ASPNETCORE_ENVIRONMENT=Production` in every namespace, so the host also loads `appsettings.{DEPLOYMENT_TIER}.json` when `DEPLOYMENT_TIER` is set (`Development`, `Test` or `Production`, from the namespace). It loads after the other appsettings files and before environment variables. A missing file is ignored. A namespace with no `DEPLOYMENT_TIER` uses the default levels |
| Request line | One per request: `RequestMethod`, `Endpoint` (route pattern, empty when no route matched), `StatusCode`, `ElapsedMs`. Debug for `/healthz` and `/hc` probes, Error for 5xx or an exception, else Information |
| Fields on every line in a request | `CorrelationId` (see [Errors, correlation ID and security headers](#errors-correlation-id-and-security-headers)), `UserId` (the `portal_user_id` claim, empty until sign-in exists), trace and span IDs (`@tr`, `@sp` in JSON) |
| Outbound calls | `Portal.Platform.Observability.OutboundCallTimingHandler` logs dependency, method, host, status and `ElapsedMs` for each call. Attach it to an `HttpClient` with `AddHttpMessageHandler` |
| Dataverse calls | Same pattern, with the operation and the table in place of the method and the host: `Outbound {Dependency} {Operation} {Table} responded in {ElapsedMs:0.0} ms` (Information) and `... failed with {ErrorType} in {ElapsedMs:0.0} ms` (Warning). `Dependency` is `dataverse`. No record IDs and no field values. Throttled retries happen inside the client, so they show only as a longer `ElapsedMs` |
| New log lines | Use the request and outbound patterns above. Keep the prefix and the field names |
| Startup failure | Written as a Fatal line in the same format before the host stops, including a broken settings file |

Personal data rule: log IDs only. Never names, email addresses, licence data, tokens, query strings, headers, bodies or raw paths. The raw `RequestPath` that ASP.NET Core adds is removed from every line. A request that fails with an exception logs the exception with its message and stack trace, so exception messages also carry IDs only: never put personal data, tokens or full URLs in an exception message.

Check the logs locally:

```bash
make public-be-up
curl "localhost:8200/no-such-route?email=a@b.c"
docker logs lcrb-public-portal-backend-api-1
```

The 404 line shows the correlation ID and no `email`. Probe calls to `/healthz` are at Debug and do not show. For the JSON format, run `PUBLIC_BE_ENVIRONMENT=Production make public-be-up`.

## Layout

```
backend/
├── src/
│   ├── Portal.Host/            Program.cs, Properties/launchSettings.json, Configuration, Authentication, Authorisation, Http, OpenApi, HealthChecks, Observability
│   ├── Portal.SharedKernel/    Error, Result
│   ├── Portal.Platform/        Observability, Data (the data port), Http (error responses)
│   ├── Modules/                Portal.Identity, ReferenceData, Accounts, Licences, Applications, SpecialEvents, LegalEntity, Partners, Staff, Assistant
│   └── Integrations/           Portal.Integrations.Dataverse, Documents, Pdf, Geocoding, Registries, Payments, IdentityDirectory, OneStop, Notifications
├── tests/                      Portal.UnitTests, Portal.IntegrationTests, Portal.ContractTests, Portal.ArchitectureTests; Portal.TestSupport (shared, no tests)
├── Directory.Build.props       net10.0, nullable, implicit usings, warnings as errors
├── Directory.Packages.props    Central package versions
├── global.json                 SDK 10 and the test runner
├── dotnet-tools.json           CSharpier version
├── .editorconfig               Format and code style rules
├── Dockerfile, Dockerfile.dockerignore, docker-compose.yml, .env.example
└── Portal.slnx
```

Each module has `Endpoints/`, `Application/{Commands,Queries,Authorisation,Ports}/`, `Domain/{Status,Rules,Events}/`, `Infrastructure/{Repositories,Mapping}/` and `<Name>Module.cs` with `Add<Name>Module` and `Map<Name>Endpoints`.

## Architecture rules enforced by tests

`Portal.ArchitectureTests` fails `make public-be-test` when any of these is broken:

| Rule | Test class |
|---|---|
| Required projects and folders exist; each module has its layer folders and module class; each integration has its module class; every project is in `Portal.slnx` | `StructureTests` |
| Projects live only under the allowed locations | `StructureTests` (through project discovery) |
| SharedKernel references nothing; Platform only SharedKernel; modules only SharedKernel and Platform; integrations only SharedKernel, Platform and projects in `cllc-interfaces`; Host references every module and integration | `ProjectReferenceTests` |
| No project sets its own target framework or package version; modules and SharedKernel have no package references | `ProjectSettingsTests` |
| Module types do not use other modules, integrations or the host; integrations do not use modules or the host; SharedKernel and Platform use neither | `TypeDependencyTests` |
| Only integrations use the types of the shared library (`Gov.Lclb.Cllb`) | `TypeDependencyTests` |
| Only `Portal.Host` uses Serilog; modules, integrations, Platform and SharedKernel log through `ILogger` | `TypeDependencyTests` |
| Module `Domain` types use no ASP.NET Core, EF Core, Microsoft.Extensions, Dataverse, shared library, HTTP or JSON types | `TypeDependencyTests` |
| Only `Portal.Integrations.Dataverse` uses Dataverse types; no code makes its own `ServiceClient`; no code reads all columns; every `IRecordStore` method is async | `DataAccessTests` |
| A module's only public type is its `<Name>Module` class; module types live in the module namespace or one of its four layers | `TypeDependencyTests` |
| Every public interface in `Portal.Platform` has a fake in `Portal.TestSupport` | `FakeTests` |

## Code style

| Tool | Rule | Fails |
|---|---|---|
| `.editorconfig` with `EnforceCodeStyleInBuild` | File-scoped namespaces (IDE0161); no unused `using` (IDE0005) | The build, because warnings are errors |
| CSharpier | Format, line width 100 | `make public-be-test` |

Run `make public-be-format` before `make public-be-test`. Editors that read `.editorconfig` and have the CSharpier extension format on save.

## Adding a module or integration

1. Create the project folder under `src/Modules/` or `src/Integrations/` with the same layout and a `<Name>Module.cs`.
2. Reference only `Portal.SharedKernel` and `Portal.Platform` (an integration can also reference the [shared library](#shared-integration-library)), and add `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
3. Reference it from `Portal.Host`, call its registration in `Program.cs`, and add it to `Portal.slnx` (`dotnet sln Portal.slnx add <csproj>`).
4. Add it to the required paths in `StructureTests`.
5. Run `make public-be-format` and `make public-be-test`.

New packages go in `Directory.Packages.props`; ask before adding one. Only `Portal.Host`, `Portal.Platform` and integrations may reference packages.

## Common issues

| Symptom | Cause | Fix |
|---|---|---|
| `Install the [8.0.100] .NET SDK` | Building from outside `backend/`, so the legacy `global.json` applies | Run from `backend/` or through the Make targets |
| `Testing with VSTest target is no longer supported` | `dotnet test` run without the `global.json` test runner setting | Run from `backend/`; keep the `test.runner` entry in `global.json` |
| `Add a fake to Portal.TestSupport/Fakes for: ...` | A new port in `Portal.Platform` has no fake | See [Write tests with the shared setup](#write-tests-with-the-shared-setup) |
| `Zero tests ran` with exit code 8 | A test project has no tests; Microsoft.Testing.Platform treats this as a failure | Add a real test before adding the project to the solution |
| `NU1903` build error for a package you did not add | A transitive package has a known vulnerability, and warnings are errors | Pin a patched version in `Directory.Packages.props` (transitive pinning is on). Do not suppress the warning |
| `... - Was not formatted.` from `make public-be-test` | CSharpier check failed | Run `make public-be-format` |
| `IDE0161` or `IDE0005` build error | Block namespace or unused `using` | Use `namespace X;` and remove the `using` |
| `Missing required settings: ...` at start-up | `DEPLOYMENT_TIER` is set, and Dataverse settings are missing | Set each setting in the message. For a local run, remove `DEPLOYMENT_TIER` |
| `... must be an https address` at start-up | The Dataverse URL is wrong | Correct the URL |
| `SPLUNK_COLLECTOR_URL and SPLUNK_TOKEN must both be set ...` | Only one of them is set | Set both, or remove both |
| `FeatureManagement__... must be true or false` | The flag has a different text | Use `true` or `false` |
| `dev` container port in use | 8210 taken | Set `PUBLIC_BE_DEV_PORT` in `backend/.env` |
| `dev` container build errors after a package change | Stale restore in the `dev-artifacts` or `dev-nuget` volume | `make public-be-down`, then `docker volume rm lcrb-public-portal-backend_dev-artifacts`, then `make public-be-dev-up` |
| Build warnings from `cllc-interfaces` | The shared library has its own warnings. They show when it compiles | No action. The backend projects must have 0 warnings |
| `"/cllc-interfaces/...": not found` in the image build | Wrong build context, or the folder is not in `Dockerfile.dockerignore` | Build with the Make target, or from the repository root. Add the folder to `Dockerfile.dockerignore` |
| `CS0234` or `CS0246` for a `Gov.Lclb.Cllb` type in a module | A module cannot use the shared library | Use a port in `Portal.Platform` |
