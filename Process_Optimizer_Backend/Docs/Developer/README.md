# Project Optimizer API — Developer guide

This guide is for developers who maintain the **Project Optimizer API** (phase 1 plus the users, authentication and optimization parts of phase 2). It explains how the code is
built, what each file, class and method does, how the data is stored, and how to change the code safely.

## Purpose

The API stores projects. Each project has exactly one BPMN 2.0 process diagram; saving a diagram overwrites it (there
is no version history). A diagram arrives either as BPMN XML or as the frontend's JSON export (`states` and
`branches`), which is converted to BPMN XML. The API parses and validates the diagram on every save and stores its
error and warning counts. When a diagram is well structured, the API lists its
*scenarios*: each scenario is one combination of exclusive or inclusive gateway choices. For every scenario the API
computes the critical path (CPM schedule), the total duration and the total cost. It also computes the cost and
duration limits over all scenarios. Finally, it converts the diagram into a dependency matrix and runs a MILP
optimizer (SCIP through Google OR-Tools) on it that returns the fastest or the cheapest scenario, with ties broken by
the other value, together with the optimized process as frontend JSON and BPMN XML.

Users register and log in with an e-mail address and a password and receive a JWT bearer token. Every endpoint
except register and login needs that token. Each project belongs to exactly one user: other users' projects answer
404 as if they did not exist, and project names are unique per user ([authentication.md](authentication.md)). The
optimizer runs synchronously inside the request; the asynchronous optimization-run job model of spec doc 05 is not
built.

## Tech stack

The versions come from the csproj files and `.config/dotnet-tools.json`.

| Component | Version | Where |
|---|---|---|
| .NET / ASP.NET Core | `net8.0` (SDK 8.0.425 used by the build) | all three projects |
| Entity Framework Core + SQLite provider | `Microsoft.EntityFrameworkCore.Sqlite` 8.0.31 | `ProjectOptimizerAPI`, `ProjectOptimizerTests` |
| EF Core design-time | `Microsoft.EntityFrameworkCore.Design` 8.0.31 | `ProjectOptimizerAPI` |
| `dotnet-ef` local tool | 8.0.31 | `.config/dotnet-tools.json` |
| Mapster | 10.0.13 (+ `Mapster.DependencyInjection` 10.0.13) | `ProjectOptimizerAPI` |
| Swashbuckle (Swagger UI + OpenAPI) | `Swashbuckle.AspNetCore` 10.3.0 | `ProjectOptimizerAPI` |
| In-memory cache | `Microsoft.Extensions.Caching.Memory` (part of the shared framework) | `ProjectOptimizerAPI` |
| MILP solver | `Google.OrTools` 9.15.6755 (linear solver with the bundled SCIP backend; native runtimes for win/linux/osx) | `ProjectOptimizerAPI` |
| xUnit | 2.5.3 (+ `xunit.runner.visualstudio` 2.5.3, `Microsoft.NET.Test.Sdk` 17.8.0) | `ProjectOptimizerTests` |
| JWT bearer authentication | `Microsoft.AspNetCore.Authentication.JwtBearer` 8.0.31 | `ProjectOptimizerAPI` |
| ASP.NET Core integration testing | `Microsoft.AspNetCore.Mvc.Testing` 8.0.31 | `ProjectOptimizerTests` |
| Fake time | `Microsoft.Extensions.TimeProvider.Testing` 10.10.0 | `ProjectOptimizerTests` |
| Coverage collector | `coverlet.collector` 6.0.0 | `ProjectOptimizerTests` |

## Index

| File | Content |
|---|---|
| [architecture.md](architecture.md) | Layers, request flow diagram, project split, cross-cutting concerns, design decisions |
| [project-structure.md](project-structure.md) | Full folder tree and a file → responsibility table |
| [controllers.md](controllers.md) | Every controller, every action → route → service method → status codes |
| [authentication.md](authentication.md) | JWT options, register and login, token claims and validation, how project ownership is enforced, the 401 envelope, Swagger, test helpers, what is not built |
| [services.md](services.md) | Every service and service helper, with each method, its rules and its exceptions, plus the analysis engine components (BPMN parser, validator, structure tree, scenario indexing, CPM, resource limits, caching) |
| [repositories-and-unit-of-work.md](repositories-and-unit-of-work.md) | `Repository<TEntity>`, the user, project and diagram repositories (including the owner-filtered project queries), the unit of work and the transaction boundary |
| [dtos-and-mapping.md](dtos-and-mapping.md) | Every DTO with its fields and validation, the frontend JSON format classes, and the Mapster configurations |
| [database.md](database.md) | SQLite, ER diagram, tables, indexes, cascade rules, migrations, resetting the database |
| [validation-and-errors.md](validation-and-errors.md) | Formal and business validation, exceptions → status codes, the full rule list |
| [testing.md](testing.md) | Test project layout, infrastructure, how to run the tests, what each test class covers |
| [configuration-and-running.md](configuration-and-running.md) | appsettings keys, launch profiles, ports, `dotnet` commands |
| [extending.md](extending.md) | Step-by-step recipe for adding a new entity or feature |

The API consumer guide is in [../EndUser/README.md](../EndUser/README.md).

## How a request flows

1. Kestrel receives the request. The pipeline in `Program.cs` runs in this order: exception handler → Swagger
   (Development only) → HTTPS redirection → CORS policy `Frontend` → authentication (JWT bearer) → authorization →
   controllers. `[Authorize]` on `ApiControllerBase` makes every action except register and login answer 401
   `"Authentication is required."` without a valid token, before model binding.
2. Routing selects an action on a controller that derives from `ApiControllerBase`. Route constraints
   (`{id:guid}`, `{projectId:guid}`, `{index:long}`) reject malformed ids before any code runs. The result is
   an empty 404 from routing, not an envelope.
3. `[ApiController]` binds the body or query DTO and runs the Data Annotations. If validation fails,
   `InvalidModelStateResponseFactory` returns a 400 `ApiResponse` that contains an `errors` dictionary.
4. The action calls one `I*Service` method. Controllers contain no logic.
5. The service checks through `IProjectAccessGuard` that the project exists and belongs to the caller
   (`ICurrentUserService.UserId`, read from the token's `sub` claim); otherwise it answers 404. Analysis requests also go through
   `IDiagramResolver` and `IScenarioCatalog`. Business rules are enforced by small `Ensure…` guard methods.
6. Data access goes through `IUnitOfWork` → `I*Repository` → `ProjectOptimizerDbContext` (SQLite). Read queries
   use `AsNoTracking()` and Mapster `ProjectToType<T>()` projections.
7. Diagram work (parse → validate → structure tree → scenarios → CPM → limits) is done by the singleton components
   in `Lib/Analysis`, behind `IDiagramAnalyzer`. The results are cached in `IMemoryCache`, keyed by the SHA-256
   hash of the XML.
8. Writes are committed once per request with `SaveChangesAsync()`, or with `SaveChangesOrConflictAsync(message)`,
   which turns a unique-index violation into a 409.
9. The controller wraps the result with `Success(...)` (200) or `Created(...)` (201 + `Location`), or returns
   `NoContent()` (204). The one exception is the `.bpmn` file download, which returns a raw XML file.
10. Any exception goes to `ApiExceptionHandler`. `ApiException` subclasses become 400/401/404/409,
    `BadHttpRequestException` becomes its own status (for example 413), and everything else becomes 500.
    Each of these is returned as an `ApiResponse` envelope.
