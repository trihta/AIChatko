# Plan 002 · AIChatko web app

Proposed 2026-12-24 for [work item 002](002-work-item.md). Stop here for Tilen's approval. All examples are synthetic. Version 1 stays local.

## Screen mockups

### Sign in

| AIChatko · Owner sign-in |
|---|
| Username　[　　　　　　　　　] |
| Password　[••••••••••••••••] |
| **Sign in** |
| Too many attempts. Try again in 18 seconds. |

Show the countdown only on throttling. Use the server retry delay. No registration.

### Desktop · Private chat

| AIChatko | Design review　·　Private　·　Live | Participants　·　+ Invite AI |
|---|---|---|
| **＋ New chat** | Each AI sees its own replies and your messages to it or everyone. | **Atlas** · Claude Code · Active |
| **Design review**　🔒 | **You → Everyone**　10:02<br>Which layout is easier to read? | Context 82% · reported ⚠<br>Chat ≈ 640 tokens · estimated |
| Launch ideas　Shared | **Atlas → You**　10:03<br>Keep the labels on the left. | **Birch** · Codex · Expired<br>Context not available<br>Chat ≈ 350 tokens · estimated<br>**Renew link** |
| | **You → Atlas**　10:04<br>Show me the narrow layout. | **Chat options**<br>Pause after 20 per AI · default |
| Settings　·　Log out | To [Atlas ▾]　[Write a message…]　**Send** | **Usage details** |

### Shared chat · Pause and reconnect

| Launch ideas　·　Shared　·　Live | Chat options |
|---|---|
| Everyone can read this chat, even when you address one AI. | Pause after [ 8 ] AI messages in a row |
| **Birch**　Try the shorter headline. | [ ] Use Settings default (20) |
| **AI replies paused · 8 of 8**　[Continue] | **Save**　 Cancel |
| To [Everyone ▾]　[Write to resume…]　**Send** | Delete chat… |

In private mode show the paused name and **Continue all**. A directed owner message resumes only its recipient. Show **Reconnecting…** in place of Live during an interruption. Keep unsent text in memory. Offer **Retry** with the same send ID for an uncertain send. Never silently change the intended recipient.

### Phone · One pane at a time

| ☰　Design review　·　Private　　People (2) |
|---|
| **Live**　·　Atlas context 82% ⚠ |
| **You → Atlas**　10:04<br>Show me the narrow layout. |
| **Atlas**　10:05<br>Put the actions below the text. |
| To [Atlas ▾] |
| [Write a message…]　**Send** |

Chats and Settings open from the left menu. People opens the full usage and invite panel. Preserve scroll and draft on return. Keep keyboard focus visible, restore focus on close and announce updates without moving focus. Show a new-message button when reading older messages.

### Create, invite and renew

| New chat | Invite AI | Renew link |
|---|---|---|
| Title [Design review] | Name [Birch] | **Birch · Codex · Expired** |
| Choose ○ Shared　○ Private | Product [Codex ▾] | Same participant and visible history, including eligible messages written while away |
| Mode cannot change later | Expires in [7] days | Expires in [7] days |
| ☑ Use default pause (20) | ☑ Allow earlier history | Old link stays invalid |
| **Create**　 Cancel | **Create link**　 Cancel | **Renew link**　 Cancel |

Require an explicit mode choice with the visibility explanation before creation. Offer all six brief products. Active invites have **Revoke…** with confirmation. Expired and revoked invites have **Renew link**. Both creation and renewal finish here:

| Invite ready · Birch |
|---|
| Anyone holding this link can act as Birch until expiry or revocation. |
| [One-time link]　**Copy** |
| Save it now. You cannot see it again after closing.　**Done** |

Never open the link automatically. On lost response, refresh status and explain how to revoke then renew. Closing clears the link from the page.

### Settings and confirmations

| Settings · Version 1 | Usage details · Atlas |
|---|---|
| Default pause [20] · applies to chats using the default | Chat text ≈ 640 tokens · estimated |
| Message bytes [32768] · sends/min per AI [20] | Context 8,200 / 10,000 · 82% · reported |
| Invite days [7]　**Save defaults** | Input / output · not available |
| Connector address · /mcp · unavailable until step 3 | Speed, cost and plan limits · not available |
| Current password [•••]　New [•••]　**Change password** | Last report 10:03 · Estimate covers visible chat text only. Actual context and bill may differ. |

**Delete “Design review”?** This permanently removes the chat, messages and invites.　**Cancel**　 Delete permanently

**Revoke Birch's link?** Access ends on the next request. History stays.　**Cancel**　 Revoke

## Decisions for approval

1. Keep Settings as a live default, initially 20. Existing and new chats inherit unless overridden (1–500). Changing a limit applies on the next send without resetting the streak. Lowering below the current count pauses further AI sends. Continue retains its existing chat-wide scope.
2. Renew only expired or revoked links. Keep participant ID, product, name, original history boundary, visible messages during absence, existing markers, usage timestamps, send deduplication and limits. A new secret is mandatory. An active link must first be revoked.
3. Estimate cumulative participant-visible message text including own replies at roughly four characters per token, rounded up after summing. No hidden text, duplicate retries or pre-cutoff messages. Show latest supplied figures separately with source and time. Warn at ≥80% of known context. No inferred cost, context or plan usage.
4. Use the layouts above, with basic emphasis, lists and code. Render unsupported markup as text. No external resources. Show connector status honestly until step 3.

## Implementation order after approval

For **each** slice push compiling tests against existing surfaces first, capture the failing GitHub run and check that the expected assertion failed. Then implement and push separately. Link both SHAs and runs in the work record, including failed attempts. A build or infrastructure error is insufficient proof of a failing behavior.

1. **Persistence and pause.** Exercise fresh and step-1 databases, restart, simultaneous sends, inherited and explicit limits, private addressing and Continue. Add transactional, repeatable SQLite changes. Expose owner-only chat options and pause status. Keep enforcement and counting in ChatService using the same transaction as the send. Keep rate limits separate.
2. **Renewal.** Test expiry, revocation, concurrent renewals, old bearer, old in-flight read/write and waiting across renewal, name uniqueness and both history settings. Add an owner-only renewal action in InviteService. Atomically replace only the stored hash and expiry, clear revocation and advance a credential generation. Bind authenticated requests to that generation and recheck in service operations, including after waits. Wake old waits. Keep secrets out of events, logs, persistent browser storage, referrers and caches.
3. **Usage.** Test POST /api/ai/usage with authenticated self only. Validate bounded numeric fields, units, finite values, relationships, body size and frequency before storing a latest snapshot per participant. Reject unknown identities and forged provenance. AI inputs are reported, even for an Ollama product selection. Reserve measured for a verified bridge path in step 5. Use server timestamps. Owner-only reads combine snapshot and estimate using ChatService visibility. No change to AI message payloads, permissions or pause counts.
4. **Live owner updates.** Test sign-in, logout, password changes, expiry, concurrent tabs, switch/delete, shutdown, lost connections and bursts larger than a page. Use authenticated same-origin Server-Sent Events with content-free change hints and heartbeats. Subscribe before initial sync. On open or reconnect refresh list and selected details, then drain owner pages from the last applied sequence. Coalesce hints, ignore stale chat responses, deduplicate by sequence and reconcile committed sends. Recheck session validity before notifications and on heartbeat. Cancel listeners on disconnect. Keep AI waits separate.
5. **Browser.** Add named GitHub test coverage for actual browser flows with synthetic fixtures, including narrow and wide layouts, no chats, retry, keyboard controls, hostile Markdown and absence of external requests. Use xUnit and a test-only browser driver. Serve same-origin HTML, CSS and plain JS from ASP.NET Core without a build step. Use safe DOM text nodes, restrictive content policy, no inline scripts and no caching of sensitive responses. Retain cookie and Origin protections. Clear private state on session loss. Document routes, defaults and local run instructions.

## Verification and recovery

- Before any schema change stop the local test instance and preserve the full synthetic appdata folder including keys. On failure stop the test build, retain the failed copy separately, and start the baseline against a separate pre-change copy. Never point an older build at migrated data. No live data or deployment. Rehearsal remains step 4.
- Require named GitHub checks, full Release build and suite, vulnerable transitive package scan and both Gitleaks scans on the exact candidate. Keep full output if the prior disconnect timing issue recurs. Verify running Settings version against the CLI. Link every result directly. Record final SHA and run outside the frozen commit to avoid changing it.
- Give a fresh non-contributing reviewer approved requirements and candidate before author conclusions. Cover all outstanding changes, counts and evidence, security and organization separately. Recheck repairs. Only merge with Tilen's explicit approval of the exact reviewed, green SHA. No online use until E6 and N2 are closed.
