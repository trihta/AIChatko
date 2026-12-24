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
