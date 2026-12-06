# Project Optimizer API — user guide

The Project Optimizer API stores projects whose plan is drawn as a **BPMN 2.0 diagram**. The frontend sends the
diagram as its JSON export (`states` and `branches`, with a `time` and a `price` per task), which the API converts
to BPMN XML; a raw BPMN XML with `po:` duration/cost attributes can be saved as well. Each project has exactly
one diagram and every save overwrites it (there is no revision history). The API checks the diagram internally
against a set of validation rules (`DV-01` … `DV-17`); the diagram only reports how many errors and warnings it has.
When the diagram has no errors, the API enumerates its **scenarios** (one per combination of choices at
exclusive/inclusive gateways), computes the critical path, total duration and cost of each one, and reports
the **resource limits** over all scenarios. It also converts the diagram into a **dependency matrix** and, with a
MILP solver, finds the **optimal plan** for the lowest total duration or the lowest total cost.

Every project belongs to a **user account**. You register, log in to get a bearer token, and send the token with
every project request; you only see and change your own projects, and project names are unique per user. There are
no roles. The database starts empty: there are no demo accounts or projects.

## Base URLs

From `ProjectOptimizerAPI/Properties/launchSettings.json`:

| Launch profile | Base URL |
|---|---|
| `http` (default) | `http://localhost:5212` |
| `https` | `https://localhost:7236` (and `http://localhost:5212`) |

Swagger UI (Development environment only): **`http://localhost:5212/swagger`**. Both profiles open it
automatically. The OpenAPI document is at `http://localhost:5212/swagger/v1/swagger.json`.

## Contents

| File | What you find there |
|---|---|
| [getting-started.md](getting-started.md) | Start the API, open Swagger, make the first calls |
| [workflows.md](workflows.md) | Step-by-step recipes: sign in, create a project, save a diagram, explore scenarios, … |
| [endpoints/auth.md](endpoints/auth.md) | Register, log in (get the bearer token), read the current user |
| [endpoints/projects.md](endpoints/projects.md) | List, create, read, update and delete projects |
| [endpoints/diagram.md](endpoints/diagram.md) | Read and save the diagram (frontend JSON or BPMN XML), download the `.bpmn` file |
| [endpoints/scenarios.md](endpoints/scenarios.md) | Scenario count, all scenarios, one scenario, resource limits |
| [endpoints/optimization.md](endpoints/optimization.md) | Dependency matrix, optimal plan for time or cost |
| [errors.md](errors.md) | Error envelope, status codes, every error message and how to fix the request |
| [data-reference.md](data-reference.md) | Enums, field formats, the `po:` BPMN extension, validation codes, limits |

## Authentication

1. Register once with `POST /api/auth/register` (display name, e-mail address, password of 15–128 characters).
2. Log in with `POST /api/auth/login`; the answer contains `data.accessToken`, valid for **60 minutes**
   (`data.expiresAt`).
3. Send the token with every other request:

   ```http
   Authorization: Bearer <accessToken>
   ```

Without a valid token (missing, malformed, expired or wrongly signed) every `/api/projects…` endpoint and
`GET /api/auth/me` answer **401** `Authentication is required.` with the header `WWW-Authenticate: Bearer`. A
project of another user answers **404**, exactly like an id that does not exist. There are no refresh tokens: after
60 minutes, log in again. To log out, discard the token. Details in [endpoints/auth.md](endpoints/auth.md).

## Endpoint overview

| Method and path | Purpose |
|---|---|
| `POST /api/auth/register` | Create an account (no token needed) |
| `POST /api/auth/login` | Log in and get the bearer token (no token needed) |
| `GET /api/auth/me` | The user the token belongs to |
| `GET /api/projects` | List your projects, most recently updated first |
| `POST /api/projects` | Create a project you own (with the default diagram) |
| `GET /api/projects/{id}` | Read one project |
| `PUT /api/projects/{id}` | Replace the project settings |
| `DELETE /api/projects/{id}` | Delete a project with its diagram |
| `GET /api/projects/{projectId}/diagram` | The diagram with its XML |
| `PUT /api/projects/{projectId}/diagram/json` | Overwrite the diagram with the frontend JSON export |
| `PUT /api/projects/{projectId}/diagram` | Overwrite the diagram with a BPMN XML |
| `GET /api/projects/{projectId}/diagram/file` | Download the diagram as a `.bpmn` file |
| `GET /api/projects/{projectId}/scenario-count` | Number of scenarios of the diagram |
| `GET /api/projects/{projectId}/scenarios` | All scenarios (at most 1000), each in full |
| `GET /api/projects/{projectId}/scenarios/{index}` | One scenario with activities and critical path |
| `GET /api/projects/{projectId}/resource-limits` | Min/max cost and duration over all scenarios |
| `GET /api/projects/{projectId}/matrix` | Dependency matrix with duration and cost vectors |
| `GET /api/projects/{projectId}/optimization?objective=` | Optimal plan for `Time` or `Cost` |

## The response envelope

Every JSON response, success or error, has the same envelope (`ApiResponse`). Field names are camelCase and enum
values are strings.

Success (`ApiResponse<T>`):

```json
{
  "data": { "orderingVersion": 1, "count": 2 },
  "statusCode": 200,
  "message": "Success",
  "date": "2026-10-11T18:22:06.2599504Z",
  "errors": null
}
```

Error (`ApiResponse`, no `data` field):

```json
{
  "statusCode": 404,
  "message": "Project with id '11111111-1111-1111-1111-111111111111' was not found.",
  "date": "2026-10-10T19:14:51.9284993Z",
  "errors": null
}
```

| Field | Type | Meaning |
|---|---|---|
| `data` | object / array | The payload; only on success responses with a body. |
| `statusCode` | integer | Same as the HTTP status code. |
| `message` | string | `"Success"` on success; the error message otherwise. |
| `date` | date-time (UTC) | When the response was created. |
| `errors` | object or `null` | Only for request validation failures: field name → list of messages. `null` otherwise. |

Exceptions to the envelope:

- `204 No Content` responses (`PUT` and `DELETE`) have no body.
- `GET /api/projects/{projectId}/diagram/file` returns the raw BPMN XML (`application/xml`) as a file download.

## Status codes

| Status | Meaning in this API |
|---|---|
| 200 OK | The read or diagram save succeeded; the payload is in `data`. |
| 201 Created | A project or an account was created; the `Location` header points to it (`/api/auth/me` for an account). |
| 204 No Content | An update or delete succeeded. |
| 400 Bad Request | The request is invalid: field validation (`errors` filled), display name too short after trimming, bad query value, negative scenario index, unreadable BPMN XML or invalid ids/types in the frontend JSON. |
| 401 Unauthorized | No valid bearer token (`Authentication is required.`), or a wrong e-mail address or password at login (`Invalid e-mail or password.`). |
| 404 Not Found | The project or the scenario index (in the route) does not exist; a project of another user counts as not existing. |
| 409 Conflict | Duplicate project name among your projects, e-mail address already registered, or (for scenario, resource-limit, matrix and optimization requests) the diagram has errors or too many scenarios to index; for the scenario list also more than 1000 scenarios; for the optimization also no optimal plan within the solver time limit. |
| 413 Payload Too Large | The diagram save body is larger than 3 MiB. |
| 500 Internal Server Error | Unexpected server failure (`"An unexpected error occurred."`). |

Details for every message are in [errors.md](errors.md).
