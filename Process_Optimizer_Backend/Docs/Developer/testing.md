# Testing

## Layout

```
ProjectOptimizerTests/
├── Fixtures/                     .bpmn files copied to the output directory
│   ├── worked-example.bpmn
│   ├── Parsing/                  bpmn2-prefix, default-namespace, bpmn-js-generated, xxe, billion-laughs
│   └── Validation/               dv-01 … dv-17 (one fixture per diagram issue code)
├── Infrastructure/               shared test helpers
├── Unit/Analysis/                analysis engine, no database
├── Unit/Service/                 services + repositories on in-memory SQLite
└── Integration/Controller/       full HTTP pipeline through WebApplicationFactory
```

There are 473 test methods (384 unit, 89 integration; 440 `[Fact]`, 33 `[Theory]`), which run as 682 test cases
(last run 2026-12-05: 682 passed).

Test names follow `Method_Scenario_ExpectedResult`. Namespaces follow the folders, for example
`ProjectOptimizerTests.Unit.Service`.

## Infrastructure

| Class | Purpose |
|---|---|
| `SqliteTestDatabase` | Opens a private `Data Source=:memory:` connection, keeps it open, and creates the schema with `EnsureCreated()` (test-only; the application uses migrations). `CreateDbContext()` returns a context on that connection. |
| `ServiceTestBase` | Base class for service tests. Builds a real `UnitOfWork` with the three repositories, inserts a default user `Owner` (`owner@test.local`), sets `CurrentUser` (a `TestCurrentUserService`) to that user, and builds `ProjectAccessGuard` (with `CurrentUser`), `DiagramResolver`, `ScenarioCatalog`, a `FakeTimeProvider` fixed at `2026-01-15T09:00:00Z`, `AnalysisTestComponents` and a `TestDataBuilder` whose default owner is `Owner`, plus `LoadProjectAsync(id)` / `LoadDiagramAsync(projectId)` (no-tracking reads for assertions). Scans the Mapster configs once. `Dispose` closes the context and the database. |
| `TestCurrentUserService` | `ICurrentUserService` with a settable `UserId`; service tests switch the caller by setting it. |
| `AnalysisTestComponents` | Wires every real analysis component (parser, structure analyzer, validator, indexer, CPM, builder, limits, a size-limited `MemoryCache`, analyzer, `DiagramFactory`) without DI. `Analyze(xml)` hashes the XML and analyses it. |
| `TestDataBuilder` | Inserts test rows directly, using the real `DiagramFactory`: `static NewUser(email?)` (a `User` with a unique e-mail unless one is given and the placeholder hash `not-a-real-hash`; not saved), `AddUserAsync(email?)` (saves one), `AddProjectAsync(name?, bpmnXml?, timeUnit, currency, ownerId?)` (owned by `ownerId` or the default owner; its diagram is the given XML or the default diagram), `SetDiagramAsync(project, xml)` (overwrites the diagram). |
| `BpmnDiagramBuilder` | Fluent builder for BPMN XML (`StartEvent`, `EndEvent`, `Task`, `Gateway`, `Node`, `Flow`, `Raw`, `Build`), plus generators `SequentialExclusiveChoices(n)` (2^n scenarios) and `Chain(n)`. |
| `BpmnFixtures` | Loads fixture files (`WorkedExample`, `Load(path)`), plus the small diagrams `DisconnectedDiagram()` and `InclusiveSplitDiagram()`. |
| `ProcessJsonFixtures` | Builds frontend exports from `ProcessState` / `ProcessBranch` (`State`, `Branch`, `Diagram`), plus the sample export (`SampleStates`, `SampleBranches`) and an exclusive-choice export (`ExclusiveChoiceStates`, `ExclusiveChoiceBranches`). |
| `RandomDiagramGenerator` | `Generate(seed)` produces random well-structured diagrams for the resource-limit cross-check in `ResourceLimitCalculatorTests`. |
| `ApiWebApplicationFactory` | `WebApplicationFactory<Program>` in `Development` (so the Development signing key applies). It replaces the DbContext options with a shared in-memory SQLite connection. Startup still runs the migrations, so each class starts with an empty database and creates its own users and projects. `CreateAnonymousClient()` returns a client without a token. `CreateAuthenticatedClient(email?)` inserts a **fresh** user and sets `Authorization: Bearer` to a token minted by the real `ITokenService`, so the real JWT pipeline validates it; each call is a different user. Every integration test class uses it, except `AuthControllerTests`, which works with an anonymous client and logs in through the API; `OwnershipTests` uses both. |
| `HttpClientJsonExtensions` | `ReadApiResponseAsync<T>`, `ReadApiErrorAsync`, `PostAndReadDataAsync<T>`, and the shortcuts `CreateProjectAsync`, `CreateProjectWithDiagramAsync`, `SaveDiagramAsync` (a `PUT …/diagram` that returns the `DiagramDTO`). |
| `ApiResponseAssertions` | `AssertApiErrorAsync(status, message?)`, `AssertApiErrorContainingAsync`, `AssertValidationErrorAsync(field)`. |
| `ScenarioAssertions` | `AssertReference(ref, index, key)` for `ScenarioRefDTO`. |

## How to run

From the repository root:

```bash
dotnet restore
dotnet build ProjectOptimizer.sln -warnaserror
dotnet test ProjectOptimizer.sln
dotnet test ProjectOptimizer.sln --filter "FullyQualifiedName~ProjectOptimizerTests.Unit.Analysis"
dotnet test ProjectOptimizer.sln --filter "FullyQualifiedName~ScenarioControllerTests"
dotnet test ProjectOptimizer.sln --collect:"XPlat Code Coverage"
```

The tests need no external services and use in-memory SQLite databases:

- **Service tests** get a fresh database per test, because xUnit creates a new `ServiceTestBase` instance for each
  test.
- **Integration test classes** share one `ApiWebApplicationFactory` (and its database) per class through
  `IClassFixture<ApiWebApplicationFactory>`. The project-scoped classes create their client with
  `factory.CreateAuthenticatedClient()`, so their projects belong to a user of their own.

## What each test class covers

### Unit/Analysis

| Class | Covers |
|---|---|
| `BpmnGraphParserTests` | Worked-example graph; namespace prefixes and default namespace; culture-independent decimals; every supported element kind; XXE, billion laughs, DTD, malformed XML, non-BPMN root (BR-08); 2 MB and 1000-node limits incl. boundaries (BR-17); DV-01, 04, 05, 09, 16; default flows, conditions, names, duplicate ids, event-based gateways |
| `DiagramValidatorTests` | DV-02 … DV-17 one by one, gating of DV-06 / DV-07 / DV-12, warnings-only stays optimizable, deterministic issue order, one fixture per DV code |
| `ProcessStructureAnalyzerTests` | Worked-example tree, join matching, empty branches, several start/end events, nested counts, inclusive counts, counts beyond `long`, DV-12 cases |
| `ScenarioIndexerTests` | Unrank order (exclusive, inclusive, nested, sequences), gateway kind and controllability, determinism, key formatting; `Rank` of the worked example, missing choice, and `Rank(Unrank(i)) = i` for every scenario of several diagrams |
| `ScenarioBuilderTests` | Golden scenarios 0 and 1 (21 d / 23 000 and 20 d / 25 000), sequential duration, slack of `C`, element / flow ids, critical path, path count, activity selection, flags, determinism |
| `CriticalPathCalculatorTests` | Chains, parallel branches, slack, several ends, ties, duplicate edges, empty input, normalisation |
| `ResourceLimitCalculatorTests` | Golden limits and references, pessimistic basis, inclusive rules, tie-breaking, joint worst case, exclusive durations, notes, index limit, random cross-check |
| `DiagramAnalyzerTests` | Cache hits per hash and per index, worked-example analysis, default diagram without structure, malformed XML, invalid-operation guards, 1000-node performance |
| `DiagramFactoryTests` | `Create` and `Apply`: summary and planned limits, hash and size, `UpdatedAt`, null limits for non-optimizable diagrams, BR-09; a rejected XML leaves the diagram unchanged |
| `MetricTextConverterTests` | Blank, plain numbers, every time unit and combined units, rounding, matching currency codes and symbols, other currencies and unreadable text kept |
| `ProcessJsonConverterTests` | Frontend sample export, unit conversion per project unit, original texts, default flows and conditions, DI for every node and branch, layout, cycles, artifacts, DV-04 / DV-05 / DV-09 passthrough, generated-id collisions, invalid / duplicate ids, invalid types, two default branches |
| `ProcessDiagramTests` | `ProcessDiagram.Parse` of a frontend export, `ToJson` round trip with the frontend property names (`Depends_on`, `Connects_to`), `ProcessBranch.IsDefault` only for `nor` |
| `TopologicalOrderTests` | Priority order, cycles, duplicate and unknown edges |
| `DependencyMatrixBuilderTests` | Worked example: node order and the exact Full matrix of spec §2.9, predecessors/successors, DTO vectors and node fields; random diagrams are strictly upper-triangular with one mark per distinct flow |
| `ProcessOptimizerTests` | Worked example: `Time` → `G3=F` (20 d / 25 000), `Cost` → `G3=E` (21 d / 23 000); tie-breaks on both objectives incl. fractional values; inclusive split; diagram without choices; cache hit; 30 random diagrams compared with the brute-force lexicographic minimum over all their scenarios |

### Unit/Service

| Class | Covers |
|---|---|
| `AuthServiceTests` | Register (normalised e-mail, trimmed display name, hashed password, BR-01 in other casing persists nothing, VAL-03 after trimming), login (Bearer token expiring after 60 minutes, the same 401 for a wrong password and an unknown e-mail, BR-22 rehash), current user (found; deleted → 404) |
| `JwtTokenServiceTests` | Claims `sub`, `email`, `name`, issuer, audience, `iat`, expiry and `alg = HS256`; the token validates with the configured key and not with another key |
| `ProjectServiceTests` | Create (defaults, trimming, BR-04, BR-05, owned by the current user, a name used by another user is allowed), list (`UpdatedAt` descending, stored limits of the diagram, other users' projects not listed), get, update (BR-15, BR-23, own name), delete (cascade); another user's project → 404 on get, update and delete without changes; deleting the owner cascades to projects and diagrams |
| `DiagramServiceTests` | Get, overwrite (BR-08, BR-09, BR-15, BR-17), JSON save (conversion with project units, 400, 404), file download name sanitising |
| `ScenarioServiceTests` | Count (BR-11, BR-12 at 52/53/54 binary choices), get (BR-30), all scenarios (index order, equal to the single scenarios, more than 1000 scenarios, BR-11, BR-12), resource limits (golden values, basis, above-index-limit) |
| `ScenarioCatalogTests` | Optimizable / indexed diagram guards, unknown project |
| `OptimizationServiceTests` | Matrix (project units, 404, 409); optimization for both objectives, the optimized process in frontend format (types, numbers, `Depends_on`/`Connects_to`, branch types), BPMN XML that analyses back to the same makespan, missing objective, BR-11, BR-12, 40 binary choices without enumeration, 404 |
| `DiagramResolverTests` | Resolved XML, hash and project context; unknown project |
| `ProjectAccessGuardTests` | IR-01 guard; another user's project gives the same 404 as an unknown id (both methods) |

### Integration/Controller

| Class | Covers |
|---|---|
| `AuthControllerTests` | Register (201 without password, `Location` `/api/auth/me`, 409, formal 400 per field, display name too short after trimming), login (token that authenticates `GET /api/auth/me`, the same 401 for a wrong password and an unknown e-mail, formal 400), `me` without a token → 401 envelope, the OpenAPI document declares the bearer security scheme |
| `OwnershipTests` | Every project-scoped endpoint (13 routes) and the collection endpoints and `me` answer 401 with the envelope and `WWW-Authenticate: Bearer` without a token; an invalid token → 401; Alice gets 404 on every endpoint of Bob's project and Bob's project and diagram stay unchanged; lists are per user; the same name is allowed for two users but not twice for one |
| `ProjectControllerTests` | Every project endpoint with envelope, `Location`, 400 / 404 / 409 cases |
| `DiagramJsonControllerTests` | JSON save of a frontend export (200, generated XML), scenario endpoints after a JSON save, field validation, duplicate id, unknown project |
| `DiagramControllerTests` | Every diagram endpoint, overwrite on save, XXE / billion-laughs / oversized bodies, 3 MiB request limit, XML attachment |
| `ScenarioControllerTests` | Count, all scenarios (incl. 409 above 1000), single scenario, resource limits incl. negative index, invalid basis and 409 cases |
| `OptimizationControllerTests` | Matrix envelope, 404, 409; optimization for `Time`, `Cost` and lower-case `cost`; frontend property names in the JSON; 400 for a missing or unknown objective; 404; 409 for errors and too many scenarios |
