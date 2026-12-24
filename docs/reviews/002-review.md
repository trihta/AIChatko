# Independent review 002

**Reviewed implementation commit** `b00650f5c45bff74f9ec2096676ca8654c998474` on `work/002-web-app`, against `main` @ `3b3141666faa82f558a804ebd7cea4ce7cdb0bc3`. The commit that adds this file changes only this file.

**Current result: see [Recheck](#recheck-commit-0fb97a5) at the end. W1 and W2 are fixed and nothing blocks merging.** The sections before it describe the first pass and stay as written.

**First pass: not ready to merge.** W1 and W2 block. No finding exposes private-chat content or bypasses login. This record does not authorize a merge or delivery.

Profile blob `f7fa7d2385a47b4d92a364425f560e81653394a6` (as recorded in the work item) · core pin `db082a5`, blob `ccc24ebec609a9785b998becbe76a2ebbcf975f1` (matched with `git hash-object`) · level Standard · triggers: High-risk change before main, and a single change over 1,000 lines · prior covered baseline: work item 001, merged as `3b31416`

| Merge or proposed candidate | Work ID | Risk | Added | Deleted | Excluded paths and reason | Coverage status |
|---|---|---|---:|---:|---|---|
| `b00650f`, whole branch, not merged | [002](../work/002-work-item.md) | High | 1,369 | 39 | None | Reviewed, failed. Not cleared |

Outstanding in main: 0 merges and 0 lines, per [review 001](001-review.md). Proposed: 1,408 lines. Version 1 is not delivered to anyone.

## Independence and coverage

- **Contributors:** Codex wrote the plan, code and tests, per the work item. Tilen owns decisions. All commits use one GitHub account, so Git cannot confirm who wrote what.
- **Reviewer:** Claude (Opus 5.6), a new session started by Tilen on 2026-12-24. It wrote no part of 002. Claude did write work item 001, so the reviewer shares a provider with the author of the baseline.
- **Order:** brief, plan, code and tests were read, and most dynamic tests run, before the author's work item. Commit titles were visible from the start. The final browser checks came after reading the work item.
- **Scope:** the complete difference, including the 001 record change, README, CI and tests.
- **Method:** a separate copy of the exact commit, SDK 10.0.405, real Chrome, temporary databases and synthetic data. No fix was made to the project.

| Conclusion | Status | Findings and reproducible evidence | Fix and retest |
|---|---|---|---|
| Security | passed | For local use with synthetic data only. W5, W6, W7 are open and do not block. Not a clearance for going online | Before going online: W3, W5, W7, W8 |
| Functional correctness | failed | W1, W2 | Fix, add tests, recheck |
| Project organization | passed | W4, W9 and W11 are open and do not block | See each finding |
| AEIV compliance | passed | Rules followed so far, with W11. The review, decision and exact-candidate gates remain open | New commit needs its own checks and decision |
| Overall merge readiness | failed | Blocked by W1 and W2 | Recheck of the repair |

## Findings

| ID | Severity | Blocks merge | Finding |
|---|---|---|---|
| W1 | Medium | **Yes** | Every live update takes keyboard focus away |
| W2 | Medium | **Yes** | Retries multiply for as long as the server is unreachable |
| W3 | Medium | No, fix before going online | "Live" stays on when the connection is silently dead |
| W4 | Medium | No | The browser test always uses port 5000 |
| W5 | Low | No, owner decision | An unattended open tab keeps the login alive |
| W6 | Low | No | An AI can hide text from its usage estimate |
| W7 | Low | No, fix before going online | An AI can make a chat slow to open |
| W8 | Low | No, check in step 4 | The seventh tab hangs |
| W9 | Medium | No | Important behaviors can break without a failing test |
| W10 | Low | No | Three smaller interface faults |
| W11 | Low | No | Record gaps |

### W1 · Every live update takes keyboard focus away

- **Where:** `src/AIChatko/wwwroot/chat.js:96` (participants), `:98` (recipients), `:117` (chat list), `:57` (closing a drawer)
- **Impact:** each hint rebuilds the chat list. Each change to a participant, which includes every AI message, rebuilds the cards and the recipient list. Someone using a keyboard or screen reader is sent back to the top of the page whenever an AI writes. Drawers do not move or restore focus either. The approved plan requires visible focus, focus restored on close, and updates "without moving focus".
- **Evidence:** in Chrome, focus on **Revoke…** and on a chat button each moved to `BODY` after one AI message. After a message arrived behind the revoke dialog, canceling it did not return focus to **Revoke…**. The recipient options were replaced by new elements.
- **Correction:** update existing elements by ID, or rebuild only when needed and restore focus. Give drawers focus on opening and return it on closing. Test focus across an AI message.

### W2 · Retries multiply for as long as the server is unreachable

- **Where:** `chat.js:165` and `:173-178`
- **Impact:** every failed refresh starts another 2-second timer, and every event-stream error starts one more chain. Chains never merge. One tab therefore sends more and more requests during an outage, drains a phone, and loads the server as it returns.
- **Evidence:** server stopped with one tab open. Requests to `/api/owner/chats` per 10 seconds: 12, 28, 19, 17, 32, 45, 60, 75, 82. It recovered to **Live** after the restart.
- **Correction:** keep one retry timer, clear it before setting another, and increase the delay up to a limit. Test the number of requests during an outage.

### W3 · "Live" stays on when the connection is silently dead

- **Where:** `src/AIChatko/Api/OwnerEvents.cs:24`, `chat.js:168-179`
- **Impact:** heartbeats are SSE comments, which page code cannot see, and requests have no time limit. After sleep or a dropped mobile connection the owner can trust a stale chat. The plan asks for **Reconnecting…** in place of **Live**.
- **Evidence:** with the server process frozen, the label was still **Live** after 45 seconds, three heartbeat periods. A frozen process stands in for a silently lost network, which was not tested directly.
- **Correction:** send heartbeats as an event, reconnect when two are missed, time out requests, and refresh when the page becomes visible.

### W4 · The browser test always uses port 5000

- **Where:** `tests/AIChatko.Tests/BrowserTests.cs:17-20`
- **Impact:** `UseKestrel(0)` does not give a free port here. README tells people to run the app on port 5000, and the required test suite then fails.
- **Evidence:** four of four full runs failed with "Failed to bind to address http://127.0.0.1:5000" while the app was running. With the port free, five of five passed. A listener on 127.0.0.1:5000 was observed during the test.
- **Correction:** set the address to `http://127.0.0.1:0` explicitly and check that the port is not 5000.

### W5 · An unattended open tab keeps the login alive

- **Where:** `src/AIChatko/Program.cs:48-53`, `chat.js:151`. The comment at `src/AIChatko/Owner/OwnerAccount.cs:77` states the opposite intention
- **Impact:** the stream check itself does not extend a login, but each hint makes the page read chats, and those reads do. While AIs keep writing, or the stream reconnects, an abandoned tab never reaches the 7-day limit.
- **Evidence:** a login set to 2 hours remaining had 168 hours after one `GET /api/owner/chats`, the request the page sends after every hint.
- **Correction:** Tilen decides. Either accept it and correct the comment, or extend the login only on owner actions, or add a fixed maximum age.

### W6 · An AI can hide text from its usage estimate

- **Where:** `src/AIChatko/Chat/Usage.cs:44`
- **Impact:** SQLite `length()` stops at a NUL character, which messages may contain. The owner sees an estimate that is too low. Limits and permissions are not affected.
- **Evidence:** a 4,001-character message starting with NUL was estimated as 1 token. A 12-character message with NUL in the middle was counted as 5.
- **Correction:** refuse NUL in messages, or store the character count when a message is saved. Add a test.

### W7 · An AI can make a chat slow to open

- **Where:** `src/AIChatko/wwwroot/render.js:13-36`, `chat.js:137-149`
- **Impact:** every line becomes at least one element and the whole history is loaded. Within the default limits one AI can add over a million elements in a minute. The pause limit bounds this until the owner continues.
- **Evidence:** 20 accepted messages of about 32 KB of line breaks created 1,308,080 elements. A fresh page took 5.7 seconds to show them.
- **Correction:** keep plain lines in one text node, cap formatted lines per message, and load older messages on request.

### W8 · The seventh tab hangs

- **Where:** `chat.js:171`
- **Impact:** browsers allow six HTTP/1.1 connections per site and each tab holds one. Further tabs cannot load at all.
- **Evidence:** tabs 1 to 6 worked. Tab 7 did not load.
- **Correction:** note the limit in README. In step 4, confirm that the proxy serves HTTP/2 to browsers.

### W9 · Important behaviors can break without a failing test

- **Where:** `tests/AIChatko.Tests/WebTests.cs`, `BrowserTests.cs`
- **Evidence:** faults were added one at a time in a throwaway copy and the full suite run with port 5000 free. All 121 tests still passed with each of these:

| Fault added | Requirement it breaks |
|---|---|
| Changing the pause limit resets the streak | Approved decision 1 |
| **Continue** does nothing | Pause controls |
| Content policy allows any script and address | Untrusted text protection |
| "reported" removed from the context figure | Every figure shows its source |
| Draft lost when switching chats | Drafts kept in memory |

- Six other faults were caught: session check in the stream, usage hint, estimate visibility, rounding, credential generation and the 80% warning. Removing the wake-up after renewal was not caught, but revoking or expiry already ends old waits, so it is not counted.
- All five behaviors work in the candidate. Confirmed by hand, except that the content policy was confirmed by its response header.
- Confirming a deletion through the page is also untested, as the author states. It worked here in two tabs.
- **Correction:** add these tests, plus those named in W1, W2 and W6. Split the single long browser test, so one early failure does not hide the rest.

### W10 · Three smaller interface faults

- **Phone menu** (`index.html:13-18`, `chat.js:231-236`): the chats drawer has no close button and tapping outside does nothing. With no chats it can be left only by creating one, reloading or a keyboard. Seen at 390 pixels.
- **Pause notice** (`chat.js:85`): it also counts inactive AIs. After revoking the only paused AI, "Atlas paused" stayed.
- **New messages button** (`chat.js:146-147`): it stays after scrolling to the end by hand.

### W11 · Record gaps

- **Where:** `docs/work/002-work-item.md`
- The plan required a separate failing run for each slice before implementing it. Usage and event tests were pushed while renewal was still failing. The log explains this openly, but the Deviations row does not list it.
- A browser script error at `3b0655b` was never explained. The author says so. No page error appeared in this review.
- Plan approval is recorded by the author from a conversation. No independent evidence was available, so Tilen should confirm it with the merge decision.

## Verified without findings

| Area | Result |
|---|---|
| Private chats | An AI saw only its own messages and those meant for it or everyone. Real and invented names gave the same refusal. Another AI's marker was refused. A waiting AI was not disturbed by renewal, hidden messages or usage reports from another AI |
| Renewal | Active link refused. Old secret refused everywhere. Existing tests cover simultaneous renewals, marker, history cutoff and send IDs |
| Owner access | Without login 401, with an AI secret 401, without matching Origin 403 |
| Usage | Out-of-range, incomplete, infinite, duplicate and non-object reports were refused. A number sent as text, `"5"`, is accepted, although README says integers |
| Pause | Lowering the limit kept the streak and paused the next send. Continue worked. `{}` was refused |
| Untrusted text | Script, image and link attempts stayed as text. Nothing ran |
| Logout and deletion | Both reached a second tab |
| Upgrade | Data created by the baseline build opened in the candidate. Login, marker, send ID and default limit were kept |
| Password change | 12 of 12 kept the page and draft |
| Large history | Chat details with 20,000 messages of 4 KB and five AIs took 153 ms |

## Checks on the exact candidate

| Check | Status | Evidence |
|---|---|---|
| Build, 121 tests, JavaScript syntax | passed | [Run 51623587977](https://github.com/trihta/AIChatko/actions/runs/51623587977), [job](https://github.com/trihta/AIChatko/actions/runs/51623587977/job/159565196488): 48, 31, 28, 4 and 10 tests, none skipped |
| Package and secret scans | passed | Same run, [job](https://github.com/trihta/AIChatko/actions/runs/51623587977/job/159565195991): no vulnerable packages, 59 commits scanned, no leaks |
| Full suite repeated by the reviewer | passed | Five of five with port 5000 free. See W4 |
| Test before code | passed, with W11 | Failed runs for [pause](https://github.com/trihta/AIChatko/actions/runs/51620188823), [renewal](https://github.com/trihta/AIChatko/actions/runs/51620517821), [usage and events](https://github.com/trihta/AIChatko/actions/runs/51620976339) and [browser](https://github.com/trihta/AIChatko/actions/runs/51621051863). Results and order were checked. The stated reasons come from the author's log |

`main` is still not protected on GitHub (Q2 in review 001).

## Deferred items

| Item | Effect of this change |
|---|---|
| E6 HTTPS proxy | Not worse. Still blocks going online. W8 adds a point to check |
| N2 login flood | Not worse. Login checks are unchanged, and failed logins send no hints. Still blocks going online |
| R1 deleted text | Not worse by design. The three new tables empty with the chat. Leftover text in the log file was not examined again |
| Recovery rehearsal | Still step 4. Three new tables now belong in it |

## Not tested

Screen readers, real phones, Safari and Firefox, an HTTPS proxy, real network loss, returning to the older version after an upgrade, long-running use, and real AI products.

## Decision and next action

- Repairs cleared for main: none. No outstanding count is reset.
- Open: W1 to W11. Delivery hold stays.
- Next: fix W1 and W2 with tests, run all checks on the new commit, and recheck the repair. Tilen then decides on W5 and on merging the exact commit.
- Review tokens and cost: unknown.

## Recheck, commit 0fb97a5

**Reviewed commit** `0fb97a560ccce17aee76aa5160063bbcd751901f`, 2026-12-24, by the same reviewer. Scope: every change since the first pass, 261 lines added and 53 deleted apart from this record. Conclusions are for the whole branch, 1,755 added and 39 deleted including this record's first version. This record and the project rules were not changed by the repair.

| Conclusion | Status | Reason |
|---|---|---|
| Security | passed | Local use with synthetic data only. Not a clearance for going online |
| Functional correctness | passed | W1 and W2 fixed. W12 is new and does not block |
| Project organization | passed | Repairs recorded, including failed attempts. W4 and W9 stay open |
| AEIV compliance | passed | Failing tests came before both repairs. The owner's merge decision remains |
| Overall merge readiness | passed | No blocking finding. This does not authorize a merge |

| ID | Status | Evidence at 0fb97a5 |
|---|---|---|
| W1 | Fixed | Focus stayed on **Revoke…** and on a chat button after an AI message, and returned to **Revoke…** after canceling the dialog. Recipient options stayed in place. Drawers take focus on opening. The new test covers its return with Escape |
| W2 | Fixed | Same outage with the server stopped: 6 chat requests in 90 seconds, against 370 before. **Live** returned after the restart |
| W5 | Closed | Accepted by Tilen. Comment and work item now match the behavior |
| W4 | Open | Still port 5000. It also broke the author's first repair run. The browser tests now run one after another, but still fail while the app is running. Four tests now depend on this port |
| W10 | Partly fixed | The phone menu has a **Close** button. The pause notice and the new messages button are unchanged |
| W11 | Open | Confirmation of the plan approval |
| W3, W6, W7, W8, W9 | Open | Not part of this repair |

### W12 · After an outage the page can stay blank for up to 30 seconds

- **Severity:** Low. Does not block merging.
- **Where:** `src/AIChatko/wwwroot/chat.js:197-207`
- **Impact:** while a retry is waiting, nothing the owner does triggers an earlier one. Another chat opens empty although the server is back. For the same reason, a second tab clears about 2 seconds after logout instead of at once.
- **Evidence:** after a 34-second outage the server answered again, and the chat chosen then appeared after 23.5 seconds. A second tab cleared 2.4 seconds after logout.
- **Correction:** connect at once when the owner selects a chat, sends a message or returns to the page.

### Recipient safety

The recipient list now stays unchanged while it has focus. This was checked for showing one recipient and sending to another. In 15 of 15 cases where the open chat was deleted elsewhere while the list had focus, the recipient shown and the recipient sent matched. Changing chats and revoking the chosen AI were also correct. An inactive recipient never became "Everyone". Chrome only.

### Checks

| Check | Status | Evidence |
|---|---|---|
| Build, 124 tests, scans | passed | [Run 51648739626](https://github.com/trihta/AIChatko/actions/runs/51648739626) on the exact commit |
| Full suite repeated by the reviewer | passed | Three of three with port 5000 free |
| W1 test failed before the fix | passed | [Run 51647867039](https://github.com/trihta/AIChatko/actions/runs/51647867039), lost focus and drawer focus. The earlier [run 51647650165](https://github.com/trihta/AIChatko/actions/runs/51647650165) failed only because of W4 |
| W2 test failed before the fix | passed | [Run 51648431254](https://github.com/trihta/AIChatko/actions/runs/51648431254), requests at 0, 2, 3, 4 and 5 seconds. The earlier [run 51648223901](https://github.com/trihta/AIChatko/actions/runs/51648223901) did not compile |

### Decision and next action

- Repairs cleared for main: W1 and W2, once Tilen approves the exact commit. The delivery hold stays.
- If only records in `docs/` change after 0fb97a5, no further code review is needed, but the GitHub run of the exact commit must pass.
- Before going online: E6, N2, W3 and W7. Check W8 with the proxy.
- Next: Tilen confirms the plan approval and decides on merging the exact commit.
