using System.Text.Json;
using System.Text.Json.Serialization;
using AIChatko.Data;
using Microsoft.Data.Sqlite;

namespace AIChatko.Chat;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UsageReport(int? InputTokens, int? OutputTokens, int? ContextUsed, int? ContextSize,
    decimal? TokensPerSecond, decimal? SessionCostUsd, decimal? PlanUsedPercent)
{
    internal void Validate()
    {
        if (this == new UsageReport(null, null, null, null, null, null, null)
            || InputTokens is < 0 or > 1_000_000_000 || OutputTokens is < 0 or > 1_000_000_000
            || ContextSize is < 1 or > 1_000_000_000 || ContextUsed is < 0 || ContextUsed > ContextSize
            || (ContextUsed is null) != (ContextSize is null)
            || TokensPerSecond is < 0 or > 10_000_000 || SessionCostUsd is < 0 or > 1_000_000
            || PlanUsedPercent is < 0 or > 100)
            throw new ChatException("usage_invalid");
    }
}

public sealed partial class ChatService
{
    public void Report(Caller caller, UsageReport report)
    {
        report.Validate();
        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        caller = RequireActive(db, caller).Caller;
        if (db.Exec("""
            INSERT INTO usage_report VALUES($id,$now,$data)
            ON CONFLICT(participant_id) DO UPDATE SET payload=$data, reported_at=$now
            WHERE reported_at <= $now - 1000
            """, ("$id", caller.ParticipantId), ("$now", Now()), ("$data", JsonSerializer.Serialize(report))) == 0)
            throw new ChatException("rate_limited", 1);
        transaction.Commit();
        signal.NotifyOwner();
    }

    private static ParticipantView WithUsage(SqliteConnection db, ParticipantView person, Caller scope)
    {
        // SQLite length(TEXT) stops at NUL. Keep the native path for ordinary text.
        // For embedded zeros each UTF-8 scalar has exactly one non-continuation byte.
        db.CreateFunction<byte[], int>("scalar_count", static bytes =>
        {
            var count = 0;
            foreach (var b in bytes)
                if ((b & 0xC0) != 0x80) count++;
            return count;
        }, isDeterministic: true);
        var characters = db.Scalar($"""
            SELECT sum(CASE WHEN instr(CAST(m.text AS BLOB), x'00') > 0
                THEN scalar_count(CAST(m.text AS BLOB)) ELSE length(m.text) END)
            FROM message m WHERE {VisibleToAi}
            """, Scope(scope));
        var last = db.Query("SELECT reported_at,payload FROM usage_report WHERE participant_id=$id",
            r => new { At = Time(r.GetInt64(0)), Data = JsonSerializer.Deserialize<UsageReport>(r.GetString(1)) },
            ("$id", person.Id)).SingleOrDefault();
        return person with { EstimatedTokens = (characters + 3) / 4, Usage = last?.Data, ReportedAt = last?.At };
    }
}
