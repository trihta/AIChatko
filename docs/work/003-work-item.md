# Work item 003 · MCP connector

| Field | Record |
|---|---|
| Owner, contributors, roles | Tilen owns decisions. Claude (Opus 5.6) authors plan, code and tests. Tilen arranges an independent reviewer who did not contribute |
| Authorized scope | Tilen's 2026-12-24 parallel development notice and assignment of 003 to this session. [Brief](../brief.md) step 3 on `work/003-mcp-connector` only. Plan first, then stop for approval, as in 002 |
| Exclusions | No merge into main, deployment, release, real data or stored-data deletion. No change to `work/002-1-stabilization`, the brief or the roadmap. W3 to W12 belong to 002.1. E6, N2, R1, W8 and recovery rehearsal stay in step 4. Usage scripts and bridge are step 5 |
| Approved snapshot | main @ a72a5a2650153846d7af6c40900d477b19a486e2. Standard profile blob f7fa7d2385a47b4d92a364425f560e81653394a6. AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e. Core blob ccc24ebec609a9785b998becbe76a2ebbcf975f1, matched with `git hash-object` on 2026-12-24 |
| Risk | High. New unauthenticated network entry point that accepts invite secrets, enforces chat permissions and sends chat content to outside AI providers |
| Related changes | 002.1 runs in parallel from the same baseline and merges first. See the [plan](003-plan.md#shared-files) |
| Deviations and reasons | `/mcp` does not check the Origin header, which the MCP specification asks for. Approved by Tilen as plan decision 4 |
| Owner decision | Tilen approved the [plan](003-plan.md) at cd39931 on 2026-12-24, before any test or code. See the log |

## Before implementation

Recorded 2026-12-24, before any test or code.

| Case | Input or condition | Expected result |
|---|---|---|
| Normal | An AI calls `join_chat` with its invite link, or only the secret | Title, mode, own name, rules and how to continue. In a shared chat also the other AIs' names |
| Normal | The AI waits and the owner writes after 5 seconds | `wait_for_messages` returns the message at once, with a marker |
| Normal | The AI sends through MCP | Stored once, visible to the owner and the same AIs as when sent through HTTPS |
| Normal | One AI uses HTTPS and MCP in turn | Same identity, marker, limits and send IDs on both |
| Boundary | Nothing arrives for 25 seconds | Empty result, unchanged marker, not an error |
| Boundary | The same send is repeated, also across MCP and HTTPS | One stored message, same reply |
| Boundary | 20th AI message in a row, then the 21st | 20th accepted, 21st refused as `paused`, counted together with HTTPS |
| Boundary | 50 waiting messages of 32 KB | Several pages below the size budget, `more` true, nothing lost or repeated |
| Boundary | One message larger than the page budget | Returned alone and complete |
| Boundary | A second wait starts for the same AI | The older one ends with `wait_replaced` |
| Boundary | Server stops during a wait | Wait ends with `shutting_down`, no hang |
| Invalid | Missing, unknown, expired or revoked invite, on each tool | The same `invite_invalid` result every time, with no chat details |
| Invalid | Revoked or renewed while waiting | The wait ends as `invite_invalid` |
| Invalid | Private chat: `to` with a real or an invented name | The same refusal for both. Nothing shows that other AIs exist |
| Invalid | Another AI's marker | `marker_invalid`, nothing revealed |
| Invalid | Owner cookie without an invite | Refused. A login gives no access through `/mcp` |
| Invalid | Secret, message text or internal error during a call | None of them appears in logs or in an error result |
| Invalid | Body over the limit, broken JSON, unknown tool or argument type | Refused without a stack trace, server keeps running |

## Candidate and checks

Implementation on work/003-mcp-connector, not yet the merge candidate. That one follows after integrating 002.1. Version 1. No storage change, so existing data and HTTPS clients stay compatible and the previous build can run on the same data.

| Check | Status | Candidate | Evidence, exclusions and gaps |
|---|---|---|---|
| Baseline suite | passed | a72a5a2 | 124 of 124 in the author workspace, SDK 10.0.405, Chrome, 2026-12-24 |
| Full suite | passed | c3f8010 | [Run 51662985239](https://github.com/trihta/AIChatko/actions/runs/51662985239). 159 tests, 35 of them new. Repeat on the integrated candidate |
| Required scans | passed | c3f8010 | Same run: packages and both secret scans, no exclusions. Repeat on the integrated candidate |
| Real AI sessions | pending | | Claude and ChatGPT apps on the public server after step 4. Not possible in 003 |
| Integration of approved main with 002.1 | pending | | Repeat every check on the integrated candidate |
| Independent review | pending | | On the integrated candidate, in docs/reviews/003-review.md |

## Decision and handover

- Outstanding in main: 0 merges and 0 lines unreviewed, per review 002. High risk requires review before main regardless of count.
- No specialist in scope.
- State: implementation in progress. No merge or deployment is authorized.

## Implementation log

2026-12-24 · Tilen answered the plan's questions in the project conversation: "The app will be on publicly reachable server. We will test it through chat. Pro. Plan ok."

- **Plan:** approved with the recommended choices for decisions 3, 4 and 5.
- **Decision 1:** no tunnel. The real test uses the chat apps against the public server. Deployment is step 4 and is not authorized here, and E6 and N2 still have to be closed first. Author's reading, to be corrected by Tilen if wrong: 003 therefore closes with the real-session test open, and step 4 must include it.
- **Decision 2:** ChatGPT Pro. According to OpenAI's help page it can read through a custom connector but not write. The server test must check this. `send_message` stays marked as a write.

### Run history

| Commit | Status | GitHub Actions | Scope or reason |
|---|---|---|---|
| cd39931 | passed | [Run 51661194641](https://github.com/trihta/AIChatko/actions/runs/51661194641) | Work item and plan |
| c0ce853 | failed as intended | [Run 51662196075](https://github.com/trihta/AIChatko/actions/runs/51662196075) | Joining tests, `/mcp` missing |
| 49bd274 | failed as intended | [Run 51662410498](https://github.com/trihta/AIChatko/actions/runs/51662410498) | Joining works. Reading, waiting and page tests fail |
| 7674306 | failed as intended | [Run 51662649366](https://github.com/trihta/AIChatko/actions/runs/51662649366) | Reading works. Sending, broken calls, logs and join text fail |
| a217fd0 | passed | [Run 51662908520](https://github.com/trihta/AIChatko/actions/runs/51662908520) | All tools |
| c3f8010 | passed | [Run 51662985239](https://github.com/trihta/AIChatko/actions/runs/51662985239) | README |

Some tests passed when first run, because existing rules or the library already covered them: unchanged HTTPS page size, protocol versions 2025-06-18, 2025-11-25 and 2026-07-28, and access only through the invite argument.

### Findings during implementation

- The approved page budget counted raw text. JSON escaping can make a text six times larger, so the budget counts the size actually sent. The approved number is unchanged.
- At its most detailed log level the MCP library writes whole calls, including message text. A log filter prevents this, as already done for ASP.NET Core, and a test covers it.
- The author ran the built app on a local port and called all three tools with the official MCP Inspector and synthetic data. The invite secret was not in the log.

## Handover · 2026-12-24

- **002.1 at 2659a27, still in development:** a trial merge had no text conflicts. The combined tree was tested only in a temporary copy, and neither branch was changed. Result in the external handover.
- **Could affect 002.1:** `ChatService.WaitAsAi` has a new overload with a page budget. Existing signatures and HTTPS behavior are unchanged. `Products.JoinInstructions` has new text for the two apps.
- **Next, after 002.1 is merged:** integrate the approved main, change the Settings line "unavailable until step 3", update the README status, repeat all checks, then independent review on that commit.
- **Known limits:** one message made mostly of control characters can exceed Claude's result limit on its own. Claude Code counts tokens, so a full page in a language with many tokens per word may come close to its limit.
- **For step 4:** close E6 and N2 first. The address in invite links and join text follows the request, so it is only right behind the HTTPS proxy once E6 is solved. The proxy must allow 25-second requests and must not log bodies of `/mcp`. Then test the real Claude and ChatGPT apps, including whether ChatGPT Pro can send.
