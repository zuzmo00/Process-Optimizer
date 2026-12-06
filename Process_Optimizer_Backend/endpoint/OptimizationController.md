# OptimizationController

The dependency matrix of the project's current diagram, and the **optimal plan** for one objective: `Time` (lowest
total duration) or `Cost` (lowest total cost). Ties are broken by the other value. The optimizer is a MILP solved with
SCIP (Google OR-Tools). A diagram with errors → `409`.

Every request needs `Authorization: Bearer <accessToken>` ([AuthController](AuthController.md)); without a valid
token → `401` "Authentication is required." (checked first). Only your own projects: another user's project → `404`,
same as an unknown id.

Examples below use the worked example: `Start → Design → (Backend ‖ Frontend) → Test → Where to deploy? (xor) →
Deploy on-prem (2d, 3000 EUR) | Deploy to cloud (1d, 5000 EUR) → End`.

## Matrix

```http
GET /api/projects/{projectId}/matrix
```

`matrix[i][j] = 1` means node `j` depends on node `i`. Rows and columns are in topological order, so all marks
are above the diagonal. The diagonal holds `parallelizable` (`0` = must not overlap with anything).

```json
{
  "projectId": "a5d1b95e-9b7f-4d46-95f2-5388041ebcec",
  "convention": "matrix[i][j] = 1 means node j depends on node i (i finishes before j starts). Rows and columns are in topological order.",
  "diagonalMeaning": "matrix[i][i] = 1 if node i may overlap in time with other activities, 0 if it needs exclusive execution.",
  "timeUnit": "Days",
  "currency": "EUR",
  "nodes": [
    { "index": 0, "bpmnId": "S", "name": "Kick-off", "kind": "StartEvent", "gatewayDirection": "None" },
    { "index": 1, "bpmnId": "A", "name": "Design", "kind": "Task", "gatewayDirection": "None" }
  ],
  "duration": [0, 5, 0, 10, 8, 0, 4, 0, 2, 1, 0, 0],
  "cost": [0, 4000, 0, 8000, 6000, 0, 2000, 0, 3000, 5000, 0, 0],
  "parallelizable": [true, true, true, true, true, true, false, true, true, true, true, true],
  "matrix": [[1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0], "…"]
}
```

## Optimize

```http
GET /api/projects/{projectId}/optimization?objective=Time
GET /api/projects/{projectId}/optimization?objective=Cost
```

| Field | Meaning |
|---|---|
| `totalDuration`, `totalCost` | The minimal final values of the chosen plan |
| `scenario` | The chosen scenario, same shape as `GET …/scenarios/{index}` (choices, schedule, critical path) |
| `process` | The optimized process in the frontend's own export format (`states`, `branches`), only the steps that run |
| `bpmnXml` | The same process as BPMN XML with a layout, ready for `bpmn-js` `importXML` |

```json
{
  "projectId": "a5d1b95e-9b7f-4d46-95f2-5388041ebcec",
  "objective": "Time",
  "solver": "SCIP",
  "totalDuration": 20,
  "totalCost": 25000,
  "timeUnit": "Days",
  "currency": "EUR",
  "scenario": { "index": 1, "count": 2, "key": "G3=F", "criticalPath": ["S", "A", "G1", "B", "G2", "D", "G3", "F", "G4", "End"], "…": "…" },
  "process": {
    "states": [
      { "id": "F", "name": "Deploy to cloud", "type": "bpmn:Task", "time": "1", "price": "5000", "Depends_on": ["G3"], "Connects_to": ["G4"] }
    ],
    "branches": [
      { "id": "F10", "name": "", "source": "G3", "target": "F", "type": "xor", "condition": null }
    ]
  },
  "bpmnXml": "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<bpmn:definitions …"
}
```

With `objective=Cost` the same diagram gives `G3=E`, 21 days, 23000 EUR.

| Status | When |
|---|---|
| 400 | `objective` missing or not `Time` / `Cost` |
| 401 | no valid bearer token |
| 404 | unknown project (or another user's) |
| 409 | diagram has errors, too many scenarios to index, or no optimal plan within the 10 s solver limit |
