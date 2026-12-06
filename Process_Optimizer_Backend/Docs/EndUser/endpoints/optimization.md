# Dependency matrix and optimization

Controller: `OptimizationController` · route prefix `/api/projects/{projectId}`.

The **dependency matrix** describes the diagram as numbers: which node depends on which, and the duration and cost
of every node. The **optimization** reads that matrix, lets a MILP solver (SCIP, from Google OR-Tools) choose the
branches at every exclusive, event-based and inclusive gateway, and returns the plan with the lowest total duration
(`Time`) or the lowest total cost (`Cost`). When several plans reach the same minimum, the one with the lower other
value wins (lowest cost among the fastest plans, shortest duration among the cheapest plans).

The optimal plan is always one of the diagram's [scenarios](scenarios.md): its totals, schedule and critical path are
exactly what `GET …/scenarios/{index}` returns for the same index. Nothing is stored; both endpoints are computed from
the project's current diagram on request.

Both endpoints require a diagram **without validation errors** (`errorCount` 0, `isOptimizable` `true`); otherwise
they answer **409** `The diagram has errors and cannot be analysed.` The optimization also answers 409
`The diagram has too many scenarios to index.` above 2^53 − 1 scenarios. The optimization never enumerates scenarios,
so it is fast even for millions of them.

Durations are in the project's `timeUnit`, costs in its `currency`.

**Authorization:** every endpoint requires `Authorization: Bearer <accessToken>` (see [auth.md](auth.md)). Without a
valid token the answer is **401** `Authentication is required.` with the header `WWW-Authenticate: Bearer`,
before any other check. You only see and change **your own** projects: a project of another user answers **404**
`Project with id '…' was not found.`, exactly like an id that does not exist.

- [Get the dependency matrix](#get-the-dependency-matrix)
- [Optimize the process](#optimize-the-process)

---

### Get the dependency matrix

`GET /api/projects/{projectId}/matrix`

Returns the Design Structure Matrix of the whole diagram (every event, task and gateway).

**Path parameters**

| Name | Type | Required | Description |
|---|---|---|---|
| `projectId` | GUID | yes | The project. |

**Responses**

| Status | When | Body |
|---|---|---|
| 200 OK | built | `ApiResponse<DependencyMatrixDTO>` |
| 401 Unauthorized | no valid bearer token | error envelope, `Authentication is required.` |
| 404 Not Found | you have no project with this id | error envelope |
| 409 Conflict | the diagram has validation errors | error envelope |

`DependencyMatrixDTO`:

| Field | Type | Description |
|---|---|---|
| `projectId` | GUID | What was analysed. |
| `convention` | string | `matrix[i][j] = 1 means node j depends on node i (i finishes before j starts). Rows and columns are in topological order.` |
| `diagonalMeaning` | string | `matrix[i][i] = 1 if node i may overlap in time with other activities, 0 if it needs exclusive execution.` |
| `timeUnit`, `currency` | `ETimeUnit`, string | Project settings. |
| `nodes` | `MatrixNodeDTO[]` | One per row/column, in order: `index`, `bpmnId`, `name`, `kind` (`EFlowNodeKind`), `gatewayDirection` (`None`, `Split`, `Join`). |
| `duration` | decimal[] | `duration[i]` of node `i` (`po:duration`, 0 when missing). |
| `cost` | decimal[] | `cost[i]` of node `i` (`po:cost`, 0 when missing). |
| `parallelizable` | boolean[] | `po:parallelizable` of node `i` (same as the diagonal). |
| `matrix` | integer[][] | `n × n` 0/1 matrix. |

Order: topological, start events first, end events last, ties by `bpmnId`. Every off-diagonal `1` is therefore
above the diagonal.

```json
{
  "data": {
    "projectId": "a5d1b95e-9b7f-4d46-95f2-5388041ebcec",
    "convention": "matrix[i][j] = 1 means node j depends on node i (i finishes before j starts). Rows and columns are in topological order.",
    "diagonalMeaning": "matrix[i][i] = 1 if node i may overlap in time with other activities, 0 if it needs exclusive execution.",
    "timeUnit": "Days",
    "currency": "EUR",
    "nodes": [
      { "index": 0, "bpmnId": "S", "name": "Kick-off", "kind": "StartEvent", "gatewayDirection": "None" },
      { "index": 1, "bpmnId": "A", "name": "Design", "kind": "Task", "gatewayDirection": "None" },
      "…"
    ],
    "duration": [0, 5, 0, 10, 8, 0, 4, 0, 2, 1, 0, 0],
    "cost": [0, 4000, 0, 8000, 6000, 0, 2000, 0, 3000, 5000, 0, 0],
    "parallelizable": [true, true, true, true, true, true, false, true, true, true, true, true],
    "matrix": [
      [1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
      [0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0],
      "…"
    ]
  },
  "statusCode": 200,
  "message": "Success",
  "date": "2026-12-05T19:08:55.5112934Z",
  "errors": null
}
```

**Example**

```bash
curl "http://localhost:5212/api/projects/{projectId}/matrix" \
  -H "Authorization: Bearer <accessToken>"
```

---

### Optimize the process

`GET /api/projects/{projectId}/optimization?objective={Time|Cost}`

Finds the optimal plan for the chosen objective.

**Path parameters**

| Name | Type | Required | Description |
|---|---|---|---|
| `projectId` | GUID | yes | The project. |

**Query parameters**

| Name | Type | Required | Description |
|---|---|---|---|
| `objective` | `EOptimizationObjective` | yes | `Time`: lowest total duration, ties broken by cost. `Cost`: lowest total cost, ties broken by duration. Case-insensitive. |

**Responses**

| Status | When | Body |
|---|---|---|
| 200 OK | solved | `ApiResponse<OptimizationResultDTO>` |
| 400 Bad Request | `objective` missing (`The objective is required.`) or not `Time`/`Cost` | validation envelope (`errors.Objective`) |
| 401 Unauthorized | no valid bearer token | error envelope, `Authentication is required.` |
| 404 Not Found | you have no project with this id | error envelope |
| 409 Conflict | the diagram has validation errors, more than 2^53 − 1 scenarios, or the solver found no optimal plan within 10 seconds (`The optimizer could not find an optimal plan within the time limit.`) | error envelope |

`OptimizationResultDTO`:

| Field | Type | Description |
|---|---|---|
| `projectId` | GUID | What was optimized. |
| `objective` | `EOptimizationObjective` | The objective used. |
| `solver` | string | The MILP solver, `SCIP`. |
| `totalDuration` | decimal | Critical-path duration of the optimal plan (the minimum when `objective` is `Time`). |
| `totalCost` | decimal | Total cost of the optimal plan (the minimum when `objective` is `Cost`). |
| `timeUnit`, `currency` | `ETimeUnit`, string | Project settings. |
| `scenario` | `ScenarioDTO` | The optimal scenario with its choices, activities (schedule, slack, critical flag) and critical path; see [Get one scenario](scenarios.md#get-one-scenario). |
| `process` | object | The optimized process in the **frontend's export format**: `states` (`id`, `name`, `type`, `time`, `price`, `Depends_on`, `Connects_to`) and `branches` (`id`, `name`, `source`, `target`, `type`, `condition`). Only the nodes and flows that run are included; `time` and `price` are plain numbers in the project's unit and currency. |
| `bpmnXml` | string | The same optimized process as BPMN 2.0 XML with a generated layout. Load it into the editor with `bpmn-js` `importXML` to show it. |

```json
{
  "data": {
    "projectId": "a5d1b95e-9b7f-4d46-95f2-5388041ebcec",
    "objective": "Time",
    "solver": "SCIP",
    "totalDuration": 20,
    "totalCost": 25000,
    "timeUnit": "Days",
    "currency": "EUR",
    "scenario": {
      "projectId": "a5d1b95e-9b7f-4d46-95f2-5388041ebcec",
      "orderingVersion": 1,
      "index": 1,
      "count": 2,
      "key": "G3=F",
      "choices": [ { "gatewayId": "G3", "gatewayKind": "ExclusiveGateway", "isControllable": true, "chosenTargetIds": ["F"] } ],
      "elementIds": ["S", "A", "G1", "B", "C", "G2", "D", "G3", "F", "G4", "End"],
      "sequenceFlowIds": ["F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F10", "F12", "F13"],
      "activities": [
        { "bpmnId": "A", "name": "Design", "kind": "Task", "duration": 5, "cost": 4000, "parallelizable": true,
          "earliestStart": 0, "earliestFinish": 5, "latestStart": 0, "latestFinish": 5, "slack": 0, "isCritical": true },
        "…"
      ],
      "criticalPath": ["S", "A", "G1", "B", "G2", "D", "G3", "F", "G4", "End"],
      "pathCount": 2,
      "totalDuration": 20,
      "sequentialDuration": 28,
      "totalCost": 25000,
      "hasExclusiveActivities": true,
      "hasMissingEstimates": false,
      "timeUnit": "Days",
      "currency": "EUR"
    },
    "process": {
      "states": [
        "…",
        { "id": "G3", "name": "Where to deploy?", "type": "bpmn:ExclusiveGateway", "time": "", "price": "", "Depends_on": ["D"], "Connects_to": ["F"] },
        { "id": "F", "name": "Deploy to cloud", "type": "bpmn:Task", "time": "1", "price": "5000", "Depends_on": ["G3"], "Connects_to": ["G4"] },
        "…"
      ],
      "branches": [
        "…",
        { "id": "F10", "name": "", "source": "G3", "target": "F", "type": "xor", "condition": null },
        "…"
      ]
    },
    "bpmnXml": "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<bpmn:definitions xmlns:bpmn=\"http://www.omg.org/spec/BPMN/20100524/MODEL\" …"
  },
  "statusCode": 200,
  "message": "Success",
  "date": "2026-12-05T19:08:55.647791Z",
  "errors": null
}
```

The same diagram with `objective=Cost` returns scenario `G3=E` with `totalDuration` 21 and `totalCost` 23000.

Notes:

- Like the scenarios, the duration is the critical-path length and ignores `parallelizable = false`
  (`scenario.hasExclusiveActivities` tells you when that matters).
- Activities without `po:duration`/`po:cost` count as 0 (`scenario.hasMissingEstimates` is then `true`).
- The same diagram and objective always give the same answer; results are cached by diagram content.

**Example**

```bash
curl "http://localhost:5212/api/projects/{projectId}/optimization?objective=Cost" \
  -H "Authorization: Bearer <accessToken>"
```
