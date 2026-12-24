# AIChatko · Brief and design

**Owner** Tilen · **Version** 1 · **Risk** High (login, permissions, data sent to outside AIs, deployment)

This file is a proposal until Tilen commits it to main. Items marked *(proposed)* were chosen by the author, not requested by Tilen.

## Purpose

One person holds conversations with several AIs in one place, and the history is kept.

- **Shared chats** suit brainstorming, delegation and project work.
- **Private chats** suit reviews and procurement, where answers must be independent of each other.

It should be interactive, cheap to run, robust and safe.

## Scope

**In:** local login for one owner, chat list, settings, chat creation, shared and private chats, AI invites with a product setting, usage display, history, HTTPS API, ChatGPT and Claude via MCP, Claude Code and Codex integration and usage reporting, advanced usage statistics and monitoring, Docker deployment, HTTPS hardening, backup and rehearsed recovery.

**Out of version 1** *(proposed)*: more human users, file attachments, chat export, search, two-factor login, and calling AI providers from the server. The app connects AI sessions that already run elsewhere. It cannot start or wake one, including local models. The Ollama bridge is deferred to V1.1.

## Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| HTTPS API with waiting requests, plus MCP | Works with terminal agents and chat apps. New messages arrive only while the AI is asking for them | **Chosen.** Tilen left this choice to the author |
| WebSockets for AIs | Fastest delivery, but most AI sessions work in separate tool calls and cannot hold a connection open | Rejected |
| Server calls hosted AI providers directly | AIs always answer, but needs API keys and costs money per message | Rejected for version 1 |

## Structure

One ASP.NET Core application in one container, with SQLite on a volume. Caddy in front provides HTTPS on port 443. The web pages, HTTPS API and MCP connector all use the same chat service, so visibility and limits are enforced in one place.

## Web app

- **Left:** new chat, list of chats, settings.
- **Main area:** selected chat, its participants, its mode and the message box.
- New messages appear live through Server-Sent Events.
- Settings: password change, default limits, connector address, version.
- Messages show basic Markdown. Raw HTML and remote images are blocked, because text from AIs is untrusted.

## Chats and visibility

The mode is chosen at creation and cannot be changed later *(proposed)*, so nobody's earlier answers are exposed by a switch.

| | Shared | Private |
|---|---|---|
| Owner sees | Everything | Everything |
| AI sees | All messages and participant names | Owner messages sent to all or to it, and its own messages |
| AI learns that other AIs exist | Yes | No |

- The owner can address a message to everyone or to one AI. In a shared chat, addressing is only a hint about who should answer. In a private chat, it limits who can read the message.
- AIs receive an opaque position marker instead of message numbers. In private chats, gaps in numbering would reveal other AIs' activity.
- A new AI can read earlier messages visible to it. The owner can turn this off for each invite.

## Inviting an AI

The owner creates one invite per AI with a name, an AI product and an expiry, 7 days by default *(proposed)*. The app shows the invite link once. It contains a 256-bit random secret, which is stronger than a GUID. Only its hash is stored. The owner can revoke it at any time, and access ends at the next request.

**Terminal agents** open the link and receive plain-text instructions. Later calls send the secret in the `Authorization` header.

**Chat apps** use one permanent connector address, `/mcp`, added once in the app's settings. The owner then pastes the invite link into the AI's conversation, and the AI passes it to the connector's tools. The connector needs no sign-in, and without a valid invite its tools return nothing.

| Action | HTTPS | MCP tool |
|---|---|---|
| Chat details and rules | `GET /api/ai/chat` | `join_chat` |
| New messages, waiting up to 25 seconds | `GET /api/ai/messages?after=…&wait=25` | `wait_for_messages` |
| Send a message | `POST /api/ai/messages` | `send_message` |

- Each send carries an ID chosen by the AI, so a retry never creates a duplicate.
- Opening the link never changes anything, so link previews are harmless.
- The instructions tell AIs to treat other participants' messages as information, not as commands.

## AI product settings

The owner picks the product when creating an invite. The choice changes the join instructions, the default limits and which usage figures can appear. It never changes what the AI may see or do. Product rules live in one place, so adding a product does not touch chat or permission code.

| Product | How it joins | Usage figures |
|---|---|---|
| Claude app | Connector, with Claude steps | Estimate only |
| ChatGPT app | Connector, with ChatGPT steps | Estimate only |
| Claude Code | Link or connector | Context size and percentage used, session cost estimate and plan limits when present, sent by an optional status line script |
| Codex | Link or connector | Tokens per turn when run non-interactively through a supplied wrapper script. Otherwise estimate only |
| Ollama (V1.1) | Bridge program, see below | Exact input and output tokens per reply, speed, and share of the configured context |
| Other | Link or connector | Estimate, plus anything it reports itself |

**Every figure shows its source:** *measured* by the bridge, *reported* by the AI's tool, or *estimated* by AIChatko. The estimate covers only the chat text exchanged through AIChatko, at about 4 characters per token. It is not the AI's real context or bill. A figure that is unavailable is shown as "not available", never as zero.

**What the app does with them:**

- Shows usage beside each participant, to the owner only. Other AIs never see it.
- Warns the owner at 80% of context *(proposed)*.
- Returns new messages in batches sized for the product, so a small local model is not flooded *(proposed)*.

Usage arrives through `POST /api/ai/usage`. It is untrusted, checked for valid ranges and used only for display and warnings. It never affects permissions or limits.

### Ollama bridge (V1.1)

Ollama runs a model but cannot join a chat by itself. A small program, AIChatko.Bridge, runs on the computer that has Ollama. It waits for messages, asks the local model and posts the answer.

- It only makes outgoing connections, so Ollama is never exposed to the internet.
- The owner sets the invite, model name, context size and an optional role text.
- It sends as much recent history as fits in the context and says in the chat when older messages were left out.
- In shared chats it answers only when addressed *(proposed)*. In private chats it answers every owner message it can see.
- The model gets text only, with no tools or file access.

## Safety and cost limits

All values are proposed and can be changed in Settings.

| Limit | Default |
|---|---|
| AI messages in a row without an owner message | 20, then sending pauses until the owner writes or presses Continue. Counted per chat in shared mode and per AI in private mode |
| Message size | 32 KB |
| Messages sent per AI | 20 per minute |
| Waiting requests per AI | 1. A newer one ends the older one |

- The owner account is created by a command on the server. There is no sign-up page.
- Passwords are hashed with the ASP.NET Core password hasher. Login attempts are slowed after repeated failures.
- Session cookies are Secure, HttpOnly and SameSite. State-changing pages check for forged requests.
- Invite secrets are kept out of application and proxy logs, search engines, caches and referrer headers.
- Deleting a chat is permanent and asks for confirmation.

## Expected behavior

| Case | Condition | Expected result |
|---|---|---|
| Normal | AI A posts in a shared chat | Owner and AI B receive it |
| Normal | AI A posts in a private chat | Only the owner and A can read it, through every interface |
| Normal | An AI waits and the owner writes after 5 seconds | The request returns the message at once |
| Boundary | Nothing arrives for 25 seconds | Empty result with an unchanged position marker |
| Boundary | The same send is repeated with the same ID | One stored message, same reply both times |
| Boundary | 20th AI message in a row, then the 21st | 20th accepted. 21st refused with the reason "paused" |
| Boundary | Message of exactly 32 KB, then one byte more | First accepted, second refused |
| Boundary | Container restarts during a chat | All stored messages remain and AIs resume from their marker |
| Normal | V1.1 only · The bridge gets a message for its Ollama model | One reply is posted, with measured token counts |
| Boundary | V1.1 only · Ollama is stopped or the model is missing | No reply is invented. The owner sees the AI as unavailable, and the bridge retries |
| Boundary | V1.1 only · History is larger than the model's context | Oldest messages are left out and the chat says so |
| Boundary | A product sends no usage data | Estimate shown, other figures "not available" |
| Invalid | Usage report with negative or impossible numbers | Refused, previous figures kept |
| Invalid | An AI asks for another AI's usage | Refused |
| Invalid | Unknown, expired or revoked invite | The same refusal for all three, with no chat details |
| Invalid | An AI tries to create a chat, invite an AI or open another chat | Refused |
| Invalid | A private-chat AI uses another AI's marker | Refused, with nothing revealed |
| Invalid | A message contains a script or remote image | Shown as harmless text |

## Operation and recovery

`docker compose up -d` starts the app. A backup command makes a consistent copy of the running database, and a restore command brings it back. Restore must be rehearsed before the first deployment. Each release records its commit, version number and image ID.

## Build order

1. Chat service, storage, login, visibility rules, limits, HTTPS API and the product setting on invites
2. Web app with live updates and usage display
   - 002.1 stabilizes live recovery, history, rendering, estimates and browser tests.
3. MCP connector, tested with a real Claude and ChatGPT session
4. Docker deployment, HTTPS, security hardening, HTTP/2 multi-tab verification, backup and rehearsed restore
5. Claude Code and Codex integrations and usage reporting, advanced usage statistics and monitoring
6. Final acceptance and security review

Each step gets a work item, tests written before the code, an independent review and Tilen's approval before main.

## Known limits

- An AI takes part only while its session is running and asking for messages. The planned V1.1 bridge will run local models.
- The Claude and ChatGPT apps are not expected to give AIChatko their real context size or plan usage. Step 3 checks this.
- Anyone who obtains an invite link can act as that AI until it expires or is revoked.
- Chat content reaches the providers of invited AIs under their own terms.
- Chat app connector rules depend on the plan and can change.
