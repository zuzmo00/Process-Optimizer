# Controllers

Every controller derives from `ApiControllerBase` (`[ApiController]`, `[Authorize]`, `[Produces("application/json")]`).
It depends on exactly one service interface and contains one expression or two statements per action. Every action has XML
documentation and one `[ProducesResponseType]` per status code, so Swagger shows the same table as below.

Common behaviour:

- **400 from model validation.** This applies to any action with a body or query DTO, and to `GetScenario` (the
  `[Range]` on `index`). The response is produced automatically by `InvalidModelStateResponseFactory`.
- **Route constraints.** A route value that does not match `guid` or `long` gives an empty 404 from routing.
- **401 without a valid token.** `[Authorize]` on `ApiControllerBase` applies to every action. Only
  `AuthController.Register` and `Login` carry `[AllowAnonymous]`. Every other action declares
  `[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]` and a
  `<response code="401">No valid bearer token was sent.</response>`. The 401 envelope
  (`"Authentication is required."`, `WWW-Authenticate: Bearer`) is written by the JWT bearer handler before model
  binding, so it comes before any 400. There are no roles, so no action returns 403
  ([authentication.md](authentication.md)).
- **404 for another user's project.** Every action with a project id answers 404 both for an unknown id and for a
  project of another user; the XML docs describe it as "You have no project with the given identifier.", and the
  envelope message is `Project with id '<id>' was not found.`.

`ApiControllerBase` helpers:

| Helper | Result |
|---|---|
| `Success<TData>(TData data)` | `200 OK` with `ApiResponse<TData>` (`message = "Success"`) |
| `Created<TData>(string actionName, object routeValues, TData data)` | `201 Created` via `CreatedAtAction`, with `ApiResponse<TData>` (`statusCode = 201`) and a `Location` header |

## AuthController

Route prefix `api/auth` · depends on `IAuthService`.

| Action | Route | Calls | Status codes |
|---|---|---|---|
| `Register([FromBody] RegisterDTO request)` (`[AllowAnonymous]`) | `POST /api/auth/register` | `RegisterAsync(request)` | 201 `UserDTO`, `Location` → `GetCurrentUser` (`/api/auth/me`) · 400 · 409 |
| `Login([FromBody] LoginDTO request)` (`[AllowAnonymous]`) | `POST /api/auth/login` | `LoginAsync(request)` | 200 `LoginResultDTO` · 400 · 401 `Invalid e-mail or password.` |
| `GetCurrentUser()` | `GET /api/auth/me` | `GetCurrentUserAsync()` | 200 `UserDTO` · 401 · 404 (the account no longer exists) |

`Register` uses `Created(nameof(GetCurrentUser), new { }, user)`, so the `Location` header points to `/api/auth/me`.
There is no logout action; the client discards the token.

## ProjectController

Route prefix `api/projects` · depends on `IProjectService`.

| Action | Route | Calls | Status codes |
|---|---|---|---|
| `ListProjects()` | `GET /api/projects` | `ListProjectsAsync()` | 200 `List<ProjectListItemDTO>` (the caller's projects, most recently updated first) · 401 |
| `CreateProject([FromBody] ProjectCreateDTO request)` | `POST /api/projects` | `CreateProjectAsync(request)` | 201 `ProjectDetailsDTO` (owned by the caller), `Location` → `GetProject` · 400 · 401 · 409 (the caller already has a project with this name) |
| `GetProject(Guid id)` | `GET /api/projects/{id}` (`{id:guid}`) | `GetProjectAsync(id)` | 200 `ProjectDetailsDTO` · 401 · 404 |
| `UpdateProject(Guid id, [FromBody] ProjectUpdateDTO request)` | `PUT /api/projects/{id}` | `UpdateProjectAsync(id, request)` | 204 · 400 · 401 · 404 · 409 |
| `DeleteProject(Guid id)` | `DELETE /api/projects/{id}` | `DeleteProjectAsync(id)` | 204 · 401 · 404 |

## DiagramController

Route prefix `api/projects/{projectId:guid}/diagram` · depends on `IDiagramService`.

| Action | Route | Calls | Status codes |
|---|---|---|---|
| `GetDiagram(Guid projectId)` | `GET /api/projects/{projectId}/diagram` | `GetDiagramAsync(projectId)` | 200 `DiagramDTO` · 401 · 404 |
| `SaveDiagram(Guid projectId, [FromBody] DiagramSaveDTO request)` | `PUT /api/projects/{projectId}/diagram` | `SaveDiagramAsync(projectId, request)` | 200 `DiagramDTO` · 400 · 401 · 404 · 413 |
| `SaveJsonDiagram(Guid projectId, [FromBody] ProcessDiagram request)` | `PUT /api/projects/{projectId}/diagram/json` | `SaveJsonDiagramAsync(projectId, request)` | 200 `DiagramDTO` · 400 · 401 · 404 · 413 |
| `DownloadDiagram(Guid projectId)` | `GET /api/projects/{projectId}/diagram/file` | `GetDiagramFileAsync(projectId)` | 200 `application/xml` file · 401 · 404 (JSON envelopes) |

Notes:

- Both save actions overwrite the project's single diagram and answer 200 (not 201): no new resource is created. The
  JSON save binds the frontend export (`ProcessDiagram`) directly as the body.
- `SaveDiagram` and `SaveJsonDiagram` have `[RequestSizeLimit(AnalysisLimits.MaxSaveRequestBytes)]` (3 × 1024 × 1024
  bytes). A larger body
  makes Kestrel throw `BadHttpRequestException`, which `ApiExceptionHandler` maps to 413
  `"The request body is too large."`.
- `DownloadDiagram` returns `File(Encoding.UTF8.GetBytes(file.Content), "application/xml", file.FileName)`. The
  `Content-Disposition` header is `attachment; filename="<project name>.bpmn"`, and the body has no envelope.

## ScenarioController

Route prefix `api/projects/{projectId:guid}` · depends on `IScenarioService`.

| Action | Route | Calls | Status codes |
|---|---|---|---|
| `GetScenarioCount(Guid projectId)` | `GET /api/projects/{projectId}/scenario-count` | `GetScenarioCountAsync(projectId)` | 200 `ScenarioCountDTO` · 401 · 404 · 409 |
| `GetAllScenarios(Guid projectId)` | `GET /api/projects/{projectId}/scenarios` | `GetAllScenariosAsync(projectId)` | 200 `List<ScenarioDTO>` (index order) · 401 · 404 · 409 |
| `GetScenario(Guid projectId, [Range(0, long.MaxValue)] long index)` | `GET /api/projects/{projectId}/scenarios/{index}` (`{index:long}`) | `GetScenarioAsync(projectId, index)` | 200 `ScenarioDTO` · 400 · 401 · 404 · 409 |
| `GetResourceLimits(Guid projectId, [FromQuery] ResourceLimitsQueryDTO query)` | `GET /api/projects/{projectId}/resource-limits?basis=` | `GetResourceLimitsAsync(projectId, query)` | 200 `ResourceLimitsDTO` · 400 · 401 · 404 · 409 |

The `[Range]` on `index` is declared as
`[Range(typeof(long), "0", "9223372036854775807", ErrorMessage = "The scenario index must be zero or greater.")]`.
Without it, `{index:long}` would accept negative values.

There is no endpoint for the parsed graph or the validation issues. A diagram with errors answers 409
`"The diagram has errors and cannot be analysed."` on all four scenario endpoints; `scenario-count`, `scenarios` and
`scenarios/{index}` also answer 409 when the scenario count is too large to index. `scenarios` takes no query
parameters and answers 409 `"The diagram has more than 1000 scenarios; request them one by one."` when the count is
above `AnalysisLimits.MaxListedScenarios`.

## OptimizationController

Route prefix `api/projects/{projectId:guid}` · depends on `IOptimizationService`.

| Action | Route | Calls | Status codes |
|---|---|---|---|
| `GetMatrix(Guid projectId)` | `GET /api/projects/{projectId}/matrix` | `GetMatrixAsync(projectId)` | 200 `DependencyMatrixDTO` · 401 · 404 · 409 |
| `Optimize(Guid projectId, [FromQuery] OptimizationQueryDTO query)` | `GET /api/projects/{projectId}/optimization?objective=` | `OptimizeAsync(projectId, query)` | 200 `OptimizationResultDTO` · 400 · 401 · 404 · 409 |

`objective` is `[Required]`, so a missing value is a formal 400 before the action runs. Both actions are `GET`
because nothing is stored: the result is a pure function of the current diagram and the objective.

## Endpoint inventory (18 operations)

| # | Method | Path | Controller | Token |
|---|---|---|---|---|
| 1 | POST | `/api/auth/register` | Auth | anonymous |
| 2 | POST | `/api/auth/login` | Auth | anonymous |
| 3 | GET | `/api/auth/me` | Auth | required |
| 4 | GET | `/api/projects` | Project | required |
| 5 | POST | `/api/projects` | Project | required |
| 6 | GET | `/api/projects/{id}` | Project | required |
| 7 | PUT | `/api/projects/{id}` | Project | required |
| 8 | DELETE | `/api/projects/{id}` | Project | required |
| 9 | GET | `/api/projects/{projectId}/diagram` | Diagram | required |
| 10 | PUT | `/api/projects/{projectId}/diagram` | Diagram | required |
| 11 | PUT | `/api/projects/{projectId}/diagram/json` | Diagram | required |
| 12 | GET | `/api/projects/{projectId}/diagram/file` | Diagram | required |
| 13 | GET | `/api/projects/{projectId}/scenario-count` | Scenario | required |
| 14 | GET | `/api/projects/{projectId}/scenarios` | Scenario | required |
| 15 | GET | `/api/projects/{projectId}/scenarios/{index}` | Scenario | required |
| 16 | GET | `/api/projects/{projectId}/resource-limits` | Scenario | required |
| 17 | GET | `/api/projects/{projectId}/matrix` | Optimization | required |
| 18 | GET | `/api/projects/{projectId}/optimization` | Optimization | required |
