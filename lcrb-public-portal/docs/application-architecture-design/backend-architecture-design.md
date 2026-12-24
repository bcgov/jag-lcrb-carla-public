# Backend architecture design

## Contents

- [Purpose](#purpose)
- [Projects](#projects)
- [Dependency rules](#dependency-rules)
- [Folder layout](#folder-layout)
- [Portal.Host](#portalhost)
- [Portal.SharedKernel](#portalsharedkernel)
- [Portal.Platform](#portalplatform)
- [Modules](#modules)
  - [Module class](#module-class)
  - [Endpoints](#endpoints)
  - [Application](#application)
  - [Domain](#domain)
  - [Infrastructure](#infrastructure)
  - [Visibility and namespaces](#visibility-and-namespaces)
- [Integrations](#integrations)
  - [Dataverse](#dataverse)
- [How a request flows](#how-a-request-flows)
- [Communication between modules](#communication-between-modules)
- [Health checks](#health-checks)
- [Tests](#tests)
- [Code style](#code-style)
- [Decision guide: where does this code go](#decision-guide-where-does-this-code-go)
- [Known gaps](#known-gaps)

## Purpose

This document describes the structure of the public portal backend. It tells you where to put new code. It gives one example for each folder. Most folders are empty today. The examples show what goes in them when you add code.

The examples use the Licences module. The code in the examples is not in the application. Names and fields are examples only.

## Projects

The backend is a modular monolith. It is one service. Each business area is a separate project.

| Project | Folder | Responsibility |
|---|---|---|
| `Portal.Host` | `src/Portal.Host` | Start-up, configuration, middleware, authentication, endpoint registration, health checks. The only composition root. |
| `Portal.SharedKernel` | `src/Portal.SharedKernel` | A small set of shared types with no business content. |
| `Portal.Platform` | `src/Portal.Platform` | Interfaces (ports) for services that more than one module uses, such as documents, PDF, payments and the clock. |
| Modules | `src/Modules/Portal.<Name>` | One business area. Owns its endpoints, use cases, rules and repository interfaces. |
| Integrations | `src/Integrations/Portal.Integrations.<Name>` | Adapters that implement Platform ports for one external system. |

## Dependency rules

`Portal.ArchitectureTests` enforces these rules. `make public-be-test` fails if you break a rule.

1. `Portal.SharedKernel` references nothing.
2. `Portal.Platform` references only `Portal.SharedKernel`.
3. A module references only `Portal.SharedKernel` and `Portal.Platform`. It does not reference a different module or an integration.
4. An integration references only `Portal.SharedKernel` and `Portal.Platform`. It does not use module types.
5. Only `Portal.Host` references modules and integrations.
6. Module `Domain` code uses no ASP.NET Core, EF Core, `Microsoft.Extensions`, Dataverse, HTTP or JSON types.
7. A module has one public type: its `<Name>Module` class. All other module types are `internal`.
8. Package versions are only in `Directory.Packages.props`. Source projects have no package references.

## Folder layout

```
backend/src/
├── Portal.Host/
│   ├── Program.cs
│   ├── Configuration/            Settings files of each tier
│   ├── Authentication/           Identity and session
│   ├── Authorisation/            Permissions and policies
│   ├── Http/                     Errors, problem details, correlation, security headers
│   ├── OpenApi/                  OpenAPI document
│   ├── HealthChecks/             Health endpoints
│   └── Observability/            Logs, traces, metrics
├── Portal.SharedKernel/
├── Portal.Platform/
├── Modules/
│   └── Portal.<Name>/
│       ├── Endpoints/
│       ├── Application/
│       │   ├── Commands/
│       │   ├── Queries/
│       │   ├── Authorisation/
│       │   └── Ports/
│       ├── Domain/
│       │   ├── Status/
│       │   ├── Rules/
│       │   └── Events/
│       ├── Infrastructure/
│       │   ├── Repositories/
│       │   └── Mapping/
│       └── <Name>Module.cs
└── Integrations/
    └── Portal.Integrations.<Name>/
        └── <Name>Module.cs
```

## Portal.Host

**Put here:** code that runs once for the full service. Start-up, middleware order, configuration binding, authentication, authorisation policies, error handling, OpenAPI and health checks.

**Do not put here:** business rules, use cases or data access. Put these in a module.

| Folder | Put here | Example |
|---|---|---|
| `Configuration/` | Settings files and settings that the host uses. The options class of an integration is in the integration project | `TierSettings` |
| `Authentication/` | The identity adapter and session handling | Read the signed-in user from the gateway headers |
| `Authorisation/` | Permission names, the role matrix and policies | `Permissions.LicencesRead` |
| `Http/` | One exception handler, problem details, the correlation identifier and security headers | `HttpSetup` |
| `OpenApi/` | Generation of the OpenAPI document | Document title, permission and error responses |
| `HealthChecks/` | The health endpoints | `/healthz`, `/healthz/live`, `/healthz/ready` |
| `Observability/` | Logging, tracing and metrics setup | Structured logs with the correlation identifier |

`Program.cs` calls the registration of each module and each integration:

```csharp
builder.Services.AddLicencesModule().AddDataverseIntegration();

app.MapLicencesEndpoints();
```

When the start-up code for one area gets longer than a few lines, move it to an extension method in its folder. Example: `Http/HttpSetup.cs` with `AddPortalHttp()` and `UsePortalHttp()`.

An integration keeps its options class in its own project, because an integration cannot reference the host. Example: `DataverseOptions.cs` in `Portal.Integrations.Dataverse`, registered in `DataverseModule.cs`:

```csharp
services
    .AddOptions<DataverseOptions>()
    .BindConfiguration(DataverseOptions.Section)
    .Configure<IConfiguration>(
        (options, configuration) => options.ReadConnection(configuration)
    )
    .ValidateDataAnnotations()
    .ValidateOnStart();
services.AddSingleton<IValidateOptions<DataverseOptions>, DataverseConnectionCheck>();
```

The service does not start if a required value is missing. The message names the setting and never shows the value.

## Portal.SharedKernel

**Put here:** a small number of types that all projects use and that have no business meaning. Examples: a result type, an error type, a base type for domain events.

**Do not put here:** business types such as a licence or an account. Do not add a type only because two modules use it. Keep this project small.

**Why:** All projects reference this project. A change here changes all projects.

Example: `Result.cs`

```csharp
namespace Portal.SharedKernel;

public sealed class Result<T>
{
    private Result(T? value, Error? error) => (Value, Error) = (value, error);

    public T? Value { get; }
    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static Result<T> Success(T value) => new(value, null);

    public static implicit operator Result<T>(Error error) => new(default, error);
}
```

`Error` has four kinds: validation, forbidden, not found and conflict. `Result` with no type is for an operation that returns no value.

Use a result for expected failures, such as "not found" or "not permitted". The endpoint calls `ToProblem()` from `Portal.Platform.Http` to change the error into a response. Use an exception only for unexpected failures. The handler in `Portal.Host/Http` changes unexpected failures into problem details.

## Portal.Platform

**Put here:** interfaces (ports) for services that more than one module uses, and their request and response types. One file or folder for each service.

**Do not put here:** implementations that call an external system. Put these in an integration.

**Why:** Modules use the interface. An integration implements the interface. The module does not know which system does the work. You can replace the system, or use a fake in tests, with no change to the module.

Example: `Documents/IDocumentStore.cs`

```csharp
namespace Portal.Platform.Documents;

public interface IDocumentStore
{
    Task<IReadOnlyList<StoredDocument>> ListAsync(string folder, CancellationToken cancellationToken);
}

public sealed record StoredDocument(string Name, long Size, DateTimeOffset Modified);
```

Example: `Time/IClock.cs`

```csharp
namespace Portal.Platform.Time;

public interface IClock
{
    DateTimeOffset Now { get; }
}
```

A rule that needs the date gets it from `IClock`. It does not read `DateTimeOffset.Now`. This makes the rule easy to test.

## Modules

A module is one business area: Identity, ReferenceData, Accounts, Licences, Applications, SpecialEvents, LegalEntity, Partners, Staff or Assistant. All modules have the same layers.

| Layer | Folder | Responsibility |
|---|---|---|
| Endpoints | `Endpoints/` | HTTP routes and their request and response contracts |
| Application | `Application/` | Use cases, resource checks and the interfaces the module needs |
| Domain | `Domain/` | Entities, status models, rules and events. No framework types. |
| Infrastructure | `Infrastructure/` | Implementations of the module interfaces, and mapping |

Dependencies go inwards: Endpoints use Application. Application uses Domain. Infrastructure implements Application interfaces. Domain uses nothing.

### Module class

**Put here:** `<Name>Module.cs` in the project root. It has two methods: `Add<Name>Module` registers the module services, and `Map<Name>Endpoints` maps its routes.

```csharp
namespace Portal.Licences;

public static class LicencesModule
{
    public static IServiceCollection AddLicencesModule(this IServiceCollection services) =>
        services
            .AddScoped<GetLicencesHandler>()
            .AddScoped<ILicenceRepository, LicenceRepository>();

    public static IEndpointRouteBuilder MapLicencesEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapLicenceEndpoints();
}
```

This is the only public type in the module.

### Endpoints

**Put here:** route definitions and their request and response contracts. One file for each group of routes. Use sub-folders for different users, such as `Applicant/` and `PoliceReview/`.

**An endpoint:**

- reads the request
- requires a permission
- calls one use-case handler
- changes the result into an HTTP response

**An endpoint does not:** contain business rules or call a repository.

Example: `Endpoints/LicenceEndpoints.cs`

```csharp
namespace Portal.Licences.Endpoints;

internal static class LicenceEndpoints
{
    public static IEndpointRouteBuilder MapLicenceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/licences")
            .WithTags("Licences")
            .RequireAuthorization("licences.read");
        group.MapGet("/", GetLicences).Produces<LicenceResponse[]>();
        return endpoints;
    }

    private static async Task<IResult> GetLicences(
        GetLicencesHandler handler,
        CancellationToken cancellationToken
    )
    {
        var licences = await handler.HandleAsync(cancellationToken);
        return Results.Ok(licences.Select(LicenceResponse.From));
    }
}

internal sealed record LicenceResponse(string Id, string Name, string Status, bool DueForRenewal)
{
    public static LicenceResponse From(LicenceSummary licence) =>
        new(licence.Id, licence.Name, licence.Status.ToString(), licence.DueForRenewal);
}
```

The host adds `/v1` in front of the route.

Every endpoint requires a permission, or is on the approved list of anonymous endpoints. After each endpoint change, run `make public-be-contract`.

### Application

**Commands/** One handler for each write operation. Examples: submit, renew, withdraw.

**Queries/** One handler for each read operation. Examples: list licences, get licence detail.

**Authorisation/** Resource checks. A permission says "this user can read licences". A resource check says "this user can read this licence", for example because the licence belongs to the user's account.

**Ports/** The interfaces that the module needs, such as its repository. The module owns these interfaces. They are `internal`.

A handler:

- gets data through a port
- applies domain rules
- returns an application type or a result

A handler does not use HTTP types, Dataverse types, endpoint contracts or a different module.

Example: `Application/Ports/ILicenceRepository.cs`

```csharp
namespace Portal.Licences.Application.Ports;

internal interface ILicenceRepository
{
    Task<IReadOnlyList<Licence>> ListForAccountAsync(string accountId, CancellationToken cancellationToken);
}
```

Example: `Application/Queries/GetLicencesHandler.cs`

```csharp
namespace Portal.Licences.Application.Queries;

internal sealed record LicenceSummary(string Id, string Name, LicenceStatus Status, bool DueForRenewal);

internal sealed class GetLicencesHandler(ILicenceRepository repository, ICurrentUser user, IClock clock)
{
    public async Task<IReadOnlyList<LicenceSummary>> HandleAsync(CancellationToken cancellationToken)
    {
        var licences = await repository.ListForAccountAsync(user.AccountId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.Now.Date);
        return licences
            .Select(licence => new LicenceSummary(
                licence.Id,
                licence.Name,
                licence.Status,
                RenewalRules.IsDueForRenewal(licence, today)
            ))
            .ToList();
    }
}
```

The endpoint changes `LicenceSummary` into `LicenceResponse`. The handler does not know the HTTP contract.

### Domain

**Put here:** entities, value types, status models, rules and domain events. Plain C# only.

**Do not put here:** ASP.NET Core, EF Core, `Microsoft.Extensions`, Dataverse, HTTP or JSON types. The architecture tests fail if you use them.

**Why:** Domain code has no dependencies. You can test it with no setup.

| Folder | Put here | Example |
|---|---|---|
| `Domain/` (root) | Entities and their invariants | `Licence.cs` |
| `Status/` | The status values and the permitted changes between them | `LicenceStatus.cs` |
| `Rules/` | Business rules as pure functions | `RenewalRules.cs` |
| `Events/` | Records of things that happened | `LicenceRenewed.cs` |

Example: `Domain/Status/LicenceStatus.cs`

```csharp
namespace Portal.Licences.Domain.Status;

internal enum LicenceStatus
{
    Active,
    Suspended,
    Expired,
}
```

Example: `Domain/Rules/RenewalRules.cs`

```csharp
namespace Portal.Licences.Domain.Rules;

internal static class RenewalRules
{
    public const int RenewalWindowDays = 30;

    public static bool IsDueForRenewal(Licence licence, DateOnly today)
    {
        var days = licence.ExpiryDate.DayNumber - today.DayNumber;
        return days is >= 0 and <= RenewalWindowDays;
    }
}
```

The rule receives `today` as a parameter. It does not read the clock.

### Infrastructure

**Repositories/** Implementations of the module ports. A repository uses a Platform data port. It does not use a Dataverse type or an integration project.

**Mapping/** Code that changes Platform data into domain types, and domain types into Platform data.

Example: `Infrastructure/Repositories/LicenceRepository.cs`

```csharp
namespace Portal.Licences.Infrastructure.Repositories;

internal sealed class LicenceRepository(IRecordStore records) : ILicenceRepository
{
    public async Task<IReadOnlyList<Licence>> ListForAccountAsync(
        string accountId,
        CancellationToken cancellationToken
    )
    {
        var rows = await records.QueryAsync(
            new RecordQuery("adoxio_licences", "adoxio_licencesid", "adoxio_name", "adoxio_expirydate")
                .Where("adoxio_licencee", Condition.Equal, Guid.Parse(accountId))
                .Join("adoxio_licencetype", "adoxio_licencetypeid", "adoxio_licencetype", "type", ["adoxio_name"]),
            cancellationToken
        );
        return rows.Select(LicenceMapping.ToDomain).ToList();
    }
}
```

`IRecordStore` (`Portal.Platform.Data`) is the Platform data port. The Dataverse integration implements it. The module builds the query and maps the rows, so Dataverse table and column names stay in the module `Infrastructure`. They never reach `Domain`.

### Visibility and namespaces

- Make all module types `internal`, except the `<Name>Module` class.
- Put each type in the namespace of its folder: `Portal.Licences`, `Portal.Licences.Endpoints`, `Portal.Licences.Application...`, `Portal.Licences.Domain...` or `Portal.Licences.Infrastructure...`. The architecture tests fail for a different namespace.
- Use file-scoped namespaces. The build fails for a block namespace.

## Integrations

An integration is an adapter for one external system: Dataverse, Documents, Pdf, Geocoding, Registries, Payments, IdentityDirectory, OneStop or Notifications.

**Put here:**

- the implementation of one or more Platform ports
- the client for the external system and its settings
- retry, timeout and circuit-breaker settings for that system
- a health check for that system, with the `ready` tag
- `<Name>Module.cs` with `Add<Name>Integration`

**Do not put here:** business rules or module types. An integration does not know which module calls it.

Example: `Portal.Integrations.Documents/SharePointDocumentStore.cs`

```csharp
namespace Portal.Integrations.Documents;

internal sealed class SharePointDocumentStore(FileManagerClient client) : IDocumentStore
{
    public async Task<IReadOnlyList<StoredDocument>> ListAsync(
        string folder,
        CancellationToken cancellationToken
    )
    {
        var files = await client.ListAsync(folder, cancellationToken);
        return files.Select(file => new StoredDocument(file.Name, file.Size, file.Modified)).ToList();
    }
}
```

```csharp
public static IServiceCollection AddDocumentsIntegration(this IServiceCollection services) =>
    services.AddSingleton<IDocumentStore, SharePointDocumentStore>();
```

### Dataverse

The Dataverse integration has more folders, because most data comes from Dataverse.

| Folder | Put here |
|---|---|
| `Repositories/` | Implementations of the Platform data ports |
| `Queries/` | The change of a `RecordQuery` into one FetchXML request. Modules write the query for each screen, with only the columns the screen needs and joins in place of many calls. |
| `Caching/` | Cache for reference data and option sets, with a set lifetime and invalidation |
| `Writes/` | Single and bulk writes |
| `Resilience/` | One path for every call, with the timing log line, and the retry limits of the client for throttled calls |

Do not read all columns. Do not change the shared Dataverse client methods; add new code here.

## How a request flows

```
HTTP request
  → Portal.Host middleware (authentication, errors, correlation)
  → Module endpoint (permission check)
  → Application handler (resource check, domain rules)
  → Module port (ILicenceRepository)
  → Module repository → Platform port (IRecordStore)
  → Integration adapter (Dataverse)
```

The response goes back through the same path. Infrastructure mapping changes Platform data into domain types. The handler returns an application type. The endpoint changes it into the HTTP response.

## Communication between modules

A module does not reference a different module. When a module needs something from a different module:

1. Use a Platform port, when the need is a shared service.
2. Publish a domain event, when other modules must react to a change. Put the event contract in `Portal.Platform` or `Portal.SharedKernel`.
3. Let the frontend call both modules, when the need is only to show data together.

## Health checks

| Path | Checks | Use |
|---|---|---|
| `/healthz/live` | None | Liveness probe |
| `/healthz/ready` | Checks with the `ready` tag | Readiness probe |
| `/healthz` | All checks | Overall status |

An integration adds a check for its system with the `ready` tag:

```csharp
services.AddHealthChecks().AddCheck<DataverseHealthCheck>("dataverse", tags: [HealthEndpoints.ReadyTag]);
```

## Tests

| Project | Put here | Example |
|---|---|---|
| `Portal.UnitTests` | Domain rules, status models and handlers with fake ports | `RenewalRulesTests` |
| `Portal.IntegrationTests` | Endpoints through the host with fake adapters; allowed and denied cases for each role | `LicenceEndpointsTests` |
| `Portal.ContractTests` | Field names of responses; the saved OpenAPI contract against the code | `PublishedContractTests` |
| `Portal.ArchitectureTests` | Project references, dependencies, visibility, namespaces and folders | `TypeDependencyTests` |
| `Portal.TestSupport` | Fakes of the Platform ports, the test host and the test users. No tests | `FakeRecordStore` |

Put a test in the folder that matches the code: `Portal.UnitTests/Licences/Domain/RenewalRulesTests.cs`.

## Code style

- `.editorconfig` sets the format and the code style rules. The build fails for a block namespace (IDE0161) or an unused `using` (IDE0005).
- CSharpier formats the code. Run `make public-be-format` before `make public-be-test`. The test target fails if a file is not formatted.

## Decision guide: where does this code go

| The code | Folder |
|---|---|
| Runs once at start-up for the full service | `Portal.Host/<area>` |
| Is a shared type with no business meaning | `Portal.SharedKernel` |
| Is an interface for a service that more than one module uses | `Portal.Platform/<service>` |
| Defines an HTTP route or its request and response | `Modules/Portal.<Name>/Endpoints` |
| Writes data for one use case | `Modules/Portal.<Name>/Application/Commands` |
| Reads data for one use case | `Modules/Portal.<Name>/Application/Queries` |
| Checks access to one record | `Modules/Portal.<Name>/Application/Authorisation` |
| Is an interface that the module needs | `Modules/Portal.<Name>/Application/Ports` |
| Is an entity or a business rule with no framework types | `Modules/Portal.<Name>/Domain` |
| Implements a module interface | `Modules/Portal.<Name>/Infrastructure/Repositories` |
| Changes Platform data into domain types | `Modules/Portal.<Name>/Infrastructure/Mapping` |
| Calls an external system | `Integrations/Portal.Integrations.<Name>` |
| Is a fake of a Platform port for tests | `tests/Portal.TestSupport/Fakes` |

## Known gaps

- The data port `IRecordStore` exists. Add the current user (`ICurrentUser`) and the clock before the first module uses them.
- The host folders `Authentication` and `Authorisation` are empty.
- Logging is set up, but no user ID claim exists and the outbound timing handler is not attached to a client.
- Only the Dataverse integration uses the shared library. The Documents integration has the generated file manager client, but no adapter. The other integrations have only an empty registration.
- No module has a business endpoint. Only the health endpoints and the internal cache clear endpoint exist.
