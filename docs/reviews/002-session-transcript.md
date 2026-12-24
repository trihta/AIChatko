# 002 · Independent review session transcript

24 December 2026 · [Review record](002-review.md)

Visible conversation through the request to save this transcript. Tool calls, their outputs and automatic system messages are omitted. Headings inside messages are shown in bold. No raw session log was available, so the reviewer wrote this file from the conversation itself.

## User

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
- N2 login flood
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

## Assistant

I'll pull the repo at the exact commits, assess the code before reading the author's evidence, then run it in isolation.

## Assistant

My own test server on port 5000 was making the browser test fail, so those fault-detection results are invalid. It also shows the browser test isn't using a free port. I'll stop the server and rerun.

## Assistant

The author's record is consistent with what I've seen so far. Next I'll check directly in the browser the behaviours the tests miss, and find the cause of the port problem.

## Assistant

**`b00650f` is not ready to merge.** Two medium findings block it, W1 and W2. I found no private-chat leak and no way around the login.

[Review record](https://github.com/trihta/AIChatko/blob/work/002-web-app/docs/reviews/002-review.md), committed alone as [`bf2d118`](https://github.com/trihta/AIChatko/commit/bf2d1185850e57a8d2ec97cab645074afcc00278). It has line references, evidence and a correction for every finding.

**Conclusions**

| Area | Result |
|---|---|
| Security | Passed, for local synthetic use only |
| Functional correctness | **Failed** (W1, W2) |
| Project organization | Passed, with open findings |
| AEIV compliance | Passed so far, final gates still open |
| Merge readiness | **Not ready** |

**Findings**

| ID | Severity | Blocks merge | Finding |
|---|---|---|---|
| W1 | Medium | **Yes** | Every AI message takes keyboard focus away, which the approved plan rules out |
| W2 | Medium | **Yes** | Retries multiply while the server is down: from 12 to 82 requests per 10 seconds within 90 seconds, from one tab |
| W3 | Medium | No, fix before online | "Live" stayed on for 45 seconds with the server frozen |
| W4 | Medium | No | The browser test always uses port 5000, so the suite fails while the app runs as README describes |
| W9 | Medium | No | Five deliberate faults passed all 121 tests, including a dead **Continue** button |
| W5 | Low | No, your decision | An unattended open tab can keep the login alive indefinitely |
| W6 | Low | No | An AI can hide text from its usage estimate |
| W7 | Low | No, fix before online | One AI can make a chat take almost 6 seconds to open |
| W8 | Low | No, check in step 4 | A seventh open tab hangs |
| W10 | Low | No | Phone menu has no close button, plus two smaller display faults |
| W11 | Low | No | Small gaps in the work record |

**Checks**

- **Candidate on GitHub:** [run 51623587977](https://github.com/trihta/AIChatko/actions/runs/51623587977) passed, with 121 tests and both scans.
- **My own runs:** the full suite passed five of five with port 5000 free. I also tested the API, Chrome and an upgrade from step 1 data.
- **Review commit:** [run 51636780146](https://github.com/trihta/AIChatko/actions/runs/51636780146) passed.
- **Not tested:** real phones, screen readers, Safari, Firefox, HTTPS, real network loss and rollback.

**Deferred items:** this change doesn't worsen E6 or N2, and both still block going online. R1 looks no worse from the code, but I didn't re-examine leftover text. The recovery rehearsal must now include three new tables.

**Independence:** I wrote none of 002, but Claude wrote work item 001. I read the author's conclusions only after my own code review and most of my tests.

**Next steps**

1. The author fixes W1 and W2 with tests, then the repair is rechecked on the new exact commit.
2. You decide W5: accept it, extend the login only on your own actions, or set a maximum login age.
3. Confirm that you approved the plan at `7d5b496`. I only have the author's record of it.

## User

W5 is ok w1, w2 are to be fixed. Give me link to plan 7d..

## Assistant

[Plan at `7d5b496`](https://github.com/trihta/AIChatko/blob/7d5b4961b67eede49ea6dbf999b2d01118a32dbb/docs/work/002-plan.md). It hasn't changed on the branch since then. If this is the plan you approved, reply "plan confirmed".

**Your decisions**

- **W5:** accepted. An open tab may keep the login alive. The comment in `OwnerAccount.cs` line 77 says the opposite, so the author should correct it.
- **W1 and W2:** to be fixed before merging. I haven't changed any code, because I'm the reviewer and need to stay independent to recheck the repair.

Neither decision is in the repository yet.

**Message for the author (Codex)**

> Fix W1 and W2 from `docs/reviews/002-review.md` on `work/002-web-app`, starting from `bf2d118`. For each one, commit a failing test first, then the fix.
>
> - **W1:** live updates must not move keyboard focus or replace the recipient list while it is in use. Drawers take focus when opened and return it when closed.
> - **W2:** keep only one retry timer, with an increasing delay up to a limit. Test the number of requests during an outage.
> - **W5:** Tilen accepted this on 2026-12-24. Correct the comment at `OwnerAccount.cs:77` and record the decision in the work item.
>
> Do not change the review record. Do not merge. Report the new exact commit and its GitHub run.

I'd also include W4, the fixed test port, since it's probably a small fix and makes the test suite fail whenever the app is running. That's your call.

Once Codex is done, send me the new commit and I'll recheck it and update the review record.

## User

https://github.com/trihta/AIChatko/compare/bf2d1185850e57a8d2ec97cab645074afcc00278...0fb97a560ccce17aee76aa5160063bbcd751901f

## Assistant

I'll recheck the repair at `0fb97a5`: the diff first, then the same tests that failed before.

## Assistant

The design looks sound. One thing I want to test: the recipient list now stays unchanged while it has focus. If the chat switches at that moment, it might show one recipient but send to another, which would matter in a private chat.

## Assistant

The first focus rerun doesn't count: leftover chats meant the messages went to a chat that wasn't open. I'll repeat it on clean data and measure what the new retry delay does to the owner.

## Assistant

**W1 and W2 are fixed, and nothing in my review blocks merging now.** All five conclusions pass for local use with synthetic data. The merge is still your decision.

**Repairs at `0fb97a5`**

| ID | Result | Evidence |
|---|---|---|
| W1 | Fixed | Focus stays in place when an AI writes, and returns after dialogs and drawers |
| W2 | Fixed | 6 chat requests in a 90-second outage, compared with 370 before |
| W5 | Closed | Your decision is recorded and the comment is corrected |

- **Tests before fixes:** the new tests failed for the right reasons before each repair ([W1](https://github.com/trihta/AIChatko/actions/runs/51647867039), [W2](https://github.com/trihta/AIChatko/actions/runs/51648431254)).
- **Repaired commit:** [its GitHub run](https://github.com/trihta/AIChatko/actions/runs/51648739626) passed all 124 tests and the scans. My three full runs passed too.
- **Private messages:** the recipient list now stays unchanged while it is in use. I tested in Chrome whether it could show one recipient and send to another, and it never did.

**Still open, not blocking**

- **W12, new, low:** after an outage, the page can stay blank for up to 30 seconds although the server is back. I measured 23.5 seconds.
- **W4:** four tests now fail if the app is already running on port 5000. This also broke Codex's first repair run.
- **W10:** the phone menu now has a **Close** button. Two small display faults remain.
- **W3, W6, W7, W8, W9:** unchanged. Fix W3 and W7 before going online, along with E6 and N2.

**Your decision**

The [updated review record](https://github.com/trihta/AIChatko/blob/c2637be630c9c01f041c11ccb066e5e1d6ab210e/docs/reviews/002-review.md) is the only change after `0fb97a5`. The commit to approve is `c2637be630c9c01f041c11ccb066e5e1d6ab210e`, and its [GitHub run](https://github.com/trihta/AIChatko/actions/runs/51658025986) passed.

If you agree, you can send Codex this:

> I confirm that I approved the plan at `7d5b496`. I approve merging exactly `c2637be630c9c01f041c11ccb066e5e1d6ab210e` into `main`. Record both, with W3, W4, W6–W10 and W12 as open items. This does not approve deployment.

## User

Ok. Pls do the transcript of this session and save it into repo
