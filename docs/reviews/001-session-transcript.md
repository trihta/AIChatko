# 001 · Chat service review session transcript

24 December 2026 · [Independent findings](001-independent-findings.md)

Visible conversation through the request to save this transcript. Tool calls and their outputs are omitted.

## User

Review branch work/001-chat-service against main. Read docs/brief.md, then
docs/work/001-work-item.md and 001-plan.md, then the code. Do not read
docs/reviews/ until you have your own findings. Look for security problems,
leaks between AIs in private chats, and tests that miss real faults.
Report only: severity, file, evidence and suggested fix. Change nothing.

## Assistant

I’ll locate the branch, read the documents in order, then compare the code and tests against `main`. I’ll keep the review read-only and form my own findings before looking at prior reviews.

## Assistant

| Severity | File | Evidence | Suggested fix |
|---|---|---|---|
| **High** | `Chat/ChatService.cs:14–19, 160–164, 213–217` | An owner message addressed to `"Owner"` is stored with `recipient_id = NULL` and `to_owner = true`. Private visibility treats every owner message with a null recipient as a broadcast. **Every invited AI receives the message.** It also resets everyone's pause counter. | Reject owner-to-owner addressing or explicitly exclude `to_owner` from broadcast visibility and pause-reset queries. Add a two-AI private regression test. |
| **High** | `Api/OwnerEndpoints.cs:26–30`, `Program.cs:45–52`, `OwnerHttpTests.cs:57–69` | Logout deletes the browser cookie without invalidating the server-side credential. A copied cookie remains usable after logout, potentially indefinitely through sliding renewal. The test only checks the original client's cookie jar. | Implement per-session revocation. Test replay of a copied cookie after logout while another independent session remains valid. |
| **High** | `Chat/Models.cs:8`, `Chat/ChatService.cs:63–72, 259–285` | `Caller` is publicly constructible. `RequireActive` checks only participant ID, while visibility trusts the supplied chat ID and mode. An internal caller using a modified `Caller` can read another chat or bypass private visibility. Current HTTP endpoints construct callers correctly, but the service boundary itself is unsafe. | Resolve chat ID, mode and product from the authenticated participant inside the service. Add tests using altered caller records across private chats. |
| **Medium** | `Chat/ChatSignal.cs:21–26`, `Chat/ChatService.cs:241–254`, `WaitingTests.cs:57–68, 137–147` | Every private message wakes every waiter internally. If A's invite expires during a wait, B's otherwise invisible message triggers an immediate `invite_invalid` response for A. Without B's activity, A remains waiting until timeout. This creates an observable private-activity side channel. | Notify only authorized recipients in private chats. Schedule expiry independently of message activity. Test identical expiration timing with and without hidden traffic. |
| **Medium** | `Api/OwnerEndpoints.cs:32–36`, `Owner/OwnerAccount.cs:51–59` | Password verification and replacement are separate operations. Two overlapping changes can verify against the old password before either update completes. The later unconditional update wins, potentially overwriting a password reset. | Perform a conditional update using the verified security stamp. Reject changes when the stamp has changed. Add concurrent password-change and reset tests. |
| **Medium** | `Api/Errors.cs:61`, `Api/OwnerEndpoints.cs:54, 88`, `Program.cs:56–61` | Invite URLs and origin validation derive their authority from the incoming request's scheme and host. No canonical public origin is configured. Behind the planned HTTPS-terminating proxy, an HTTP upstream can generate insecure invite URLs and reject legitimate HTTPS origins. Tests always use `https://localhost`. | Configure a validated HTTPS public origin, restrict accepted hosts and trust forwarded headers only from configured proxies. Test through a simulated HTTPS-terminating proxy. |
| **Medium** | `Chat/ChatService.cs:244–247`, `WaitingTests.cs:83–94` | A superseded wait checks for new messages before checking `Superseded`. When replacement and message delivery overlap, both requests can return the same messages instead of the older one receiving `wait_replaced`. The test waits for replacement to finish before sending. | Make replacement and delivery mutually exclusive. Add a synchronized concurrent replacement-and-delivery test. |
| **Medium** | `Chat/ChatService.cs:264–274`, `WaitingTests.cs:97–105` | Invite validity and message retrieval use the same SQLite read snapshot. Revocation committed after `RequireActive` can remain invisible throughout that read. There is no fresh authorization check before returning the page. The test revokes before inserting the message, missing this ordering. | Revalidate authorization outside the read snapshot before releasing results. Add a deterministic test that revokes between authorization and response completion. |
| **Low** | `AiHttpTests.cs:82–105` | The supposedly read-only invite-link test compares an aggregate over selected participant columns. Changes to messages, settings, chat records, names or secret hashes can pass unnoticed. | Compare complete relevant database state before and after both link openings. |
| **Low** | `WaitingTests.cs:12–26, 159–173` | The missed-notification test relies on 300 timing-dependent iterations and `SpinWait`. The work item explicitly acknowledges that deliberately broken implementations sometimes pass. | Introduce deterministic synchronization between subscription, initial read and waiting. Require the deliberately broken implementation to fail consistently. |

## User

Can you save that to repo?

## Assistant

I’ll check the repository’s review conventions, then commit the findings to `work/001-chat-service` and verify the saved file.

## Assistant

Saved and verified all 10 findings on `work/001-chat-service`.

- [001-independent-findings.md](https://github.com/trihta/AIChatko/blob/work/001-chat-service/docs/reviews/001-independent-findings.md)
- [Commit 0205c34](https://github.com/trihta/AIChatko/commit/0205c34aca3a3ef1dce7e4b4d38e3b563528f55a)

Only the review document was added. Code, tests and `main` remain unchanged.

## User

Can you save transcription of this session into repo pls
