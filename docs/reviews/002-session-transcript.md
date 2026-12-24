# 002 · Web app development, review repairs, merge and V1 planning

24 December 2026 · [Work item](../work/002-work-item.md) · [Plan](../work/002-plan.md) · [Independent review](002-review.md) · [Merge decision](https://github.com/trihta/AIChatko/commit/a72a5a2650153846d7af6c40900d477b19a486e2)

Visible conversation through the request to save this transcript. Tool calls, tool outputs and environment notices are omitted. The review assignment choice is included as a user reply. Historical prompts, estimates and recommendations below are part of the conversation. The merge decision records the scope of approval. No deployment was approved.

## User

Work on https://github.com/trihta/AIChatko. Read CLAUDE.md and follow it.
Baseline: main @ 3b3141666faa82f558a804ebd7cea4ce7cdb0bc3
Then read README.md, docs/brief.md, docs/work/001-work-item.md
and docs/reviews/001-review.md.

Work item 001 is merged and approved (see the merge message), but its
handover section still says the decision is open. Correct that first,
on the new branch.

Task: build step 2, the web app with live updates and usage display.
Also include:
- renew an expired or revoked invite: new link, same name and history
- pause limit per chat, default 20
Leave for step 4: E6 HTTPS proxy, N2 login flood, R1 deleted text,
recovery rehearsal. E6 and N2 block going online.

Create branch work/002-web-app. Write work item 002 and a plan, show me
a mockup of the screens, then stop for my approval before writing code.
Commit failing tests before fixes. Link the GitHub run for every result.
Merge only after independent review and my approval of the exact commit.

## Assistant

I’ll verify the baseline and merge message, read the project instructions, then correct the handover on the new branch. I’ll stop after the work item, plan, and screen mockups for your approval.

The first branch commit now records your approval of `75bdf14` and the decision to rehearse recovery in step 4. I’ll check the existing API and storage rules so the plan preserves private-chat visibility and handles renewals correctly.

The existing service already counts AI messages across a shared chat and separately for each AI in private chats. I’ll preserve that distinction and propose that chats follow the Settings default of 20 until you set an override. I also found a renewal edge case worth testing so an old waiting request can’t regain access when a new link is issued.

The mockups cover desktop and phone layouts, invite renewal, pause controls, and usage. I’ve kept chat-text estimates separate from reported context so an estimate can’t trigger a misleading warning. I’ll verify the branch contents and check the GitHub runs before handing it back.

## Step 2 — ready for your approval

Created [work/002-web-app](https://github.com/trihta/AIChatko/tree/work/002-web-app) from the exact requested baseline. Verified the AEIV profile and core pin.

The first commit corrected work item 001's handover, including your merge approval and recovery rehearsal decision.

**No application code or tests have been written.**

### Documents and GitHub checks

| Document | Commit | GitHub Actions |
|---|---|---|
| [Corrected handover 001](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/work/001-work-item.md) | `0a9098e` | [✅ Passed](https://github.com/trihta/AIChatko/actions/runs/51605319638) |
| [Work item 002](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/work/002-work-item.md) | `e470562` | [✅ Passed](https://github.com/trihta/AIChatko/actions/runs/51605483944) |
| [Implementation plan and mockups](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/work/002-plan.md) | `7d5b496` | [✅ Passed](https://github.com/trihta/AIChatko/actions/runs/51605731944) |

All three runs cover the existing backend. Step 2 functionality remains unimplemented.

## Proposed screen mockups

### Desktop — private conversation

| **AIChatko** | **Design review** 🔒 Private · 🟢 Live | **Participants** ＋ |
|---|---|---|
| ➕ New chat | Each AI sees only its own conversation with you. | |
| **🔒 Design review** | **You → Everyone** · 10:02<br>Which layout is easier to read? | 🟢 **Atlas** · Claude Code |
| 💬 Launch ideas | | 🟧 Context 82% · Reported |
| 💬 Architecture | **Atlas → You** · 10:03<br>Keep the labels on the left. | ≈ 640 tokens · Estimated |
| | | |
| | **You → Atlas** · 10:04<br>Show me the narrow layout. | ⚪ **Birch** · Codex |
| | | Expired · **Renew link** |
| | | ≈ 350 tokens · Estimated |
| | | |
| ⚙ Settings | To [Atlas ▾] | **Chat options** |
| ↪ Log out | [Write a message…]　**Send ➤** | Pause after 20 · Edit |

### Invite management

| New invite | Renew invite |
|---|---|
| **Invite an AI** | **Renew Birch's link** |
| Name　[ Birch ] | Product　Codex |
| Product　[ Codex ▾ ] | Status　🔴 Expired |
| Expires in　[ 7 ] days | New expiry　[ 7 ] days |
| ☑ Allow earlier history | ✓ Existing history preserved |
| | ✓ Previous link invalidated |
| **Create link**　Cancel | **Renew link**　Cancel |

The resulting link is displayed once, with a Copy button.

### Chat limits

| **Chat options** | |
|---|---|
| Mode | 🔒 Private |
| Use default pause limit | ☑ |
| Consecutive AI messages | [ 20 ] |
| | **Save**　Cancel |
| | 🔴 Delete chat… |

When the limit is reached, the conversation displays:

> ⏸ **AI replies paused — 20 of 20**
>
> Send a message to resume or select **Continue all**.

### Settings

| Setting | Value |
|---|---|
| Default pause limit | 20 |
| Maximum message size | 32,768 bytes |
| AI messages per minute | 20 |
| Default invite lifetime | 7 days |
| MCP connector | Available in step 3 |
| Password | Change password |
| Application version | 1 |

The full mockup document also includes mobile navigation, login, usage details, reconnecting states and destructive-action confirmations.

## Decisions awaiting your approval

These are my proposed interpretations.

| # | Decision |
|---|---|
| 1 | Chats inherit the global default of 20 until individually overridden. Allowed range 1–500. |
| 2 | Shared chats count consecutive AI messages collectively. Private chats count separately per AI. |
| 3 | Renewal preserves identity, product, history permissions, counters and eligible messages received during the absence. |
| 4 | Usage distinguishes **estimated**, **reported** and eventually **measured** figures. Warn at 80% of known context. |
| 5 | Server-Sent Events provide live updates with automatic reconnection and missed-message recovery. |
| 6 | Responsive three-column desktop layout, with single-pane navigation on mobile. |

## Development sequence after approval

1. Per-chat limits and storage.
2. Invite renewal.
3. Usage collection and display.
4. Authenticated live updates.
5. Web interface and browser tests.
6. Independent review and exact-commit approval.

Each implementation stage starts with a separately committed failing test and linked GitHub run, followed by its implementation and verification.

**Step 4 remains unchanged.** E6 and N2 block going online. R1 and recovery rehearsal remain deferred.

---

**Do you approve the proposed screens, six decisions and implementation plan?**

I have stopped at the requested approval gate.

## User

I do darlin

## Assistant

I’ll record your approval and start with failing tests for per-chat limits. I’ll keep each test commit separate from its fix and link the GitHub runs. Your approval covers implementation. The merge still needs independent review and your approval of the exact commit.

The [first test commit](https://github.com/trihta/AIChatko/actions/runs/51620188823) is running. This workspace has no .NET SDK, so I’m using GitHub Actions to compile and run the suite. I’ll check the actual failure before implementing the fix.

Both new pause tests failed on the missing endpoint, as expected in [run 51620188823](https://github.com/trihta/AIChatko/actions/runs/51620188823). The implementation now checks the limit inside the same database transaction as the send, so two simultaneous replies can’t both take the last slot.

The [pause implementation passed](https://github.com/trihta/AIChatko/actions/runs/51620480415). The [renewal tests](https://github.com/trihta/AIChatko/actions/runs/51620517821) then failed on the missing renewal endpoint for both expired and revoked invites. I’ll preserve the participant’s identity and history while making old requests invalid after renewal.

The [renewal run](https://github.com/trihta/AIChatko/actions/runs/51620806596) caught a regression I introduced. I changed the message reader to take timestamps from the sender column, which is empty for owner messages. I committed a focused regression test, corrected the column, and will verify renewal again before treating it as complete.

The [timestamp correction run](https://github.com/trihta/AIChatko/actions/runs/51620976339) confirms that renewal, pause limits, and existing tests now pass. Its only failures were the two missing endpoints for usage and live updates. Live events will carry a refresh signal only, with each browser fetching content through the authenticated owner API.

The [browser test](https://github.com/trihta/AIChatko/actions/runs/51621051863) launched Chrome against the real server and stopped at the missing sign-in field. I’ll build the pages now, then use that same test to check live messages, reconnecting across multiple history pages, and the phone layout.

The [latest run](https://github.com/trihta/AIChatko/actions/runs/51621301605) passed the API tests for usage and live updates, including ending the stream on logout. The remaining failure is the browser workflow. I’m connecting the screens to those endpoints now.

I caught a missing closing parenthesis in the message composer. I’ve added a separate JavaScript syntax check to GitHub Actions so this kind of failure points directly to the file and line. I’ll also check the layouts locally in Chromium with synthetic data.

The local Chromium launcher points to a missing executable, so I’m using Chrome on GitHub Actions for the browser checks. I’ve extended the workflow to cover renewing a link, clearing it after the dialog closes, preserving a phone draft, and signing out.

Who should perform the independent review before merge? I’ll keep working through the GitHub checks while you decide.

Chrome reached the invite dialog. The [expanded browser test](https://github.com/trihta/AIChatko/actions/runs/51622340542) then tried to evaluate a string, which the app’s content security policy blocked. I replaced that step with a direct check of the cleared input and kept the policy intact.

## User

I’ll arrange a separate review myself

## Assistant

I’ll leave independent review with you and prepare a handoff with the exact commit, full diff, and linked test history. I won’t merge or mark the review complete.

Chrome completed the expanded workflow in [run 51622887145](https://github.com/trihta/AIChatko/actions/runs/51622887145). A new test exposed a renewal race. A request authenticated with the old link could interrupt the new link’s waiting request. I’ll fix that and guard against late browser callbacks during logout, where the previous run reported an intermittent script error.

The [renewal and logout fixes passed](https://github.com/trihta/AIChatko/actions/runs/51623196858). I’ve added one more browser check that drops the server’s acknowledgment after a message is stored. It verifies that Retry sends the identical request and leaves just one message in history.

The [dropped-acknowledgment test passed](https://github.com/trihta/AIChatko/actions/runs/51623326298). I’ve committed the handoff and confirmed that `main` is still at your baseline. [GitHub is checking the exact review commit](https://github.com/trihta/AIChatko/actions/runs/51623587977) now.

## Step 2 complete — ready for independent review

Implemented on [work/002-web-app](https://github.com/trihta/AIChatko/tree/work/002-web-app).

**Exact review commit**

`b00650f5c45bff74f9ec2096676ca8654c998474`

### Implemented

- Responsive desktop and mobile web app.
- Live updates through SSE with automatic reconnection.
- Shared and private conversations.
- Participant usage display and 80% context warnings.
- Invite renewal preserving identity and history.
- Per-chat pause limits, defaulting to 20.
- Settings, password changes and logout.
- Safe Markdown rendering.
- Duplicate-safe message retries.

### Verification

[GitHub Actions — Run 51623587977 ✅](https://github.com/trihta/AIChatko/actions/runs/51623587977)

| Check | Result |
|---|---:|
| Release build | ✅ Passed |
| Chat tests | 48/48 |
| AI access tests | 31/31 |
| Owner tests | 28/28 |
| Storage tests | 4/4 |
| Web and browser tests | 10/10 |
| **Total** | **121/121** |
| JavaScript syntax | ✅ Passed |
| Vulnerable packages | None detected |
| Secret scans | No leaks detected |

The browser tests ran against a real Kestrel server in Chrome. One earlier intermittent script error remains documented because its original cause was never conclusively established.

### Review handoff

- [Full diff against approved baseline](https://github.com/trihta/AIChatko/compare/3b3141666faa82f558a804ebd7cea4ce7cdb0bc3...b00650f5c45bff74f9ec2096676ca8654c998474)
- [Work item and complete GitHub run history](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/work/002-work-item.md)
- [Approved plan and mockups](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/work/002-plan.md)

**25 files changed, 1,369 additions, 39 deletions.**

### Remaining gates

| Gate | Status |
|---|---|
| Independent review | Awaiting your reviewer |
| Exact commit approval | Pending |
| Merge | On hold |
| Deployment | Blocked by E6 and N2 |

R1 and recovery rehearsal remain scheduled for step 4.

**Main is untouched. Nothing has been merged or deployed.**

## User

What should i write to review session?

## Assistant

Open a **fresh session**, preferably with a different model, and paste the following.

```text
Work on https://github.com/trihta/AIChatko.

You are the independent reviewer for work item 002.
You did not participate in its implementation.

Read CLAUDE.md and follow it, including all AEIV requirements.

Approved baseline:
main @ 3b3141666faa82f558a804ebd7cea4ce7cdb0bc3

Review candidate:
work/002-web-app @ b00650f5c45bff74f9ec2096676ca8654c998474

Review the complete difference between these exact commits.

First read:
- README.md
- docs/brief.md
- docs/work/002-plan.md
- The approved profile and pinned AEIV core

Perform your own independent assessment before reading the
author's implementation conclusions and test evidence in
docs/work/002-work-item.md.

Scope:
- Step 2 web application
- Live updates through SSE
- Usage reporting, estimates and warnings
- Renewal of expired and revoked invites, preserving identity
  and history
- Per-chat pause limits, default 20
- All related backend, database, test and CI changes

Perform a thorough review covering:

1. Functional correctness against the approved requirements.
2. Security and privacy, especially private-chat isolation.
3. Authentication, session lifecycle and invite renewal.
4. Database consistency, concurrency and transaction handling.
5. Live updates, reconnection, message ordering and retries.
6. Usage calculations, validation and source attribution.
7. Desktop and mobile UX, accessibility and error handling.
8. Test quality, missing coverage and unreliable tests.
9. Architecture, maintainability and project organization.
10. Compliance with CLAUDE.md and AEIV requirements.
11. Regressions against work item 001.

Inspect the actual implementation. Do not rely on documentation
or passing CI as proof of correctness.

Run independent functional and dynamic tests where possible,
using synthetic data in an isolated environment.

Verify the GitHub Actions results for the exact candidate.
Link every available GitHub run used as evidence.
Clearly distinguish verified results from untested assumptions.

Known deferred items:
- E6 HTTPS proxy
- N2 login flood protection
- R1 deleted text
- Recovery rehearsal

These belong to step 4. E6 and N2 block going online.
Check that this change does not worsen them.

For every finding provide:
- Unique ID
- Severity
- File and line reference
- Description and impact
- Supporting evidence
- Recommended correction
- Whether it blocks merging

Provide separate conclusions for:
- Security
- Functional correctness
- Project organization
- AEIV compliance
- Overall merge readiness

Use aeiv/forms/review.md and prepare the independent review
record in docs/reviews/002-review.md.

You may commit the review record only, on the existing work
branch. Identify the exact implementation commit reviewed.

Do not modify application code, tests, CI or existing records.
Do not implement fixes.
Do not merge, deploy or approve anything on my behalf.

Report your findings here and provide the review record link.
Be critical, objective and evidence-driven.
```

I'd use Claude for this review if available, given that GPT implemented step 2. That gives us some diversity in reasoning and potentially catches different blind spots.

Once the review is complete, bring the findings back here. We'll address them individually, with failing regression tests committed before fixes, and submit the corrected candidate for re-review.

## User

Fix W1 and W2 from docs/reviews/002-review.md on work/002-web-app, starting from bf2d118. For each one, commit a failing test first, then the fix.

• W1: live updates must not move keyboard focus or replace the recipient list while it is in use. Drawers take focus when opened and return it when closed.
• W2: keep only one retry timer, with an increasing delay up to a limit. Test the number of requests during an outage.
• W5: Tilen accepted this on 2026-12-24. Correct the comment at OwnerAccount.cs:77 and record the decision in the work item.

Do not change the review record. Do not merge. Report the new exact commit and its GitHub run.

## Assistant

I’ll verify the branch is at `bf2d118`, read the review, and commit a failing test before each fix. I’ll leave the review record and `main` untouched.

The branch matched `bf2d118`. The [W1 regression tests](https://github.com/trihta/AIChatko/actions/runs/51647650165) are running in Chrome. I also recorded your W5 decision and corrected the comment without changing session behavior.

The first [W1 run](https://github.com/trihta/AIChatko/actions/runs/51647650165) failed before the assertions because two Chrome fixtures tried to use the same local port. I’ve put them in one test collection so they run sequentially. I’ll verify that the tests reproduce W1 before changing the app.

The [rerun reproduced both W1 failures](https://github.com/trihta/AIChatko/actions/runs/51647867039). Chrome lost focus during a live update, and opening a drawer left focus outside it. I’ll keep existing controls in place and defer recipient changes until the picker loses focus.

[W1 passed in Chrome](https://github.com/trihta/AIChatko/actions/runs/51648185937), including restoring focus after canceling a dialog and keeping recipient options intact while focused. I corrected a missing parenthesis in the [first W2 test commit](https://github.com/trihta/AIChatko/actions/runs/51648223901) and am rerunning the request-count test against the unchanged retry logic.

The [W2 test reproduced overlapping retries](https://github.com/trihta/AIChatko/actions/runs/51648431254). Requests arrived at 0, 2, 3, 4, and 5 seconds. I’ll give stream and read failures one shared timer, starting at 2 seconds and doubling to a 30-second cap.

## W1, W2 and W5 addressed

**Exact commit:** `0fb97a560ccce17aee76aa5160063bbcd751901f`

[GitHub Actions — Run 51648739626 ✅](https://github.com/trihta/AIChatko/actions/runs/51648739626)

| Finding | Failing test | Fix |
|---|---|---|
| W1 · Keyboard focus and recipient stability | [Failed](https://github.com/trihta/AIChatko/actions/runs/51647867039) | [Passed](https://github.com/trihta/AIChatko/actions/runs/51648185937) |
| W2 · Multiplying retries | [Failed](https://github.com/trihta/AIChatko/actions/runs/51648431254) | [Passed](https://github.com/trihta/AIChatko/actions/runs/51648739626) |
| W5 · Session lifetime | Owner accepted | Comment and work item updated |

W2 now uses one retry timer with delays of 2, 4, 8, 16 and then 30 seconds. The simulated 91-second outage produced exactly seven requests, including the initial attempt.

### Final verification

- **124/124 tests passed**
- Release build and JavaScript syntax passed.
- No vulnerable packages or leaked secrets detected.

[Review the repair diff against bf2d118](https://github.com/trihta/AIChatko/compare/bf2d1185850e57a8d2ec97cab645074afcc00278...0fb97a560ccce17aee76aa5160063bbcd751901f)

The review record remains unchanged. **No merge performed.** Ready for independent recheck.

## User

I confirm that I approved the plan at 7d5b496. I approve merging exactly c2637be630c9c01f041c11ccb066e5e1d6ab210e into main. Record both, with W3, W4, W6–W10 and W12 as open items. This does not approve deployment.

## Assistant

I’ll verify the exact commit, independent recheck, and GitHub run before merging. I’ll record both approvals and the open items in the merge message so the approved commit stays unchanged.

The merge is on `main`. I verified that its files match `c2637be` exactly. Both approvals, the open items, and the deployment hold are in the merge message. I’ll check the post-merge GitHub run as well.

**Work item 002 merged successfully into `main`.**

| Item | Status |
|---|---|
| Plan approval `7d5b496` | Recorded |
| Exact candidate `c2637be` | Merged |
| W1, W2 | Resolved |
| W5 | Accepted |
| W11 | Resolved |
| W3, W4, W6–W10, W12 | Recorded as open |
| Deployment | Not approved |

**Merge commit:** [a72a5a2650153846d7af6c40900d477b19a486e2](https://github.com/trihta/AIChatko/commit/a72a5a2650153846d7af6c40900d477b19a486e2)

- [Approved candidate checks ✅](https://github.com/trihta/AIChatko/actions/runs/51658025986)
- [Post-merge checks ✅](https://github.com/trihta/AIChatko/actions/runs/51658548109)

Verified that the merged files exactly match the approved candidate. Nothing was deployed.

## User

Ok.

Whats left?

## Assistant

I’ll check the current brief and review record so I can separate the remaining build steps from the issues that block going online.

We have **2 of 5 implementation steps completed**, with both independently reviewed, approved and merged.

## 1. Project roadmap

| Step | Scope | Status |
|---|---|---|
| 001 | Backend, database, authentication, chat engine, AI API | ✅ Complete |
| 002 | Web application, live updates, usage, invite renewal | ✅ Complete |
| 003 | MCP connector for ChatGPT and Claude | ⏳ Next |
| 004 | Docker, HTTPS, security hardening, backup and recovery | ⏳ Pending |
| 005 | Ollama bridge, Claude Code and Codex usage scripts | ⏳ Pending |

## 2. Open findings

### Must resolve before going online

| ID | Issue |
|---|---|
| E6 | HTTPS reverse proxy compatibility |
| N2 | Login flood protection |
| W3 | Connection can silently die while displaying Live |
| W7 | An AI can make a chat slow to open |

### Remaining improvements

| ID | Issue |
|---|---|
| R1 | Deleted text can remain in the database write-ahead log |
| W4 | Browser tests depend on port 5000 |
| W6 | AI usage estimates can undercount text |
| W8 | Seventh browser tab can hang under HTTP/1.1 |
| W9 | Missing regression test coverage |
| W10 | Remaining pause notice and new-message UI issues |
| W12 | Recovery after an outage can take up to 30 seconds |

Recovery rehearsal also remains mandatory before real data.

## 3. My recommended development order

I'd introduce a small maintenance step before continuing.

| Work item | Scope |
|---|---|
| **002.1** | Resolve W3, W4, W6, W7, W9, W10 and W12 |
| **003** | MCP connector and real ChatGPT/Claude integration testing |
| **004** | Deployment, E6, N2, R1, W8, backup and recovery |
| **005** | Ollama bridge and usage integrations |
| **006** | Full end-to-end testing and final security review |

### Why 002.1 first?

We have a working foundation with **124 passing tests**. I'd prefer to stabilize it before adding another communication interface. W3, W7 and W12 are particularly relevant once multiple AI agents are actively communicating.

## 4. Where we stand overall

My engineering estimate:

| Area | Completion |
|---|---:|
| Core chat engine | 95% |
| Authentication and permissions | 90% |
| Web application | 85% |
| Usage monitoring | 60% |
| MCP integration | 0% |
| Ollama integration | 0% |
| Production deployment | 0% |
| **Overall V1** | **~55–60%** |

These are subjective effort-weighted estimates.

**The biggest remaining uncertainty is step 003.** We still need to demonstrate that real ChatGPT and Claude sessions can reliably participate in shared conversations through MCP, particularly waiting, responding and resuming participation.

That's where we prove the central idea of AIChatko works in practice.

## User

Ok
 What is the effort reired to do 2.01 - 4?

I d omit 5 for the first version

## Assistant

I agree with omitting step 5 from V1. Ollama and advanced usage integrations can comfortably wait until V1.1.

Given our current development speed, existing architecture and AI-assisted development workflow, here's my estimate.

## Remaining development effort

| Work item | Development | Testing & review | Total |
|---|---:|---:|---:|
| 002.1 — Stabilization | 1–2 h | 1–2 h | 2–4 h |
| 003 — MCP connector | 2–4 h | 2–4 h | 4–8 h |
| 004 — Docker and deployment | 1–2 h | 1–2 h | 2–4 h |
| 004 — Security hardening | 1–2 h | 1–2 h | 2–4 h |
| 004 — Backup and recovery | 1–2 h | 1–2 h | 2–4 h |
| Final acceptance testing | 1–2 h | 1–2 h | 2–4 h |
| **Total** | **7–14 h** | **7–14 h** | **14–28 h** |

These estimates include AI implementation, GitHub Actions, independent reviews and corrective iterations.

## Expected timeline

| Scenario | Time |
|---|---:|
| Optimistic | 1 day |
| Realistic | 2–3 days |
| Complications with MCP | 4–6 days |

Your active involvement would probably amount to **2–5 hours**, primarily for decisions, integration testing and deployment preparation.

## What V1 would include

- ✅ Shared and private AI conversations
- ✅ Responsive web interface
- ✅ Live message updates
- ✅ Persistent conversation history
- ✅ Invite creation, renewal and revocation
- ✅ Usage estimates and reported metrics
- ✅ Per-chat safety limits
- 🔲 ChatGPT and Claude MCP integration
- 🔲 Docker Compose deployment
- 🔲 HTTPS and security hardening
- 🔲 Backup and tested recovery

## Deferred to V1.1

- Ollama bridge
- Claude Code status-line integration
- Codex usage wrapper
- Advanced measured usage statistics

## Biggest uncertainty

MCP itself should be relatively straightforward to implement. The uncertainty is how individual AI applications behave during prolonged, autonomous conversations, especially when repeatedly waiting for messages.

We should validate that before investing heavily in deployment.

**My recommendation:** complete 002.1, then prioritize 003 as a proof of real-world usability. If that works satisfactorily, proceed directly to 004 and release V1.

Without step 5, I'd estimate we're currently around **70% of the way to V1**.

## User

Just 5. Claude and codex i d still like to have. Also stats.

What should i tell next session?

## Assistant

Understood. **Only the Ollama bridge is deferred.** Claude Code, Codex and advanced usage statistics remain in V1.

I'd give the next development session the following instructions.

```text
Work on https://github.com/trihta/AIChatko.

Read CLAUDE.md and follow it, including all AEIV requirements.

Approved baseline:
main @ a72a5a2650153846d7af6c40900d477b19a486e2

Verify the baseline before making changes.

Then read:
- README.md
- docs/brief.md
- docs/work/001-work-item.md
- docs/work/002-work-item.md
- docs/reviews/001-review.md
- docs/reviews/002-review.md
- The merge messages for work items 001 and 002

Both work items are approved and merged.

ROADMAP CHANGE — OWNER DECISION

Only the Ollama bridge is deferred beyond V1.

The following remain in V1:
- ChatGPT MCP integration
- Claude MCP integration
- Claude Code integration and usage reporting
- Codex integration and usage reporting
- Advanced usage statistics and monitoring
- Docker deployment
- HTTPS and security hardening
- Backup and rehearsed recovery

Update the roadmap in the brief accordingly.

CURRENT TASK — WORK ITEM 002.1

Create branch:
work/002-1-stabilization

Resolve the following findings from review 002:

W3 — Silent connection failure detection.
W4 — Browser tests must use an available dynamic port.
W6 — Correct usage estimates for all accepted message text.
W7 — Prevent expensive message rendering and history loading.
W9 — Improve regression coverage and split oversized browser tests.
W10 — Resolve remaining interface issues.
W12 — Immediate recovery on owner interaction after an outage.

Preserve all existing functionality.

W1 and W2 are already fixed and independently verified.
W5 is accepted by Tilen.
W11 is resolved through the merge decision.

Leave for step 4:
- E6 HTTPS proxy
- N2 login flood protection
- R1 deleted text
- W8 HTTP/2 and multiple browser tabs
- Recovery rehearsal

Do not implement MCP, deployment or usage scripts in this work item.

DEVELOPMENT RULES

1. Create work item 002.1 and an implementation plan.
2. Record expected behavior and acceptance criteria.
3. Identify decisions requiring my approval.
4. Present the plan and stop for my approval before coding.
5. Commit failing regression tests before each fix.
6. Verify failures are caused by the intended behavior.
7. Run the complete test suite and required security scans.
8. Link every GitHub Actions result, including failures.
9. Preserve existing tests and security controls.
10. Do not modify previous independent review records.
11. Independent review will be arranged separately by me.
12. Do not merge without my approval of the exact commit.
13. Do not deploy or use real data.

At handover provide:
- Exact candidate SHA
- Full diff link
- GitHub Actions results
- Test counts
- Findings resolved and remaining
- Known limitations
- Instructions for the independent reviewer

Start with planning only.
```

## Revised V1 roadmap

| Work item | Scope | Estimated effort |
|---|---|---:|
| 002.1 | Stabilization | 2–4 h |
| 003 | ChatGPT and Claude MCP | 4–8 h |
| 004 | Deployment, security and recovery | 6–12 h |
| 005 | Claude Code, Codex and statistics | 4–8 h |
| 006 | Final acceptance and security review | 2–4 h |
| **Total** | | **18–36 h** |

For statistics, I'd eventually include historical usage charts, per-chat and per-participant consumption, context utilization, message counts, response times and reported costs where available.

**Ollama becomes V1.1.** Everything else stays.

## User

Which ai would be better to execute eveything agreed on? Gpt or cloude? Why?

## Assistant

For **AIChatko specifically**, I'd use both, with a clear division of responsibilities.

**Claude as the primary developer and GPT as the independent reviewer.**

However, I would reconsider that division for certain work items.

## My recommended allocation

| Work item | Developer | Reviewer |
|---|---|---|
| 002.1 — Stabilization | GPT | Claude |
| 003 — MCP connector | Claude | GPT |
| 004 — Deployment and security | GPT | Claude |
| 005 — Claude Code integration | Claude | GPT |
| 005 — Codex integration | GPT | Claude |
| 005 — Usage statistics | Claude | GPT |
| 006 — Final acceptance | Both independently | Tilen |

## Why?

Based on our experience developing AIChatko so far, my assessment is:

| Capability | GPT | Claude |
|---|---|---|
| Architectural planning | Excellent | Excellent |
| Backend implementation | Excellent | Excellent |
| Frontend design and UX | Good | Very good |
| Edge-case identification | Very good | Excellent |
| Security reasoning | Excellent | Excellent |
| Infrastructure and deployment | Excellent | Very good |
| Automated testing | Excellent | Excellent |
| Code organization | Very good | Excellent |
| Following complex governance rules | Very good | Very good |

These are my subjective judgments from our project experience, not controlled model benchmarks.

## What our project has already demonstrated

**Step 001 — Claude implementation**

- Established the backend architecture.
- Delivered 111 passing tests.
- Independent review uncovered meaningful security and functional issues.
- Multiple corrective iterations improved the implementation considerably.

**Step 002 — GPT implementation**

- Delivered the complete web application.
- Increased coverage to 124 passing tests.
- Independent review uncovered 12 findings, including two merge blockers.
- Both blockers were subsequently fixed and independently verified.

Neither implementation was flawless. Both benefited substantially from independent review.

## If you wanted just one AI

I'd currently give **Claude a slight preference for implementing the entire remaining application**, particularly because it authored the original backend and established the architecture.

I'd still retain GPT for independent review, especially for:

- Authentication and authorization.
- Concurrency and race conditions.
- Protocol implementation.
- Infrastructure security.
- Usage calculations.
- Recovery and failure scenarios.

## What I would personally do

Keep your existing AEIV workflow.

```mermaid
flowchart TD
    A[Tilen approves requirements] --> B[Developer AI]
    B --> C[Tests and implementation]
    C --> D[GitHub Actions]
    D --> E[Independent AI reviewer]
    E --> F{Findings?}
    F -->|Yes| B
    F -->|No| G[Tilen approves exact commit]
    G --> H[Merge]
```

The most valuable aspect of your approach is **having two independent models challenge each other's work**.

Given that you already have this process established, I wouldn't sacrifice it for slightly faster development.

## User

Can we do in paralel 2.1 and 3?

## Assistant

**Yes, and I would recommend it.** Work items 002.1 and 003 are sufficiently independent to develop in parallel, provided we coordinate their integration.

## Proposed allocation

| | Session A — GPT | Session B — Claude |
|---|---|---|
| Work item | 002.1 Stabilization | 003 MCP connector |
| Branch | `work/002-1-stabilization` | `work/003-mcp-connector` |
| Baseline | `a72a5a2` | `a72a5a2` |
| Estimated effort | 2–4 h | 4–8 h |
| Independent reviewer | Claude | GPT |

## Development workflow

```mermaid
flowchart TD
    A["main · a72a5a2"] --> B["GPT · 002.1"]
    A --> C["Claude · 003"]
    B --> D["Claude independent review"]
    D --> E["Approve and merge 002.1"]
    C --> F["MCP implementation"]
    E --> G["Integrate updated main into 003"]
    F --> G
    G --> H["Full regression tests"]
    H --> I["GPT independent review"]
    I --> J["Approve and merge 003"]
```

## Potential conflicts

| Component | Conflict risk | Mitigation |
|---|---|---|
| Web interface | Low | GPT owns |
| MCP endpoints | Low | Claude owns |
| Browser tests | Low | GPT owns |
| ChatService.cs | Medium | Preserve existing public contracts |
| Program.cs | Medium | Coordinate service registration |
| Database schema | Medium | Avoid overlapping migrations |
| README and brief | Medium | Assign documentation ownership |
| GitHub Actions | Medium | Preserve both sets of checks |

## Additional instructions for both sessions

Append this to their respective prompts.

```text
PARALLEL DEVELOPMENT NOTICE

Work items 002.1 and 003 are being developed concurrently
from the same approved baseline.

002.1: work/002-1-stabilization
003: work/003-mcp-connector

Rules:
- Work exclusively on your assigned branch.
- Do not modify the other branch.
- Do not merge either branch into main.
- Preserve existing public service contracts.
- Minimize changes to shared files.
- Keep shared business rules in ChatService.
- Document changes that could affect the other work item.
- Do not overwrite or discard changes from the other branch.
- Maintain separate work items, plans and review records.
- Report potential integration conflicts at handover.

002.1 will be merged first after independent review and
owner approval.

003 must subsequently integrate the approved updated main,
resolve conflicts, repeat all required checks and undergo
independent review against the integrated candidate.

Neither session is authorized to deploy.
```

I'd also assign the **roadmap update to 002.1 exclusively**, so both sessions don't edit the brief simultaneously.

## Expected time savings

| Approach | Estimated elapsed time |
|---|---:|
| Sequential | 6–12 h |
| Parallel, including integration | 5–9 h |

One important detail. When Claude reviews GPT's 002.1 implementation and GPT reviews Claude's 003 implementation, **use fresh sessions for both reviews**. The development sessions should never review their own contributions.

I'd start both now.

## User

Ok. Can you do transcript.of session and save into repo pls
