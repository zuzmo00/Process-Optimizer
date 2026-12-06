# Process-Optimizer

Model a business process as a BPMN diagram, give each task a time and a price, and let the backend work out every
possible scenario with its critical path, duration and cost, and find the fastest or the cheapest plan with a MILP
solver. Users register and log in, and each user only sees and manages their own projects.

| Part | What it is | Docs |
|---|---|---|
| `Process_Optimizer_Frontend/` | React + bpmn-js editor that exports the diagram as JSON (`states`, `branches`) | [Frontend README](Process_Optimizer_Frontend/README.md) |
| `Process_Optimizer_Backend/` | ASP.NET Core 8 API with register/login (JWT) and per-user projects that stores the diagrams, validates them, computes the scenarios and optimizes the process for time or cost | [Backend README](Process_Optimizer_Backend/README.md) |

Quick start:

```bash
# backend: http://localhost:5212 (Swagger at /swagger)
cd Process_Optimizer_Backend && dotnet tool restore && dotnet run --project ProjectOptimizerAPI

# frontend: http://localhost:5173
cd Process_Optimizer_Frontend && npm install && npm run dev
```

Register with `POST /api/auth/register`, log in with `POST /api/auth/login`, and send the returned token as
`Authorization: Bearer <token>` on every `/api/projects…` request. The frontend's JSON export is saved with
`PUT /api/projects/{projectId}/diagram/json` (it overwrites the diagram); see the backend README for the format and all
endpoints.
