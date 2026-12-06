# Project Optimizer API

An ASP.NET Core 8 Web API that stores process diagrams for projects and analyses them. The frontend draws a BPMN
diagram, gives tasks a **time** and a **price**, and exports it as JSON (`states` and `branches`). The API turns that
export into a BPMN 2.0 diagram, checks it, and lists every **scenario**: one per combination of choices at
exclusive or inclusive gateways. For each scenario it computes the critical path, total duration and total cost.

Users register and log in; every project belongs to the user who created them, and nobody else can see or change it.

## What it does

1. **Users:** register with a display name, e-mail and password, then log in to get a JWT bearer token (valid for
   60 minutes). Every other endpoint needs `Authorization: Bearer <token>`. To log out, the client discards the token.
2. **Projects:** create, list, read, update and delete **your own** projects. A project has a name (unique among your
   projects), a time unit (Minutes, Hours, Days, Weeks) and a currency. Deleting a project also deletes its diagram.
   Another user's project answers 404, exactly like a project that does not exist.
3. **Diagram:** each project has exactly one diagram. Saving overwrites it; there is no history and the last save
   wins.
   - Save the frontend's JSON export (`PUT …/diagram/json`), or a raw BPMN XML (`PUT …/diagram`).
   - Read it back, or download it as a `.bpmn` file.
4. **Validation (internal, no endpoint):** every save is checked against 17 rules (DV-01 … DV-17) such as "no start
   event", "unreachable node" or "cycle". Issues never block saving; the diagram only carries its `errorCount`,
   `warningCount` and `isOptimizable`. The scenario endpoints answer 409 for a diagram with errors.
5. **Scenarios:** get the scenario count, then fetch the scenarios one by one by index or all at once (up to 1000).
   Each scenario includes the schedule of each activity (earliest/latest start and finish, slack), the critical path,
   the total duration and the total cost. Scenarios are computed on request and never stored.
6. **Resource limits:** the minimum and maximum cost and critical-path duration over all scenarios, using either
   the planned or the pessimistic estimates.
7. **Dependency matrix:** the diagram as a 0/1 matrix (`matrix[i][j] = 1` means `j` depends on `i`) with the
   duration, cost and parallelizable vectors.
8. **Optimization:** choose `Time` or `Cost`; a MILP solver (SCIP from Google OR-Tools) picks the gateway branches
   that minimise it, breaking ties with the other value. The answer has the minimal totals, the optimal scenario
   with its schedule, and the optimized process both as the frontend's `{ states, branches }` JSON and as BPMN XML,
   so the UI can show it directly.

## The frontend JSON format

`PUT /api/projects/{projectId}/diagram/json` takes the frontend export as is:

```json
{
  "states": [
    { "id": "Start", "name": "Start", "type": "bpmn:StartEvent", "time": "", "price": "", "Depends_on": [], "Connects_to": ["Task_1"] },
    { "id": "Task_1", "name": "Pack", "type": "bpmn:Task", "time": "15m", "price": "25 EUR", "Depends_on": ["Start"], "Connects_to": ["End"] },
    { "id": "End", "name": "End", "type": "bpmn:EndEvent", "time": "", "price": "", "Depends_on": ["Task_1"], "Connects_to": [] }
  ],
  "branches": [
    { "id": "Flow_1", "name": "", "source": "Start", "target": "Task_1", "type": "sequence", "condition": null },
    { "id": "Flow_2", "name": "", "source": "Task_1", "target": "End", "type": "sequence", "condition": null }
  ]
}
```

- `type` of a state is a BPMN element type such as `bpmn:Task`, `bpmn:ExclusiveGateway` or `bpmn:EndEvent`.
- `time` and `price` are converted to the project's unit and currency. For example, `15m` becomes `0.010417` in a
  project that counts in Days, and `25 EUR` becomes `25` in a EUR project. A plain number is used as is. A value
  that cannot be converted (such as `25 USD` in a EUR project) is kept as typed and counted as a DV-09 error.
- A branch with `type: "nor"` becomes the default flow of its gateway. A state can have at most one.
- The connections are taken from `branches`. `Depends_on` and `Connects_to` are accepted but ignored (not stored).

The C# classes for this format are in `ProjectOptimizerLib/Model/Process/`: `ProcessDiagram`, `ProcessState`,
`ProcessBranch` and `ProcessBranchTypes`. Use `ProcessDiagram.Parse(json)` to read an export anywhere in the code,
and `diagram.ToJson()` to write one.

## Endpoints

All routes start with `/api`. Every JSON response uses the same envelope:
`{ "statusCode": 200, "message": "Success", "date": "…", "data": … }`. On errors there is no `data`, and validation errors come
with an `errors` object listing the problems for each field.

| Method | Route | Purpose |
|---|---|---|
| POST | `/auth/register` | Create an account (no token needed) |
| POST | `/auth/login` | Log in; returns `accessToken`, `tokenType` (`Bearer`), `expiresAt` and the user (no token needed) |
| GET | `/auth/me` | The logged-in user |
| GET | `/projects` | List your projects, most recently updated first |
| POST | `/projects` | Create a project (starts with a default diagram) |
| GET | `/projects/{id}` | Read a project with its diagram summary |
| PUT | `/projects/{id}` | Replace name, description, time unit and currency |
| DELETE | `/projects/{id}` | Delete a project with everything in it |
| GET | `/projects/{projectId}/diagram` | The diagram, including the BPMN XML |
| PUT | `/projects/{projectId}/diagram/json` | Overwrite the diagram with the frontend JSON export |
| PUT | `/projects/{projectId}/diagram` | Overwrite the diagram with a BPMN XML |
| GET | `/projects/{projectId}/diagram/file` | Download the diagram as `.bpmn` |
| GET | `/projects/{projectId}/scenario-count` | Number of scenarios |
| GET | `/projects/{projectId}/scenarios` | All scenarios (409 above 1000 — then fetch them one by one) |
| GET | `/projects/{projectId}/scenarios/{index}` | One scenario with its schedule and critical path |
| GET | `/projects/{projectId}/resource-limits?basis=` | Cost and duration limits (`Planned` or `Pessimistic`) |
| GET | `/projects/{projectId}/matrix` | Dependency matrix with duration and cost vectors |
| GET | `/projects/{projectId}/optimization?objective=` | Optimal plan for `Time` or `Cost` (ties broken by the other) |

Every route except register and login needs the bearer token. Scenario, matrix and optimization endpoints always use
the project's current diagram.

Status codes:
- **400:** invalid input (for example a missing or unknown `objective`, or a password shorter than 15 characters).
- **401:** no valid bearer token ("Authentication is required."), or a wrong e-mail or password at login
  ("Invalid e-mail or password.").
- **404:** unknown project (or a project of another user) or scenario index.
- **409:** an e-mail address that is already registered, a project name you already use, a diagram that has errors or
  too many scenarios, more than 1000 scenarios for `GET …/scenarios`, or an optimization that the solver could not
  finish within 10 seconds.

## Further documentation

- [endpoint/](endpoint/README.md): one short page per controller with request and response examples.
- [Docs/EndUser/README.md](Docs/EndUser/README.md): for API consumers. Covers workflows, every endpoint, errors and
  the data reference.
- [Docs/Developer/README.md](Docs/Developer/README.md): for maintainers. Covers architecture, services, the analysis
  engine, the database, testing and how to extend the API.

## Run it

Prerequisite: the .NET SDK 8.0. SQLite is embedded, the SCIP MILP solver comes with the `Google.OrTools` NuGet package
(native binaries for Windows, Linux and macOS x64/arm64, nothing to install), and `dotnet-ef` is a local tool.

```bash
dotnet tool restore
dotnet run --project ProjectOptimizerAPI
```

The API listens on `http://localhost:5212`. Swagger UI is at `http://localhost:5212/swagger` in Development: register,
log in, press **Authorize** and paste `data.accessToken`. `ProjectOptimizerAPI/ProjectOptimizerAPI.http` has a
ready-made request for each endpoint, in the order of a typical session (put the token into `@token`).

Tokens are signed with `Jwt:SigningKey` (at least 32 bytes). `appsettings.Development.json` contains a development-only
key; anywhere else set the environment variable `Jwt__SigningKey`, otherwise the API refuses to start. In Development, CORS allows the frontend at `http://localhost:5173` (and `http://localhost:3000`); other
origins go in `Cors:AllowedOrigins` in `appsettings.Development.json`.

## Database

- SQLite file `ProjectOptimizerAPI/projectoptimizer.db`, connection string `DefaultConnection`.
- Migrations are applied on startup. The database starts empty; there is no seed data and there are no demo accounts,
  so register first.
- Tables: `Users`, `Projects` (each with an `OwnerId`) and `Diagrams` (one row per project).
- Migrations: `InitialCreate` and `AddUsers`. `AddUsers` **deletes the projects created before accounts existed**,
  because they have no owner; recreate them after registering. A `projectoptimizer.db` created before the earlier
  migration squash will not start; delete it (see below).
- To reset it, stop the API, delete `projectoptimizer.db` (and any `-shm` / `-wal` files), then start it again.
- To add a migration:

  ```bash
  dotnet ef migrations add <Name> --project ProjectOptimizerAPI --output-dir Migrations
  ```

## Tests

```bash
dotnet test ProjectOptimizer.sln
```

The tests include unit tests for the analysis engine (including a brute-force cross-check of the optimizer) and the services, and integration tests over HTTP with
`WebApplicationFactory`. All of them use in-memory SQLite. Integration tests call the API as a freshly created user
(`ApiWebApplicationFactory.CreateAuthenticatedClient()`); `OwnershipTests` checks every endpoint group for 401 without
a token and for 404 on another user's project.

## Project structure

```
ProjectOptimizerAPI/              web project
  Controllers/                    one controller per resource; thin, they only call a service
  Lib/Service/                    use cases: auth (register, login, JWT, current user), projects, diagrams, scenarios, optimization
  Lib/Analysis/                   the analysis engine (pure, no database)
    ProcessJsonConverter.cs       frontend JSON  -> BPMN XML (with a generated layout)
    BpmnGraphParser.cs            BPMN XML       -> ProcessGraph
    DiagramValidator.cs           ProcessGraph   -> issues (DV-01 … DV-17), used internally
    ProcessStructureAnalyzer.cs   ProcessGraph   -> tree of split/join fragments (scenario structure)
    ScenarioIndexer.cs            scenario index <-> gateway choices
    ScenarioBuilder.cs            choices        -> scenario (with CriticalPathCalculator)
    ResourceLimitCalculator.cs    min/max cost and duration over all scenarios
    DependencyMatrixBuilder.cs    ProcessGraph   -> dependency matrix (DSM)
    ProcessOptimizer.cs           matrix         -> optimal gateway choices (MILP, SCIP via OR-Tools)
    OptimizedProcessExporter.cs   scenario       -> frontend JSON (states, branches)
    DiagramAnalyzer.cs            ties the above together and caches results by content hash
  Lib/Repository/, Lib/Collection/UnitOfWork.cs   database access (EF Core)
  Lib/Database/                   DbContext, entity configuration, startup migration
  Lib/Mapping/                    Mapster mappings from entities to DTOs
  Lib/Middleware/, Lib/Exceptions/  turn exceptions into 400/401/404/409 responses
  Lib/Interface/                  interfaces of the services, repositories and analysis components
  Lib/Helper/                     small utilities (time/price text conversion, hashing, paging, ...)
  Migrations/                     EF Core migrations
ProjectOptimizerLib/              shared class library
  Model/                          database entities: User, Project, Diagram
  Model/Process/                  the frontend JSON format: ProcessDiagram, ProcessState, ProcessBranch
  DTO/                            request and response shapes
  Enum/                           enums used by the API
ProjectOptimizerTests/            xUnit: Unit/, Integration/, Infrastructure/ (test helpers), Fixtures/
```

### How a request flows

`Controller → Service → UnitOfWork / Repository → DbContext`. Every project-scoped service starts at
`ProjectAccessGuard`, which loads the project only if it belongs to the logged-in user (`ICurrentUserService`, read from
the token's `sub` claim). Scenario endpoints go through `ScenarioCatalog`, which loads the project's diagram through
that guard and asks `DiagramAnalyzer` for the cached analysis of its XML.

The diagram is always stored as BPMN XML, even when it arrives as JSON. That way there is only one analysis pipeline,
and a stored diagram can be opened again in any BPMN editor.

### Design notes

| Topic | Decision |
|---|---|
| Users | Own `User` table, passwords hashed with `PasswordHasher<User>` (PBKDF2-HMAC-SHA512, 210 000 iterations), JWT (HS256, 60 minutes) validated for issuer, audience, lifetime and signature; no roles, no refresh tokens |
| Ownership | Projects of other users answer 404, not 403, so their ids cannot be probed; names are unique per user |
| Storage | One diagram per project, overwritten on every save; it keeps the exact XML, its SHA-256 hash, the issue counts and the planned cost/duration limits |
| Validation | Only malformed XML, a DTD, a non-BPMN root, more than 2 MB or more than 1000 nodes are rejected with 400; other issues are only counted on the diagram and never block saving |
| Scenario order | Every scenario has a fixed index and a key such as `G3=F`, so the same diagram always gives the same order |
| Numbers | `decimal` with invariant culture, so results are reproducible |
| Enums | Written as strings in JSON and in the database |
| Caching | Analyses, scenarios, matrices and optimal plans are cached in `IMemoryCache` by the diagram's content hash |
| Optimization | A two-stage MILP on the dependency matrix (minimise the objective, then the other value with the first fixed); the chosen branches are mapped back to a scenario index, so the result equals `GET …/scenarios/{index}` |
