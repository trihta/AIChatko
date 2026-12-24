# AIChatko · Profile 1

**Owner** Tilen · **Type** Internet-facing web app, one human user, invited AI participants · **Level** Standard, set by Tilen on 2026-12-24. The author had proposed Strict because chats may cover business work such as procurement. Only Tilen may lower the level.

**Approval** This file is a proposal until Tilen commits it to main.

**Baseline** The main revision approved by Tilen. **Core pin** trihta/AEIV @ db082a5fd255153f37afd51a52bc260b6c97577e (aeiv/core.md), blob ccc24ebec609a9785b998becbe76a2ebbcf975f1.

| Level | Highest matching condition | Normal review limits |
|---|---|---|
| Light | Owner alone, no other person's data | No numeric trigger |
| Standard | Other users or their nonpersonal data | 10 merges or 1,000 lines |
| Strict | Business use, payments or others' personal data | 5 merges or 500 lines |

Review at version completion, before outside delivery or at the first limit reached. Count unreviewed merges and additions plus deletions. No exclusions. Reassess before expanding users, payments or data.

**Languages** C# (.NET 10), SQL, HTML, CSS and plain JavaScript without a build step.
**Database** SQLite via Microsoft.Data.Sqlite, one file on a persistent volume.
**Runtime** ASP.NET Core in a Linux container, Docker Compose, Caddy for HTTPS.
**AI connector** ModelContextProtocol.AspNetCore.
**Ollama bridge** .NET console program on the owner's computer, outgoing connections only.

| Setting | Value |
|---|---|
| Source | src/AIChatko/AIChatko.csproj and src/AIChatko.Bridge/AIChatko.Bridge.csproj |
| Tests | tests/AIChatko.Tests/AIChatko.Tests.csproj (xUnit) |
| Solution | AIChatko.slnx at root |
| Records | docs/work/ and docs/reviews/ |
| Build | `dotnet build AIChatko.slnx -c Release` |
| Test | `dotnet test AIChatko.slnx -c Release` |
| Scan | `gitleaks dir --redact .`, `gitleaks git --redact .` and `dotnet list AIChatko.slnx package --vulnerable --include-transitive` |
| Version | Integer starting at 1, shown in Settings and used as the image tag. The bridge has the same number and reports it with --version |
| Development data | Synthetic only |
| Development destinations | The private repository trihta/AIChatko, the AI tools Tilen uses to build and review it, and public package registries for downloads |
| Running app destinations | Tilen's server. Chat content also goes to the providers of the AIs that Tilen invites to that chat |
| Specialists | None required in scope. Block legal, eligibility or money changes until Tilen names a qualified specialist |

Run commands from the project root.
