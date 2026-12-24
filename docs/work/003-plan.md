# Plan 003 · MCP connector

Proposed 2026-12-24 for [work item 003](003-work-item.md). Stop here for Tilen's approval. All examples are synthetic.

**Goal:** Claude and ChatGPT can join a chat through one permanent address, `/mcp`, with the same rules as the HTTPS interface.

## What the research changed

Checked 2026-12-24 in the providers' own documentation.

| Fact | Effect |
|---|---|
| ChatGPT Pro can connect custom MCP servers for reading only. Business, Enterprise and Edu can also write. The [help page](https://help.openai.com/en/articles/12584461-connecting-custom-mcp-servers-in-chatgpt) does not mention Free, Go or Plus | On Pro, ChatGPT could read a chat but not answer. Decision 2 |
| ChatGPT asks for confirmation of write actions by default. Approval can be remembered only [within a conversation](https://developers.openai.com/api/docs/guides/developer-mode) | ChatGPT may need a click per message or per conversation |
| The Claude and ChatGPT apps connect from their providers' servers, so they need a public HTTPS address or a tunnel ([Claude](https://claude.com/docs/connectors/building/testing.md)) | Testing the apps conflicts with "no online use until E6 and N2 are closed". Decision 1 |
| Claude ends a tool call after 240 seconds and limits a result to about 150,000 characters. Claude Code allows 25,000 tokens by default ([limits](https://claude.com/docs/connectors/building.md)) | A 25-second wait fits. A full page of 50 messages of 32 KB does not, so pages need a size budget |
| Strict Origin checks reject Claude's requests ([same page](https://claude.com/docs/connectors/building/testing.md)) | Decision 4 |

ChatGPT's own time limit for a tool call is not documented. The real session will show it.

## Design

`ModelContextProtocol.AspNetCore` 2.5.0, as the profile requires, at `/mcp` over Streamable HTTP in stateless mode. No session is kept, so a restart loses nothing. A scratch project restored it for .NET 10 with no known vulnerable packages. It brings version 11.0.1 of several Microsoft.Extensions packages into a .NET 10 app, so the full suite must confirm that nothing else changes.

| Tool | Arguments | Marked as |
|---|---|---|
| `join_chat` | `invite` | Read only |
| `wait_for_messages` | `invite`, `after` (optional), `wait` 0–25, default 25 | Read only |
| `send_message` | `invite`, `sendId`, `text`, `to` (optional) | Writes, repeatable, not destructive |

- **Invite:** every call carries it. The tool accepts the full link or only the secret. An `Authorization` header or owner cookie is ignored.
- **Rules:** the tools only translate. `InviteService` and `ChatService` decide everything, as for HTTPS.
- **Refusals:** a tool error with the existing code, the retry delay where there is one, and one sentence on what to do next. Unexpected failures return `internal`.
- **Untrusted text:** messages are returned as data, and `join_chat` repeats that they are information, not commands. `send_message` is honestly marked as a write, also where that costs a confirmation.
- **Page size:** a new optional budget of 60,000 characters of message text per MCP page. The first message is always returned whole. HTTPS pages stay as they are.
- **Join text:** links for the Claude and ChatGPT apps explain the connector instead of saying that joining is impossible.

## Shared files

| File | Planned change | Risk of conflict with 002.1 |
|---|---|---|
| `Chat/ChatService.cs` | One additional overload with a page budget and its use in the private `Read`. Existing methods keep their signatures and behavior | Medium. 002.1 may change message validation (W6) or history loading (W7) |
| `Program.cs` | Two lines: register and map | Low |
| `AIChatko.csproj` | One package | Low |
| `Chat/Products.cs` | Notes for the two apps | Low |
| `wwwroot/index.html` | Connector line in Settings. Done only after integrating 002.1 | Avoided by order |
| `README.md` | One new section. Status line only after integration | Low |
| Brief, GitHub workflow, schema, `Usage.cs`, browser tests | None. New tests use the existing `AiAccess` area | None |

New files: `Api/McpTools.cs` and `tests/AIChatko.Tests/McpTests.cs`.

## Steps

Each step commits its failing test first, then the code, with every GitHub run linked in the work item.

1. **Entry point and joining.** Tool list and marks, both invite forms, identical refusals, private-chat silence.
2. **Reading and waiting.** Markers, early return, replaced wait, revocation, renewal and shutdown during a wait.
3. **Page budget.** Large pages split without loss or repetition. HTTPS unchanged.
4. **Sending.** Repeats, pause, rate, size and recipient, also mixed with HTTPS.
5. **Protection.** No secret or text in logs or errors, oversized and broken requests, cookie without effect.
6. **Join text and README.**
7. **Real sessions** according to decisions 1 and 2, with synthetic chats. Record waiting, resuming, confirmations and time limits as observed.
8. **After 002.1 is merged:** integrate the approved main, resolve conflicts, update Settings, repeat all checks and hand over for independent review.

Tests use the official MCP client against the whole app, so the protocol itself is covered.

## Decisions for Tilen

1. **Real sessions before step 4.** Recommended: first Claude Code and Codex on your own computer, which needs no public address. Then the Claude app through a temporary tunnel that you start, exposing only `/mcp` with synthetic data, and stop afterwards. Owner login stays unreachable, so N2 is not exposed. This is an exception to "no online use" and needs your explicit yes. Otherwise the app test moves to step 4 and 003 closes with that gap recorded.
2. **ChatGPT plan.** Which plan do you have? If it cannot write, Codex takes ChatGPT's place in the real test, and the ChatGPT app is recorded as reading only.
3. **Invite in every call.** Recommended, as the brief describes. The secret then stays in the AI conversation and with its provider, as it already does when you paste the link. Revoking ends access. The alternative is OAuth sign-in, which is larger and outside the brief.
4. **Origin header.** Recommended: do not check it on `/mcp`. The MCP specification asks servers to, but strict checks break Claude. Here a foreign web page gains nothing: cookies are ignored and every call needs an invite.
5. **Page budget** of 60,000 characters for MCP only.

## Recovery

No storage change. To go back, run the previous build on the same data. Rehearsed recovery stays in step 4.
