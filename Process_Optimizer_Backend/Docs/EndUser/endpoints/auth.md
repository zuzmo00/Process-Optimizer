# Accounts and sign-in

Controller: `AuthController` · route prefix `/api/auth`.

Every project belongs to a user account. To use the API you **register** once, **log in** to get an access token
(a JWT), and send that token in the `Authorization` header of every other request:

```http
Authorization: Bearer <accessToken>
```

The token is valid for **60 minutes** (`expiresAt` in the login response). There are no refresh tokens: when the
token has expired, log in again. There is no logout endpoint either: to log out, the client discards the token.
Password change, account deletion, password reset, account lockout and rate limiting are not available. There are
no demo accounts; the database starts without users.

E-mail addresses are stored trimmed and lower-case, and compared that way: `  Alice@Example.com ` and
`alice@example.com` are the same account, at registration and at login.

**Authorization:** `register` and `login` need no token. `me` requires a valid bearer token.

- [Register](#register)
- [Log in](#log-in)
- [Get the current user](#get-the-current-user)

---

### Register

`POST /api/auth/register`

Creates an account. It does **not** log you in: call [Log in](#log-in) afterwards to get a token.

**Request body** (`RegisterDTO`)

| Field | Type | Required | Rules | Description |
|---|---|---|---|---|
| `displayName` | string | yes | 2–100 characters; at least 2 characters must remain after trimming | Shown to the user. Stored trimmed. |
| `email` | string | yes | a valid e-mail address; at most 254 characters; unique (trimmed, case-insensitive) | Login name. Stored trimmed and lower-case. |
| `password` | string | yes | 15–128 characters | Spaces and any printable character are allowed; there are no composition rules (no "one digit, one capital letter"), following NIST SP 800-63B-4. A passphrase such as `correct horse battery staple` is fine. Only a hash is stored. |

```json
{ "displayName": "Alice Planner", "email": "alice@example.com", "password": "correct horse battery staple" }
```

**Responses**

| Status | When | Body |
|---|---|---|
| 201 Created | registered | `ApiResponse<UserDTO>`, `Location: /api/auth/me` |
| 400 Bad Request | invalid body (missing field, display name not 2–100 characters, invalid or too long e-mail, password not 15–128 characters, malformed JSON) | error envelope with `errors` |
| 400 Bad Request | the display name has fewer than 2 characters after trimming (e.g. `" A "`) | error envelope, `The display name must be 2 to 100 characters long.` (`errors` is `null`) |
| 409 Conflict | an account with this e-mail address already exists | error envelope, `An account with this e-mail address already exists.` |

`UserDTO`

| Field | Type | Description |
|---|---|---|
| `id` | GUID | User id. |
| `displayName` | string | Display name (trimmed). |
| `email` | string | E-mail address (trimmed, lower-case). |
| `createdAt` | date-time (UTC) | Registration time. |

The password is never returned.

```json
{
  "data": {
    "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c",
    "displayName": "Alice Planner",
    "email": "alice@example.com",
    "createdAt": "2026-12-05T21:40:14.403896Z"
  },
  "statusCode": 201,
  "message": "Success",
  "date": "2026-12-05T21:40:14.6879717Z",
  "errors": null
}
```

Validation failure:

```json
{
  "statusCode": 400,
  "message": "One or more validation errors occurred.",
  "date": "2026-12-05T21:40:14.9650171Z",
  "errors": {
    "Email": ["The e-mail address is not valid."],
    "Password": ["The password must be 15 to 128 characters long."]
  }
}
```

**Example**

```bash
curl -X POST http://localhost:5212/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"displayName":"Alice Planner","email":"alice@example.com","password":"correct horse battery staple"}'
```

---

### Log in

`POST /api/auth/login`

Checks the e-mail address and password and issues an access token.

**Request body** (`LoginDTO`)

| Field | Type | Required | Rules | Description |
|---|---|---|---|---|
| `email` | string | yes | a valid e-mail address; at most 254 characters | Compared trimmed and case-insensitively. |
| `password` | string | yes | at most 128 characters | The password given at registration (the 15-character minimum is not checked here). |

```json
{ "email": "alice@example.com", "password": "correct horse battery staple" }
```

**Responses**

| Status | When | Body |
|---|---|---|
| 200 OK | the credentials are valid | `ApiResponse<LoginResultDTO>` |
| 400 Bad Request | invalid body (missing field, invalid e-mail, password longer than 128 characters, malformed JSON) | error envelope with `errors` |
| 401 Unauthorized | no account with this e-mail address, or wrong password | error envelope, `Invalid e-mail or password.` |

The 401 answer is the same for an unknown e-mail address and for a wrong password, so it does not reveal whether
an account exists.

`LoginResultDTO`

| Field | Type | Description |
|---|---|---|
| `accessToken` | string | The JWT to send as `Authorization: Bearer <accessToken>`. Treat it like a password. |
| `tokenType` | string | Always `Bearer`. |
| `expiresAt` | date-time (UTC) | When the token stops working: 60 minutes after the login (the server tolerates up to one minute of clock difference). |
| `user` | `UserDTO` | The logged-in user (see [Register](#register)). |

```json
{
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJhdWQiOiJQcm9qZWN0T3B0aW1pemVyQ2xpZW50cyIs….IdGfELGYHSQcru3b_b-3f3IgKA8m1uLn_hKAHKTFxjE",
    "tokenType": "Bearer",
    "expiresAt": "2026-12-05T22:40:15.5943268Z",
    "user": {
      "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c",
      "displayName": "Alice Planner",
      "email": "alice@example.com",
      "createdAt": "2026-12-05T21:40:14.403896"
    }
  },
  "statusCode": 200,
  "message": "Success",
  "date": "2026-12-05T21:40:15.6186245Z",
  "errors": null
}
```

Notes:

- Store the token only for the session (for example in memory) and send it with every `/api/projects…` request.
- Plan for expiry: when a request answers **401** `Authentication is required.`, log in again and repeat the
  request. Logging in again before `expiresAt` simply gives a new token; the old one keeps working until it
  expires.
- To log out, discard the token. The server keeps no sessions, so a token cannot be revoked before it expires.

**Example**

```bash
curl -X POST http://localhost:5212/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"alice@example.com","password":"correct horse battery staple"}'
```

---

### Get the current user

`GET /api/auth/me`

Returns the user the bearer token belongs to. Use it to check that a stored token still works or to show who is
logged in.

**Headers**

| Name | Required | Description |
|---|---|---|
| `Authorization` | yes | `Bearer <accessToken>` |

**Responses**

| Status | When | Body |
|---|---|---|
| 200 OK | the token is valid | `ApiResponse<UserDTO>` |
| 401 Unauthorized | no token, or the token is malformed, expired or wrongly signed | error envelope, `Authentication is required.`, header `WWW-Authenticate: Bearer` |
| 404 Not Found | the token is valid but its account no longer exists (for example after the database was reset) | error envelope, `User with id '<id>' was not found.` |

```json
{
  "data": {
    "id": "e7139ad9-eb58-4223-bf24-ce496286bc7c",
    "displayName": "Alice Planner",
    "email": "alice@example.com",
    "createdAt": "2026-12-05T21:40:14.403896"
  },
  "statusCode": 200,
  "message": "Success",
  "date": "2026-12-05T21:40:15.8230025Z",
  "errors": null
}
```

**Example**

```bash
curl http://localhost:5212/api/auth/me \
  -H "Authorization: Bearer <accessToken>"
```
