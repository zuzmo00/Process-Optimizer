# Errors

## The error envelope

Every error the API produces has the same JSON shape as a success response, without `data`:

```json
{
  "statusCode": 409,
  "message": "A project with this name already exists.",
  "date": "2026-10-10T19:14:51.9780009Z",
  "errors": null
}
```

When the request fails **field validation** (body, query or route values), `message` is
`One or more validation errors occurred.` and `errors` maps each failing field to its messages. Field names are
those of the C# model (`Name`, `Currency`, `Basis`, …); JSON syntax errors use a JSON path (`$`,
`$.timeUnit`).

```json
{
  "statusCode": 400,
  "message": "One or more validation errors occurred.",
  "date": "2026-10-11T18:22:25.2465666Z",
  "errors": {
    "Name": ["The project name is required."],
    "Currency": ["The currency must be a three-letter upper-case ISO 4217 code."]
  }
}
```

Authentication is checked **first**: a request to a protected endpoint without a valid bearer token answers **401**
`Authentication is required.` (with the header `WWW-Authenticate: Bearer`) even when its body or query would also
fail validation.

```json
{
  "statusCode": 401,
  "message": "Authentication is required.",
  "date": "2026-12-05T21:40:15.8700714Z",
  "errors": null
}
```

A URL that matches no route at all (unknown path, or a path value of the wrong type such as an `id` that is not a
GUID) is answered by the framework with `404` and an empty body.

## Status codes

| Status | Typical causes | What to do |
|---|---|---|
| 400 Bad Request | Field validation (`errors` filled); display name too short after trimming; malformed JSON; negative scenario index; diagram XML unreadable; invalid ids or types in the frontend JSON | Fix the request as described by `message` / `errors`. |
| 401 Unauthorized | No, malformed, expired or wrongly signed bearer token; wrong e-mail address or password at login | Log in (again) and send `Authorization: Bearer <accessToken>`; at login, check the credentials. |
| 404 Not Found | Unknown project id, or a project of another user; scenario index in the route ≥ scenario count; account of the token deleted (`GET /api/auth/me`) | Check the ids: list your projects first; use an index below the scenario count. |
| 409 Conflict | Duplicate project name among your projects; e-mail address already registered; scenario, resource-limit, matrix or optimization request on a diagram with errors or with too many scenarios; optimization not solved in time | Choose another name or log in with the existing account; fix the diagram (see the [validation rules](data-reference.md#diagram-validation-codes)); request scenarios one by one. |
| 413 Payload Too Large | Diagram save request body larger than 3 MiB | Reduce the diagram (the XML itself may be at most 2 MB). |
| 500 Internal Server Error | Unexpected failure; message `An unexpected error occurred.` | Retry; report it if it persists. |

## Business-rule and request errors

Every message below is returned verbatim in `message`.

| Status | Message | When it happens | How to fix the request |
|---|---|---|---|
| 401 | `Authentication is required.` | Any `/api/projects…` call or `GET /api/auth/me` without a valid `Authorization: Bearer <accessToken>` header: missing, malformed, expired (after 60 minutes) or wrongly signed token. Checked before everything else. The response also has the header `WWW-Authenticate: Bearer`. | Log in with `POST /api/auth/login` and send the new token. |
| 401 | `Invalid e-mail or password.` | `POST /api/auth/login` with an e-mail address that has no account or with a wrong password; the message is the same in both cases. | Check the e-mail address and password, or register first. |
| 409 | `An account with this e-mail address already exists.` | `POST /api/auth/register` with an e-mail address that is already registered (trimmed, case-insensitive). | Log in with that account, or use another e-mail address. |
| 400 | `The display name must be 2 to 100 characters long.` | `POST /api/auth/register` with a display name that has fewer than 2 characters after trimming (e.g. `" A "`). Returned in `message`, `errors` is `null`. | Send a display name of at least 2 non-space characters. |
| 404 | `User with id '<id>' was not found.` | `GET /api/auth/me` with a valid token whose account no longer exists (e.g. after the database was reset). | Register again and log in. |
| 404 | `Project with id '<id>' was not found.` | Any `/api/projects/{id}…` or `/api/projects/{projectId}/…` call with an id that does not exist (or was deleted) **or belongs to another user**. The answer is identical in both cases, so other users' ids cannot be probed. | Use an id from `GET /api/projects`. |
| 409 | `A project with this name already exists.` | `POST /api/projects` or `PUT /api/projects/{id}` with a name another of **your** projects already has (trimmed, case-insensitive). Other users' project names do not count. | Choose another name. |
| 400 | `The diagram XML must not be larger than 2 MB.` | A diagram save whose XML (sent or generated from the frontend JSON) has more than 2 097 152 UTF-8 bytes. | Simplify the diagram (remove unused diagram-interchange data, documentation, …). |
| 400 | `The diagram is not well-formed XML or contains a DTD.` | The XML cannot be parsed, or it contains a `<!DOCTYPE …>`. | Send well-formed XML without a DTD. |
| 400 | `The diagram root element must be a BPMN 2.0 definitions element.` | The root element is not `definitions` in namespace `http://www.omg.org/spec/BPMN/20100524/MODEL`. | Export the diagram as BPMN 2.0 XML. |
| 400 | `The id '<id>' is not a valid BPMN identifier.` | `PUT …/diagram/json` with a state or branch id that is not an XML NCName (starts with a digit, contains spaces or `:`, …). | Use ids such as `Activity_1`. |
| 400 | `The id '<id>' is used more than once.` | `PUT …/diagram/json` with two states/branches sharing an id. | Make the ids unique. |
| 400 | `The type '<type>' of state '<id>' is not a BPMN element type such as 'bpmn:Task'.` | `PUT …/diagram/json` with a `type` that is not `bpmn:` + a PascalCase name. | Send the bpmn-js element type, e.g. `bpmn:ExclusiveGateway`. |
| 400 | `The state '<id>' has more than one 'nor' (default) branch.` | `PUT …/diagram/json` with two `nor` branches leaving the same state. | Keep one default branch per state. |
| 400 | `The diagram must not contain more than 1000 flow nodes.` | More than 1000 flow nodes (events, tasks, gateways, sub-processes, …) in the processes, also in the XML generated from the frontend JSON. | Split or simplify the process. |
| 409 | `The diagram has errors and cannot be analysed.` | `scenario-count`, `scenarios`, `scenarios/{index}`, `resource-limits`, `matrix` or `optimization` while the diagram's `errorCount` is above 0. | Fix the errors (see the [validation rules](data-reference.md#diagram-validation-codes)) and save the diagram again. |
| 409 | `The diagram has too many scenarios to index.` | `scenario-count`, `scenarios`, `scenarios/{index}` or `optimization` on a diagram with more than 9 007 199 254 740 991 scenarios. | Reduce the number of independent choices; `resource-limits` still works. |
| 409 | `The diagram has more than 1000 scenarios; request them one by one.` | `GET …/scenarios` (the list) on a diagram with more than 1000 scenarios. | Call `GET …/scenario-count`, then `GET …/scenarios/{index}` for each index from 0 to count − 1. |
| 409 | `The optimizer could not find an optimal plan within the time limit.` | `GET …/optimization` when the MILP solver needs more than 10 seconds for a stage. | Simplify the diagram (fewer nested choices); `resource-limits` gives the minimal cost and duration without the solver. |
| 404 | `The scenario does not exist for this diagram.` | `GET …/scenarios/{index}` with `index` ≥ scenario count. | Use an index below `GET …/scenario-count`. |
| 404 | `The project has no diagram.` | Any diagram or scenario call on a project whose diagram row is missing. Should not happen: every project is created with a diagram. | Report it; recreating the project fixes it. |
| 413 | `The request body is too large.` | Diagram save request body over 3 MiB. | Send a smaller diagram. |
| 400 | `The request is malformed.` | The server could not read the request (bad HTTP request). | Check the request framing and headers. |
| 500 | `An unexpected error occurred.` | Unhandled server error. | Retry; report it. |

## Field validation messages

These appear inside `errors` with the message `One or more validation errors occurred.`.

| Field | Message | Endpoint(s) |
|---|---|---|
| `DisplayName` | `The display name is required.` | register (missing or empty) |
| `DisplayName` | `The display name must be 2 to 100 characters long.` | register |
| `Email` | `The e-mail address is required.` | register, login |
| `Email` | `The e-mail address is not valid.` | register, login |
| `Email` | `The e-mail address must be at most 254 characters long.` | register, login |
| `Password` | `The password is required.` | register, login |
| `Password` | `The password must be 15 to 128 characters long.` | register |
| `Password` | `The password must be at most 128 characters long.` | login |
| `Name` | `The project name is required.` | create / update project (missing, empty or blank) |
| `Name` | `The project name must be at most 100 characters long.` | create / update project (after trimming) |
| `Description` | `The description must be at most 1000 characters long.` | create / update project |
| `TimeUnit` | `The time unit is required.` | update project |
| `TimeUnit` | `The time unit must be Minutes, Hours, Days or Weeks.` | create / update project (undefined numeric value) |
| `Currency` | `The currency is required.` | update project |
| `Currency` | `The currency must be a three-letter upper-case ISO 4217 code.` | create / update project |
| `Basis` | `The basis must be Planned or Pessimistic.` | resource limits (undefined numeric value) |
| `BpmnXml` | `The diagram XML is required.` | save diagram (XML) |
| `States[i].Id` / `Branches[i].Id` | `The state id is required.` / `The branch id is required.` (and `… must be at most 255 characters long.`) | save diagram from JSON |
| `States[i].Type` | `The state type is required.` / `The state type must be at most 100 characters long.` | save diagram from JSON |
| `Branches[i].Source` / `Target` | `The branch source is required.` / `The branch target is required.` | save diagram from JSON |
| `States[i].Name`, `Time`, `Price`, `Branches[i].Name`, `Type`, `Condition` | `The … must be at most <n> characters long.` | save diagram from JSON |
| `index` | `The scenario index must be zero or greater.` | `GET …/scenarios/{index}` with a negative index |
| `Objective` | `The objective is required.` | `GET …/optimization` without `objective` |

Messages produced by the framework rather than the API:

| Situation | Example message |
|---|---|
| Enum value in the query string that is not a name of the enum | `The value 'Foo' is not valid for Basis.` / `The value 'Speed' is not valid for Objective.` |
| Body is not valid JSON | key `$`: `'b' is an invalid start of a property name. Expected a '"'. Path: $ \| LineNumber: 0 \| BytePositionInLine: 1.` |
| Enum value in the body that is not a name of the enum (e.g. `"timeUnit": "Years"`) | key `$.timeUnit`: ``The JSON value could not be converted to System.Nullable`1[ProjectOptimizerLib.Enum.ETimeUnit]. Path: $.timeUnit \| …`` |

## Diagram problems are not request errors

Missing end events, cycles, unsupported elements, invalid `po:` values, `time`/`price` texts that cannot be
converted and similar problems **do not** reject a save. They are only counted on the diagram (`errorCount`,
`warningCount`, `isOptimizable`); no endpoint lists them one by one. As long as `errorCount` is above 0, the
scenario, resource-limit, matrix and optimization endpoints answer 409 `The diagram has errors and cannot be analysed.`
The rules behind the counts are listed in [data-reference.md](data-reference.md#diagram-validation-codes).
