# Endpoints

Base URL: `http://localhost:5212`. JSON in, JSON out.

| Controller | Routes |
|---|---|
| [AuthController](AuthController.md) | `/api/auth/register`, `/login`, `/me` |
| [ProjectController](ProjectController.md) | `/api/projects` |
| [DiagramController](DiagramController.md) | `/api/projects/{projectId}/diagram` |
| [ScenarioController](ScenarioController.md) | `/api/projects/{projectId}/scenario-count`, `/scenarios`, `/resource-limits` |
| [OptimizationController](OptimizationController.md) | `/api/projects/{projectId}/matrix`, `/optimization` |

Authentication: `POST /api/auth/register` and `POST /api/auth/login` are open. Everything else needs the token from
the login:

```http
Authorization: Bearer <accessToken>
```

Projects belong to the user who created them. You only see your own; another user's project answers `404`, the same
as an unknown id. Project names are unique per user. The token expires after 60 minutes: log in again.

Every response is wrapped (the examples in these files show only `data`):

```json
{ "statusCode": 200, "message": "Success", "date": "2026-10-11T18:22:06Z", "errors": null, "data": { } }
```

Error:

```json
{ "statusCode": 400, "message": "One or more validation errors occurred.", "errors": { "Name": ["The project name is required."] } }
```

| Status | When |
|---|---|
| 400 | invalid body or query (for example a missing `objective`) |
| 401 | no valid bearer token (`Authentication is required.`, header `WWW-Authenticate: Bearer`); wrong login (`Invalid e-mail or password.`) |
| 404 | unknown project (or another user's project) or scenario index |
| 409 | duplicate name, e-mail already registered, diagram has errors, too many scenarios, optimizer time limit |
