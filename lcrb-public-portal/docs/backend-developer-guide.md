# Public portal backend: developer guide

## Contents

- [Overview](#overview)
- [Current state](#current-state)
- [Prerequisites](#prerequisites)
- [Environment](#environment)
- [Make targets](#make-targets)
- [Health endpoints](#health-endpoints)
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
| Host | Starts, composes every module and integration, serves the health endpoints only |
| Modules (10) | Project, empty layer folders and an empty `<Name>Module` registration |
| Integrations (9) | Project and an empty `<Name>Module` registration; Dataverse also has its folders |
| Host folders other than `HealthChecks` | Empty: configuration, authentication, authorisation, HTTP, OpenAPI, observability |
| Code style | `.editorconfig` (file-scoped namespaces and no unused `using`, enforced in the build); CSharpier format check in `make public-be-test` |
| Local run | Development environment for `make public-be-dev` and both containers; live-reload container with `dotnet watch` |
| Tests | Architecture tests; health tests in the unit (JSON writer), integration (endpoints) and contract (field names) projects |
| Integration library, auth, OpenAPI, CI | Not started |

## Prerequisites

- .NET 10 SDK (10.0.300 or later feature band; pinned by `backend/global.json`, which overrides the legacy SDK 8 pin in the repository root `global.json`).
- Docker with compose, for the containers.
- CSharpier, a local dotnet tool pinned in `backend/dotnet-tools.json`. The Make targets run `dotnet tool restore` first, so no global install is needed.

## Environment

Copy `backend/.env.example` to `backend/.env` to change the defaults.

| Variable | Default | Use |
|---|---|---|
| `PUBLIC_BE_PORT` | 8200 | Host port of the `api` container |
| `PUBLIC_BE_DEV_PORT` | 8210 | Host port of the live-reload `dev` container |
| `PUBLIC_BE_ENVIRONMENT` | Development | `ASPNETCORE_ENVIRONMENT` of both local containers. The image default stays Production. |

`make public-be-dev` takes Development and port 5200 from `src/Portal.Host/Properties/launchSettings.json`.

Tests use Microsoft.Testing.Platform, opted in through `global.json`, so run them with `dotnet test --solution Portal.slnx` or `dotnet test --project <test project>`.

## Make targets

Run from `lcrb-public-portal/`, where the `Makefile` is.

| Target | What it does |
|---|---|
| `make public-be-build` | Builds `Portal.slnx`; warnings are errors |
| `make public-be-format` | Formats all files with CSharpier |
| `make public-be-test` | CSharpier check, then builds and runs all test projects, including the architecture tests |
| `make public-be-dev` | `dotnet run` of `Portal.Host` on http://localhost:5200, in Development |
| `make public-be-dev-up` | Starts the live-reload container on http://localhost:8210 (`PUBLIC_BE_DEV_PORT`): `dotnet watch` with polling, the source bind-mounted, build output and NuGet packages in volumes; waits until healthy |
| `make public-be-up` | Builds and starts the release-image container on http://localhost:8200 (`PUBLIC_BE_PORT`), in Development; waits until healthy |
| `make public-be-down` | Stops both containers |

## Health endpoints

All anonymous, JSON (`status`, `totalDuration`, `entries` keyed by check name with `status`, `duration`, `description`, `data`, `tags`).

| Path | Checks run | Use |
|---|---|---|
| `/healthz/live` | None; 200 while the process is up | Liveness probe and the compose healthcheck |
| `/healthz/ready` | Checks tagged `ready` | Readiness probe; 503 when any is unhealthy |
| `/healthz` | All registered checks | Overall status; 503 when any is unhealthy |

Adapters add their dependency checks with the `ready` tag (`HealthEndpoints.ReadyTag`).

## Layout

```
backend/
├── src/
│   ├── Portal.Host/            Program.cs, Properties/launchSettings.json, Configuration, Authentication, Authorisation, Http, OpenApi, HealthChecks, Observability
│   ├── Portal.SharedKernel/
│   ├── Portal.Platform/
│   ├── Modules/                Portal.Identity, ReferenceData, Accounts, Licences, Applications, SpecialEvents, LegalEntity, Partners, Staff, Assistant
│   └── Integrations/           Portal.Integrations.Dataverse, Documents, Pdf, Geocoding, Registries, Payments, IdentityDirectory, OneStop, Notifications
├── tests/                      Portal.UnitTests, Portal.IntegrationTests, Portal.ContractTests, Portal.ArchitectureTests
├── Directory.Build.props       net10.0, nullable, implicit usings, warnings as errors
├── Directory.Packages.props    Central package versions
├── global.json                 SDK 10 and the test runner
├── dotnet-tools.json           CSharpier version
├── .editorconfig               Format and code style rules
├── Dockerfile, docker-compose.yml, .env.example
└── Portal.slnx
```

Each module has `Endpoints/`, `Application/{Commands,Queries,Authorisation,Ports}/`, `Domain/{Status,Rules,Events}/`, `Infrastructure/{Repositories,Mapping}/` and `<Name>Module.cs` with `Add<Name>Module` and `Map<Name>Endpoints`.

## Architecture rules enforced by tests

`Portal.ArchitectureTests` fails `make public-be-test` when any of these is broken:

| Rule | Test class |
|---|---|
| Required projects and folders exist; each module has its layer folders and module class; each integration has its module class; every project is in `Portal.slnx` | `StructureTests` |
| Projects live only under the allowed locations | `StructureTests` (through project discovery) |
| SharedKernel references nothing; Platform only SharedKernel; modules and integrations only SharedKernel and Platform; Host references every module and integration | `ProjectReferenceTests` |
| No project sets its own target framework or package version; source projects have no package references | `ProjectSettingsTests` |
| Module types do not use other modules, integrations or the host; integrations do not use modules or the host; SharedKernel and Platform use neither | `TypeDependencyTests` |
| Module `Domain` types use no ASP.NET Core, EF Core, Microsoft.Extensions, Dataverse, HTTP or JSON types | `TypeDependencyTests` |
| A module's only public type is its `<Name>Module` class; module types live in the module namespace or one of its four layers | `TypeDependencyTests` |

## Code style

| Tool | Rule | Fails |
|---|---|---|
| `.editorconfig` with `EnforceCodeStyleInBuild` | File-scoped namespaces (IDE0161); no unused `using` (IDE0005) | The build, because warnings are errors |
| CSharpier | Format, line width 100 | `make public-be-test` |

Run `make public-be-format` before `make public-be-test`. Editors that read `.editorconfig` and have the CSharpier extension format on save.

## Adding a module or integration

1. Create the project folder under `src/Modules/` or `src/Integrations/` with the same layout and a `<Name>Module.cs`.
2. Reference only `Portal.SharedKernel` and `Portal.Platform`, and add `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
3. Reference it from `Portal.Host`, call its registration in `Program.cs`, and add it to `Portal.slnx` (`dotnet sln Portal.slnx add <csproj>`).
4. Add it to the required paths in `StructureTests`.
5. Run `make public-be-format` and `make public-be-test`.

New packages go in `Directory.Packages.props`; ask before adding one.

For where code goes inside a module, an integration or the host, with examples, see the [backend architecture design](application-architecture-design/backend-architecture-design.md).

## Common issues

| Symptom | Cause | Fix |
|---|---|---|
| `Install the [8.0.100] .NET SDK` | Building from outside `backend/`, so the legacy `global.json` applies | Run from `backend/` or through the Make targets |
| `Testing with VSTest target is no longer supported` | `dotnet test` run without the `global.json` test runner setting | Run from `backend/`; keep the `test.runner` entry in `global.json` |
| `Zero tests ran` with exit code 8 | A test project has no tests; Microsoft.Testing.Platform treats this as a failure | Add a real test before adding the project to the solution |
| `... - Was not formatted.` from `make public-be-test` | CSharpier check failed | Run `make public-be-format` |
| `IDE0161` or `IDE0005` build error | Block namespace or unused `using` | Use `namespace X;` and remove the `using` |
| `dev` container port in use | 8210 taken | Set `PUBLIC_BE_DEV_PORT` in `backend/.env` |
| `dev` container build errors after a package change | Stale restore in the `dev-artifacts` or `dev-nuget` volume | `make public-be-down`, then `docker volume rm lcrb-public-portal-backend_dev-artifacts`, then `make public-be-dev-up` |
