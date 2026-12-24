# Work item 002.1 · Owner web stabilization

2026-12-24 · [Plan](002-1-plan.md) · [Source findings](../reviews/002-review.md)

| Field | Record |
|---|---|
| Owner, contributors, roles | Tilen decides. Codex plans and, after approval, implements. Tilen arranges an independent reviewer in a fresh session. |
| Authority | Tilen assigned 002.1 under the parallel development notice. Only work/002-1-stabilization. [Session handover](https://github.com/trihta/AIChatko/blob/a3031258a8bdc8e6bc2dcadef7db54fa7475a5ae/docs/reviews/002-session-transcript.md) specifies planning first. |
| Scope | W3, W4, W6, W7, W9, W10, W12 and V1 roadmap alignment. Preserve W1/W2, accepted W5 and resolved W11. |
| Exclusions | No MCP, usage scripts, bridge, real data, deployment, release, merge or changes on other branches. E6, N2, R1, W8 and restore rehearsal stay in 004. |
| Approved snapshot | main a72a5a2650153846d7af6c40900d477b19a486e2. Standard profile blob f7fa7d2385a47b4d92a364425f560e81653394a6. AEIV db082a5fd255153f37afd51a52bc260b6c97577e core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1. Verified both Git blob IDs before editing. |
| Risk | High across the item because owner history and usage process private text and recovery interacts with session expiry. Preserve visibility, authorization, security checks and CI. |
| Deviations | None planned. Synthetic fixtures only. Use GitHub Actions for .NET 10 and scans because the local SDK is absent. |
| Open decisions | Tilen to approve the plan including timeout, history and formatting limits before any tests or implementation. |

## Before implementation

| Case | Condition | Expected result | Dated evidence |
|---|---|---|---|
| Normal | Healthy stream, owner changes chats | Recent messages load in order, drafts and focus survive | 2026-12-24, this commit |
| Boundary | Two missed beats, 32 KB of newlines, or embedded NUL | Show reconnecting, bound rendering and count every visible scalar | 2026-12-24, this commit |
| Invalid | Expired session, stale response, hostile markup | Clear protected UI on 401, ignore stale data, render inert text | 2026-12-24, this commit |

## Candidate and checks

Planning only. No build handed over. Keep version 1 and existing clients and storage compatible. Verify Settings and running version on the candidate. To recover, stop the test app, run the baseline on a separate pre-change synthetic copy including keys and reload tabs. No live data. Recovery rehearsal remains in 004 per merge 3b31416.

| Check | Status | Candidate | Evidence and gaps |
|---|---|---|---|
| Full suite | pending | TBD | Record red and green runs per plan |
| Required scans | pending | TBD | Directory, history and transitive dependencies. No planned exclusions |
| Independent review | pending | TBD | Separate docs/reviews/002-1-review.md reserved for the independent reviewer |

## Decision and handover

001 and 002 reviewed and merged. Outstanding unreviewed main changes at baseline are 0 merges and 0 lines. Standard limits are 10 merges or 1,000 added plus deleted lines, no exclusions. High requires review before main regardless of size. No specialist trigger identified.

2026-12-24 · Planning only. Await owner approval. No implementation, merge or delivery decision. Track runs against exact commits in handover, including failures. 003 must integrate approved main after 002.1 merges and repeat checks and independent review. W3, W7, E6 and N2 remain online blockers.

2026-12-24 · Tilen approved plan 5948309462eb1564c08490de9af6f3cc3d786dda in this session (“Ok. Proceed”). Implementation only. No merge or deployment. Planning checks passed [scope](https://github.com/trihta/AIChatko/actions/runs/51661072656), [brief](https://github.com/trihta/AIChatko/actions/runs/51661135963), [plan](https://github.com/trihta/AIChatko/actions/runs/51661261130).

## Implementation handover · 2026-12-24

Codex authored all 002.1 changes and tests. Tilen approved implementation at 5948309. The plan above records the starting state. This section supersedes the planning status. No self-review is claimed.

### Evidence in commit order

| Commit | Actions | Observation |
|---|---|---|
| 27d7c4a | [failed](https://github.com/trihta/AIChatko/actions/runs/51662141359) | W4 reproduced the bind failure with 5000 occupied. 124 other tests passed. |
| 973cd49 | [passed](https://github.com/trihta/AIChatko/actions/runs/51662370490) | W4 passed with two live servers on different ephemeral ports. 125 tests. |
| a4d349c | [failed](https://github.com/trihta/AIChatko/actions/runs/51662422426) | W9 fixture errors. Direct chat and invite setup skipped HTTP change notifications. |
| 0ba2d87 | [failed](https://github.com/trihta/AIChatko/actions/runs/51662568461) | Regression cases failed as intended for W3, W6, W7, W10 and W12. Both W9 setup failures still present. |
| 2b6f6ec | [failed](https://github.com/trihta/AIChatko/actions/runs/51662722738) | Fixture compilation failed. A parameter named _ received a long instead of InviteService. |
| 84f61c6 | [failed](https://github.com/trihta/AIChatko/actions/runs/51662893582) | Same compilation failure. No runtime evidence for the first W6 counting change. |
| d04606b | [failed](https://github.com/trihta/AIChatko/actions/runs/51662942600) | Compilation repaired. W6 still returned zero. W9 second tab needed an explicit context. Stalled body test failed as expected. |
| 6ff2150 | [failed](https://github.com/trihta/AIChatko/actions/runs/51663090653) | W7 pagination, bounded rendering and 203-message navigation passed. W6 and the remaining browser and stream cases still failed. |
| e838aed | [failed](https://github.com/trihta/AIChatko/actions/runs/51663240070) | W9 passed. The owner read returned zero characters for 4,001 sent. Seven W3, W10 and W12 cases still failed. |
| 2659a27 | [failed](https://github.com/trihta/AIChatko/actions/runs/51663320611) | All but W6 passed, including W1 and W2. |
| 026dac3 | [passed](https://github.com/trihta/AIChatko/actions/runs/51663543668) | W6 explicit UTF-8 round trip passed. 141 tests. |
| 7ba5622 | [passed](https://github.com/trihta/AIChatko/actions/runs/51663617301) | 144 tests passed including NUL replay, idle stream, stale response and capped backoff. |
| 2ed3811 | [failed](https://github.com/trihta/AIChatko/actions/runs/51663698975) | Only the new wrong-password test failed. The browser discarded the valid session view. Second-tab logout passed. |
| 580df61 | [passed](https://github.com/trihta/AIChatko/actions/runs/51663992471) | Restricted session clearing to login_required. Added pending stream and 40 MB estimate cases. |

### Scope and integration

- W3 and W12 share one reconnect schedule. Heartbeats carry no content and trigger no reads. Stalled requests abort after 15 seconds. The owner must explicitly retry uncertain writes. W5 remains accepted. Background timer throttling can delay detection until the page becomes visible.
- W4 and W9 cover fixture isolation and the previously unguarded behavior. A pre-existing close button from the W1 repair already worked. W10 adds outside dismissal, active-only pause notices and manual scroll clearing.
- W6 touches ChatService.cs and Usage.cs. Preserve explicit UTF-8 byte handling on both sides of SQLite TEXT and the existing visibility predicate. There is no migration or change to public service signatures. Already discarded characters cannot be reconstructed. Estimates still scan visible history per participant. The synthetic timing check is a regression bound, not a production capacity estimate.
- W7 adds owner-only history in OwnerEndpoints.cs and a ChatService partial. The after cursor on that new route lets the owner move forward in 50-row pages. Existing forward feed, AI markers and AI authorization remain unchanged. The old 203-simultaneous-article assertion conflicts with the approved 150 limit. The replacement verifies all 203 distinct messages across navigation and checks the cap. No other branch was edited.
- 003 should reconcile README.md and docs/brief.md, preserve the owner-only route and shared message handling, and rerun private history, cursor, idempotency and NUL tests through MCP. No Program.cs, CI, dependency or schema edits. Integrate approved main only after 002.1 merges. Resolve conflicts, repeat all checks and independently review the integrated 003 revision.

### Verification and decision

Implementation 580df61afaf0032c2522a6602dc3a5319e23564d passed the Release build, JS syntax, 148 tests (48 chat, 31 AI access, 28 owner, 4 storage and 37 web, zero skipped), Gitleaks directory and history, and direct and transitive package checks. Chrome verified version 1 in Settings. No image or release. This handover adds only this record to the implementation. Final candidate diff against a72a5a2 totals 875 additions and 77 deletions across 15 files with no exclusions.

Use the exact final commit and Actions link in the external handover to avoid changing that commit. No scan exclusions requested. Local .NET and browser binaries were unavailable. CI used synthetic data. No provider sessions, production deployment, manual mutation campaign or recovery rehearsal. Recovery remains as above.

Outstanding unreviewed main changes at the approved baseline are zero. Count every added and deleted line including records. High requires independent review before main. A fresh non-contributor should read the brief, approved plan and candidate first, replay review 002 cases including W1 and W2, inspect selector safety, user interaction during outages, large history, visibility and send replay. Record separate security, functional, organization and AEIV conclusions in docs/reviews/002-1-review.md with exact SHA and coverage. Tilen must approve the exact merge candidate separately. No merge, release or deployment authorized. E6, N2, R1, W8 and restore rehearsal remain in 004. Keep W3 and W7 as online gates until independent verification.

## Test repairs after review · 2026-12-24

[Review 002.1](../reviews/002-1-review.md) found no blocker at c679aa2. Tilen asked its reviewer, Claude (Opus 5.6), to repair W13 and W14 before the merge. Claude is now a contributor to 002.1 for that commit only. Changed: LiveBrowserTests.cs in 96a4ff6, 43 lines added and 7 deleted. No product code, CI or 003 change. Checks passed, [Run 51680283383](https://github.com/trihta/AIChatko/actions/runs/51680283383).

Pending: recheck of 96a4ff6 by someone other than Claude, then Tilen's approval of the exact final commit. W15, W16 and W17 stay open and do not block. W18 was accepted by Tilen. Integrate 003 only after 002.1 is merged.
