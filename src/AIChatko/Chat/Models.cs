namespace AIChatko.Chat;

public enum ChatMode { Shared, Private }

public enum Product { ClaudeApp, ChatGptApp, ClaudeCode, Codex, Ollama, Other }

/// <summary>An AI whose invite has been checked.</summary>
public record Caller(long ParticipantId, long ChatId, string Name, ChatMode Mode, Product Product, long Generation = 0);

public record NewMessage(string SendId, string Text, string? To);

/// <summary>A message as an AI sees it. It carries no internal number, which would reveal hidden messages.</summary>
public record MessageView(Guid Id, string From, string? To, string Text, DateTimeOffset SentAt);

public record MessagePage(IReadOnlyList<MessageView> Messages, string Marker, bool More);

public record OwnerMessageView(long Seq, Guid Id, string From, string? To, string Text, DateTimeOffset SentAt);

public record OwnerMessagePage(IReadOnlyList<OwnerMessageView> Messages, bool More);

public record ChatSummary(long Id, string Title, ChatMode Mode, DateTimeOffset CreatedAt);

public record ParticipantView(long Id, string Name, Product Product, DateTimeOffset ExpiresAt, bool Active, long Streak, bool Revoked,
    long EstimatedTokens = 0, UsageReport? Usage = null, DateTimeOffset? ReportedAt = null);

public record ChatDetails(ChatSummary Chat, IReadOnlyList<ParticipantView> Participants, int PauseAfter, bool Inherited);

public record Limits(int PauseAfter, int MessageBytes, int SendsPerMinute, int InviteDays);

/// <summary>A refusal. The code is sent to the client; it must never contain chat content.</summary>
public sealed class ChatException(string code, int? retryAfterSeconds = null) : Exception(code)
{
    public string Code { get; } = code;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
