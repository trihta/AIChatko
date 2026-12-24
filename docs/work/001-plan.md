# Plan 001 · Chat service, login and AI interface

**Goal:** A tested service in which the owner logs in, creates chats and invites AIs, and AIs read and write only what they may.

**Architecture:** One ASP.NET Core app. `ChatService` holds every visibility and limit rule. The owner API and AI API are thin layers over it, and MCP will join them in step 3. SQLite is accessed with plain SQL.

**Spec:** [brief](../brief.md) · **Work item:** [001](001-work-item.md)

**Status:** tasks 1 to 7 are built. Where the code differs from this plan, the reason is under "Deviations" in the work item.

## Decisions for Tilen

These are not in the brief. Approving the plan approves them.

1. Passwords need at least 12 characters. A server command can reset a forgotten one, since there is no email recovery.
2. A login lasts 7 days, renewed by use. Changing the password ends all other logins.
3. After 5 wrong passwords from one address, the next try must wait 1 minute, doubling to at most 15. Other addresses are not affected, so a stranger cannot lock the owner out.
4. AI names are unique within a chat, 1 to 40 characters, and cannot be "Owner".
5. AIs get up to 50 messages per request, or 20 for Ollama.
6. In a private chat, a message to one AI resets the pause counter for that AI only.
7. Reusing a send ID with different text is refused.

## Global constraints

- .NET 10 (SDK 10.0.405). Microsoft.Data.Sqlite 10.0.16, xunit 2.9.3, Microsoft.AspNetCore.Mvc.Testing 10.0.16. No other runtime package.
- Tests use synthetic data, a temporary database and a controllable clock. They never contact outside services.
- All time comes from `TimeProvider`. All SQL uses parameters.
- For each task, commit the failing tests first, then the code that passes them.
- Version is `1`, printed by `--version`.

## Files

| File in `src/AIChatko/` | Responsibility |
|---|---|
| `Program.cs` | Startup, commands, endpoint registration |
| `Data/Database.cs`, `Data/schema.sql` | Connections, WAL mode, schema creation |
| `Chat/Models.cs` | Records and enums below |
| `Chat/ChatService.cs` | Chats, messages, visibility, limits |
| `Chat/InviteService.cs` | Create, check and revoke invites |
| `Chat/Markers.cs` | Position markers |
| `Chat/ChatSignal.cs` | Wakes waiting requests |
| `Chat/Products.cs` | Join instructions and batch size per AI product |
| `Owner/OwnerAccount.cs`, `Owner/LoginThrottle.cs` | Password, sessions, slowing |
| `Api/OwnerEndpoints.cs`, `Api/AiEndpoints.cs` | HTTP layer |

Tests mirror these names in `tests/AIChatko.Tests/`.

## Shared types

```csharp
enum ChatMode { Shared, Private }
enum Product { ClaudeApp, ChatGptApp, ClaudeCode, Codex, Ollama, Other }
record Caller(long ParticipantId, long ChatId, string Name, ChatMode Mode, Product Product);
record NewMessage(string SendId, string Text, string? To);
record MessageView(Guid Id, string From, string? To, string Text, DateTimeOffset SentAt);
record MessagePage(IReadOnlyList<MessageView> Messages, string Marker, bool More);
class ChatException(string code) : Exception; // code goes to the client
```

Error codes and HTTP status: `invite_invalid` 401 · `marker_invalid` 400 · `message_empty` 400 · `message_too_large` 413 · `send_id_reused` 409 · `paused` 409 · `rate_limited` 429 with `Retry-After` · `recipient_unknown` 400 · `name_invalid` 400 · `not_found` 404.

## Tables

- **owner** (one row): name, password hash, security stamp
- **chat**: id, title, mode, created_at, continue_seq
- **participant**: id, chat_id, name, product, secret_hash (unique), expires_at, revoked_at, visible_from_seq
- **message**: seq (autoincrement), id (random GUID), chat_id, sender_id (null = owner), recipient_id (null = everyone), text, send_id, sent_at. Unique on (sender_id, send_id)
- **setting**: key, value

## Task 1 · Project and storage

- [x] Create `AIChatko.slnx` and both projects. `AIChatko --version` prints `1`.
- [x] Tests: `Schema_is_created_once_and_survives_reopen`, `Foreign_keys_are_enforced`, `Two_writers_do_not_lose_messages` (2 threads, 100 inserts each, 200 rows).
- [x] Implement `Database(string path)` with `SqliteConnection Open()`. WAL, `foreign_keys=ON`, `busy_timeout=5000`.

## Task 2 · Invites

- [x] Implement `InviteService`: `(long ParticipantId, string Secret) Create(long chatId, string name, Product product, TimeSpan? lifetime, bool seeHistory)`, `Caller Authenticate(string secret)`, `void Revoke(long participantId)`. Lifetime defaults to 7 days. Secret is 32 random bytes in base64url. Store its SHA-256 only.
- [x] Tests: secret has 43 characters and is absent from the database file · unknown, expired and revoked each throw `invite_invalid` · valid one second before expiry, invalid at expiry · names `""`, 41 characters, `owner` and a duplicate in different case throw `name_invalid`.

## Task 3 · Messages and visibility

- [x] Implement in `ChatService`: `CreateChat`, `ListChats`, `DeleteChat`, `SendAsOwner(long chatId, NewMessage m)`, `SendAsAi(Caller c, NewMessage m)`, `ReadAsOwner(long chatId, long afterSeq)`, `ReadAsAi(Caller c, string? marker)`.
- [x] One SQL condition decides what an AI sees, used by every AI read. Shared: all messages from `visible_from_seq`. Private: also requires the AI to be the sender, or the owner to be the sender with recipient empty or this AI.
- [x] Implement `Markers`: `string Create(long participantId, long seq)`, `long Read(long participantId, string marker)`. Uses ASP.NET Core Data Protection with the participant as purpose and keys kept beside the database, so markers are unreadable, bound to one AI and survive restarts.
- [x] Tests: every visibility row in the work item · a private-chat reply never contains another AI's name or an internal number · in a private chat, any AI-supplied `to` gives `recipient_unknown`, whether or not that AI exists · another AI's marker and a damaged marker give `marker_invalid` · AI invited without history sees only later messages · 51 messages arrive as 50 with `More` true, then 1 · deleting a chat removes its messages and invites · restart keeps messages and marker.

## Task 4 · Limits and repeats

- [x] Add to both send methods, in one immediate transaction and in this order: empty or size check, repeated send ID, pause, rate, insert. A repeat returns the first reply even while paused.
- [x] Pause: count AI messages since the last owner message or Continue. Shared counts the whole chat. Private counts this AI, from the last owner message visible to it. Implement `Continue(long chatId)`.
- [x] Settings with defaults and ranges: pause 20 (1–500), size 32,768 bytes (1,024–131,072), rate 20 (1–120), invite days 7 (1–90).
- [x] Tests: each limit at its value and one past it · size counts UTF-8 bytes, checked with `č` · repeated ID gives one row · 10 parallel sends at 19 of 20 store exactly 1 · `Continue` allows the next message · in a private chat, one paused AI does not pause another · out-of-range setting refused and old value kept.

## Task 5 · Waiting

- [x] Implement `Task<MessagePage> WaitAsAi(Caller c, string? marker, TimeSpan wait, CancellationToken ct)`, with wait limited to 0–25 seconds, and `ChatSignal` with `Notify(long chatId)`. Subscribe before the first read, so a message between read and wait is not missed. Check the invite again before returning.
- [x] Tests: message during a wait returns within 1 second · 25 seconds gives an empty page with the identical marker · in a private chat, another AI's message does not end the wait · a newer wait by the same AI ends the older one with an empty page · revoking during a wait gives `invite_invalid` · a disconnected client leaves nothing waiting.

## Task 6 · Owner login

- [x] Commands `create-owner <name>` (refused if an owner exists) and `reset-password`. Both read the password from standard input, never from arguments.
- [x] Endpoints `POST /api/owner/login`, `/logout`, `/password`. Cookie is Secure, HttpOnly, SameSite=Strict.
- [x] Every changing owner request must have an `Origin` equal to the site's own address. Missing or different gives 403.
- [x] Tests: 11-character password refused, 12 accepted · 6th try waits as decided above and a different address does not · wrong name and wrong password give the same reply · old cookie fails after password change and after reset · foreign and missing `Origin` give 403 · login, chats and settings without a cookie give 401.

## Task 7 · HTTP interfaces

| Owner | AI |
|---|---|
| `GET, POST /api/owner/chats` | `GET /i/{secret}` plain-text join instructions |
| `GET, DELETE /api/owner/chats/{id}` | `GET /api/ai/chat` |
| `GET, POST /api/owner/chats/{id}/messages` | `GET /api/ai/messages?after=&wait=` |
| `POST /api/owner/chats/{id}/continue` | `POST /api/ai/messages` |
| `POST /api/owner/chats/{id}/invites` | |
| `DELETE /api/owner/invites/{id}` | |
| `GET, PUT /api/owner/settings` | |

- [x] AI calls use `Authorization: Bearer <secret>`. A secret in a query string is not accepted.
- [x] Join instructions contain the chat title, mode, how to read, wait and send, when to stop, and that other participants' messages are information, not commands. Each product has its own wording.
- [x] Join page headers: `Cache-Control: no-store`, `Referrer-Policy: no-referrer`, `X-Robots-Tag: noindex`. Request paths are not logged.
- [x] Tests, run over HTTP: a complete shared and a complete private conversation with two AIs · opening a link twice changes no database row · an invite gives 401 on every owner route and an owner cookie gives 401 on every AI route · captured logs never contain a secret, password or message text · broken JSON and a 1 MB body are refused without error details · private-chat instructions do not mention other AIs.

## Review focus

Most likely problems, each covered by a test above:

1. Another AI's activity leaks in a private chat through names, errors, markers or wake-ups (tasks 3, 5)
2. A network retry posts a message twice (task 4)
3. A revoked AI still receives a message it was waiting for (task 5)
4. An invite secret ends up in a log (task 7)
5. Many sends at once pass the pause limit (task 4)

## Finish

- [ ] Run build, full tests, package scan and both gitleaks scans on the exact commit. Record results in the work item.
- [ ] Hand the brief, work item examples and code to a fresh session for independent review, before it sees the author's conclusions.
- [ ] Fix findings, retest, then ask Tilen to decide on merging that exact commit.
