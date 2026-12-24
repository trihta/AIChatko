using System.Text;
using AIChatko.Data;
using Microsoft.Data.Sqlite;

namespace AIChatko.Chat;

/// <summary>All rules about who sees what and how much may be sent. Every interface goes through here.</summary>
public sealed partial class ChatService(Database database, Settings settings, Markers markers, ChatSignal signal, TimeProvider clock)
{
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(25);
    private const int OwnerBatch = 200;

    // The one place that decides which messages an AI sees. $me is the AI, $private is 1 in a private chat.
    private const string VisibleToAi = """
        m.chat_id = $chat
        AND m.seq > (SELECT history_after_seq FROM participant WHERE id = $me)
        AND ($private = 0
             OR m.sender_id = $me
             OR (m.sender_id IS NULL AND m.to_owner = 0 AND (m.recipient_id IS NULL OR m.recipient_id = $me)))
        """;

    private const string SelectMessage = """
        SELECT m.seq, m.id, ifnull(s.name, 'Owner'), CASE WHEN m.to_owner THEN 'Owner' ELSE t.name END, m.text, m.sent_at, m.sender_id
        FROM message m
        LEFT JOIN participant s ON s.id = m.sender_id
        LEFT JOIN participant t ON t.id = m.recipient_id
        """;

    private sealed record Row(long Seq, MessageView View, long? SenderId);

    // ---- Chats ----

    public long CreateChat(string title, ChatMode mode, int? pauseAfter = null)
    {
        if (pauseAfter is < 1 or > 500) throw new ChatException("setting_invalid");
        title = title.Trim();
        if (title.Length is 0 or > 100 || Labels.HasLineBreak(title)) throw new ChatException("title_invalid");
        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        db.Exec("INSERT INTO chat(title, mode, created_at) VALUES($title, $mode, $now)",
            ("$title", title), ("$mode", (int)mode), ("$now", Now()));
        var id = db.Scalar("SELECT last_insert_rowid()");
        if (pauseAfter is not null) db.Exec("INSERT INTO chat_pause VALUES($id,$n)", ("$id", id), ("$n", pauseAfter));
        transaction.Commit();
        return id;
    }

    public IReadOnlyList<ChatSummary> ListChats()
    {
        using var db = database.Open();
        return db.Query("SELECT id, title, mode, created_at FROM chat ORDER BY id DESC", ReadChat);
    }

    public ChatDetails GetChat(long chatId)
    {
        using var db = database.Open();
        using var snapshot = db.BeginTransaction(deferred: true);
        var chat = db.Query("SELECT id, title, mode, created_at FROM chat WHERE id = $chat", ReadChat, ("$chat", chatId))
            .SingleOrDefault() ?? throw new ChatException("not_found");
        var now = Now();
        var people = db.Query(
            "SELECT id, name, product, expires_at, revoked_at FROM participant WHERE chat_id = $chat ORDER BY id",
            r => new ParticipantView(r.GetInt64(0), r.GetString(1), (Product)r.GetInt32(2), Time(r.GetInt64(3)),
                r.IsDBNull(4) && r.GetInt64(3) > now, 0, !r.IsDBNull(4)), ("$chat", chatId));
        var (limit, inherited) = Pause(db, chatId);
        return new ChatDetails(chat, people.ConvertAll(person =>
        {
            var scope = new Caller(person.Id, chatId, person.Name, chat.Mode, person.Product);
            return WithUsage(db, person, scope) with { Streak = Streak(db, scope) };
        }), limit, inherited);
    }

    public void SetPause(long chatId, int? amount)
    {
        if (amount is < 1 or > 500) throw new ChatException("setting_invalid");
        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        if (db.Scalar("SELECT count(*) FROM chat WHERE id=$id", ("$id", chatId)) == 0) throw new ChatException("not_found");
        if (amount is null) db.Exec("DELETE FROM chat_pause WHERE chat_id=$id", ("$id", chatId));
        else db.Exec("INSERT INTO chat_pause VALUES($id,$n) ON CONFLICT(chat_id) DO UPDATE SET amount=$n",
            ("$id", chatId), ("$n", amount));
        transaction.Commit();
    }

    private static (int Limit, bool Inherited) Pause(SqliteConnection db, long chatId)
    {
        var amount = db.Scalar("SELECT amount FROM chat_pause WHERE chat_id=$id", ("$id", chatId));
        if (amount > 0) return ((int)amount, false);
        var fallback = db.Scalar("SELECT value FROM setting WHERE key='PauseAfter'");
        return (fallback > 0 ? (int)fallback : Settings.Defaults.PauseAfter, true);
    }

    /// <summary>The names an AI may know: everyone in a shared chat, only itself in a private one.</summary>
    public (string Title, IReadOnlyList<string> OtherAis) DescribeForAi(Caller caller)
    {
        using var db = database.Open();
        caller = RequireActive(db, caller).Caller;
        var title = db.Query("SELECT title FROM chat WHERE id = $chat", r => r.GetString(0), ("$chat", caller.ChatId)).Single();
        if (caller.Mode == ChatMode.Private) return (title, []);
        return (title, db.Query("""
            SELECT name FROM participant
            WHERE chat_id = $chat AND id <> $me AND revoked_at IS NULL AND expires_at > $now ORDER BY id
            """, r => r.GetString(0), ("$chat", caller.ChatId), ("$me", caller.ParticipantId), ("$now", Now())));
    }

    public void DeleteChat(long chatId)
    {
        using var db = database.Open();
        if (db.Exec("DELETE FROM chat WHERE id = $chat", ("$chat", chatId)) == 0) throw new ChatException("not_found");
        signal.Notify(chatId);
        try
        {
            // The write-ahead log still holds the deleted text. If another program is reading the file, do not
            // hold up everyone else: the chat is already deleted, and a later checkpoint clears the log.
            db.Exec("PRAGMA busy_timeout = 250; PRAGMA wal_checkpoint(TRUNCATE)");
        }
        catch (SqliteException)
        {
        }
    }

    /// <summary>Lets paused AIs send again without an owner message.</summary>
    public void Continue(long chatId)
    {
        using var db = database.Open();
        if (db.Exec("""
            UPDATE chat SET continue_seq = (SELECT ifnull(max(seq), 0) FROM message WHERE chat_id = $chat) WHERE id = $chat
            """, ("$chat", chatId)) == 0) throw new ChatException("not_found");
    }

    // ---- Sending ----

    public OwnerMessageView SendAsOwner(long chatId, NewMessage message)
    {
        var limits = settings.Get();
        Validate(message);
        Row row;
        using (var db = database.Open())
        using (var transaction = db.BeginTransaction())
        {
            if (db.Scalar("SELECT count(*) FROM chat WHERE id = $chat", ("$chat", chatId)) == 0) throw new ChatException("not_found");
            var recipient = FindRecipient(db, chatId, message.To);
            if (recipient is { Id: null }) throw new ChatException("recipient_unknown"); // the owner cannot write to the owner
            if (Repeat(db, chatId, null, message, recipient) is { } first) return ForOwner(first);
            RequireSize(message, limits);
            if (recipient is { Active: false }) throw new ChatException("recipient_unknown");
            row = Insert(db, chatId, null, message, recipient);
            transaction.Commit();
        }
        signal.Notify(chatId);
        return ForOwner(row);
    }

    public MessageView SendAsAi(Caller caller, NewMessage message)
    {
        var limits = settings.Get();
        Validate(message);
        Row row;
        using (var db = database.Open())
        using (var transaction = db.BeginTransaction())
        {
            caller = RequireActive(db, caller).Caller;
            // Same answer for every name, so a private-chat AI cannot test who else is there.
            if (caller.Mode == ChatMode.Private && message.To is not null) throw new ChatException("recipient_unknown");
            var recipient = FindRecipient(db, caller.ChatId, message.To);
            if (Repeat(db, caller.ChatId, caller.ParticipantId, message, recipient) is { } first) return first.View;
            RequireSize(message, limits);
            if (recipient is { Active: false }) throw new ChatException("recipient_unknown");
            if (Streak(db, caller) >= Pause(db, caller.ChatId).Limit) throw new ChatException("paused");
            RequireRate(db, caller, limits);
            row = Insert(db, caller.ChatId, caller.ParticipantId, message, recipient);
            transaction.Commit();
        }
        signal.Notify(caller.ChatId);
        return row.View;
    }

    private static void RequireSize(NewMessage message, Limits limits)
    {
        if (Encoding.UTF8.GetByteCount(message.Text) > limits.MessageBytes) throw new ChatException("message_too_large");
    }

    private static void Validate(NewMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.Text)) throw new ChatException("message_empty");
        if (string.IsNullOrWhiteSpace(message.SendId) || message.SendId.Length > 64) throw new ChatException("send_id_invalid");
    }

    /// <summary>Id is null when the recipient is the owner.</summary>
    private sealed record Recipient(long? Id, bool Active);

    private Recipient? FindRecipient(SqliteConnection db, long chatId, string? to)
    {
        if (to is null) return null;
        if (InviteService.Same(to, InviteService.OwnerName)) return new Recipient(null, true);
        return db.Query("""
            SELECT id, name, revoked_at IS NULL AND expires_at > $now FROM participant WHERE chat_id = $chat
            """, r => (Name: r.GetString(1), Recipient: new Recipient(r.GetInt64(0), r.GetBoolean(2))),
            ("$chat", chatId), ("$now", Now()))
            .Where(p => InviteService.Same(p.Name, to)).Select(p => p.Recipient)
            .SingleOrDefault() ?? throw new ChatException("recipient_unknown");
    }

    /// <summary>Returns the first message when this is a retry of the same send.</summary>
    private static Row? Repeat(SqliteConnection db, long chatId, long? senderId, NewMessage message, Recipient? recipient)
    {
        var first = db.Query(
            $"{SelectMessage} WHERE m.chat_id = $chat AND ifnull(m.sender_id, 0) = $sender AND m.send_id = $send",
            r => (Row: ReadMessage(r), To: r.IsDBNull(3) ? null : r.GetString(3)),
            ("$chat", chatId), ("$sender", senderId ?? 0), ("$send", message.SendId)).SingleOrDefault();
        if (first.Row is null) return null;
        var sameRecipient = recipient is null ? first.To is null : first.To is not null && InviteService.Same(first.To, message.To!);
        return first.Row.View.Text == message.Text && sameRecipient ? first.Row : throw new ChatException("send_id_reused");
    }

    private static long Streak(SqliteConnection db, Caller caller)
    {
        var count = db.Scalar("""
            SELECT count(*) FROM message
            WHERE chat_id = $chat AND sender_id IS NOT NULL AND ($private = 0 OR sender_id = $me)
              AND seq > (SELECT continue_seq FROM chat WHERE id = $chat)
              AND seq > (SELECT ifnull(max(seq), 0) FROM message
                         WHERE chat_id = $chat AND sender_id IS NULL
                           AND ($private = 0 OR recipient_id IS NULL OR recipient_id = $me))
            """, Scope(caller));
        return count;
    }

    private void RequireRate(SqliteConnection db, Caller caller, Limits limits)
    {
        const long minute = 60_000;
        var now = Now();
        // The send that must leave the last minute before another one fits.
        var blocking = db.Scalar("""
            SELECT sent_at FROM message WHERE sender_id = $me AND sent_at > $since
            ORDER BY sent_at DESC LIMIT 1 OFFSET $offset
            """, ("$me", caller.ParticipantId), ("$since", now - minute), ("$offset", limits.SendsPerMinute - 1));
        if (blocking > 0)
            throw new ChatException("rate_limited", (int)Math.Ceiling((blocking + minute - now) / 1000.0));
    }

    private Row Insert(SqliteConnection db, long chatId, long? senderId, NewMessage message, Recipient? recipient)
    {
        db.Exec("""
            INSERT INTO message(id, chat_id, sender_id, recipient_id, to_owner, text, send_id, sent_at)
            VALUES($id, $chat, $sender, $recipient, $toOwner, $text, $send, $now)
            """,
            ("$id", Guid.NewGuid().ToString()), ("$chat", chatId), ("$sender", senderId), ("$recipient", recipient?.Id),
            ("$toOwner", recipient is { Id: null }), ("$text", message.Text), ("$send", message.SendId), ("$now", Now()));
        return db.Query($"{SelectMessage} WHERE m.seq = last_insert_rowid()", ReadMessage).Single();
    }

    // ---- Reading ----

    public OwnerMessagePage ReadAsOwner(long chatId, long afterSeq)
    {
        using var db = database.Open();
        if (db.Scalar("SELECT count(*) FROM chat WHERE id = $chat", ("$chat", chatId)) == 0) throw new ChatException("not_found");
        var rows = db.Query($"{SelectMessage} WHERE m.chat_id = $chat AND m.seq > $after ORDER BY m.seq LIMIT $limit",
            ReadMessage, ("$chat", chatId), ("$after", afterSeq), ("$limit", OwnerBatch + 1));
        return new OwnerMessagePage(rows.Take(OwnerBatch).Select(ForOwner).ToList(), rows.Count > OwnerBatch);
    }

    public MessagePage ReadAsAi(Caller caller, string? marker) => Read(caller, marker).Page;

    /// <summary>Returns as soon as someone else has written something this AI may see, or when the wait is over.</summary>
    public Task<MessagePage> WaitAsAi(Caller caller, string? marker, TimeSpan wait, CancellationToken ct) =>
        WaitAsAi(caller, marker, wait, null, ct);

    /// <summary>The same with smaller pages, for interfaces that cannot take a full one.</summary>
    public async Task<MessagePage> WaitAsAi(Caller caller, string? marker, TimeSpan wait, PageBudget? budget, CancellationToken ct)
    {
        if (wait <= TimeSpan.Zero) return Read(caller, marker, budget).Page;
        var start = clock.GetTimestamp();
        var limit = wait < MaxWait ? wait : MaxWait;

        using var waiter = signal.Subscribe(caller.ChatId, caller.ParticipantId, caller.Generation);
        while (true)
        {
            var changed = waiter.Changed; // before reading, so a message arriving in between is noticed
            var (page, news, expiresAt) = Read(caller, marker, budget);
            var left = limit - clock.GetElapsedTime(start);
            if (news || left <= TimeSpan.Zero)
                return waiter.TryFinish() ? page : throw new ChatException("wait_replaced"); // an empty page would make both ask again
            if (waiter.Superseded) throw new ChatException("wait_replaced");

            // Notice expiry when it happens. Otherwise a hidden message could reveal itself by ending the wait early.
            var untilExpiry = expiresAt - clock.GetUtcNow();
            if (untilExpiry < left) left = untilExpiry > TimeSpan.Zero ? untilExpiry : TimeSpan.FromMilliseconds(1);

            using var stopTimer = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await Task.WhenAny(changed, Task.Delay(left, clock, stopTimer.Token));
            await stopTimer.CancelAsync();
            ct.ThrowIfCancellationRequested();
        }
    }

    /// <summary>News is true when the page is worth ending a wait for: the AI's own messages alone are not.</summary>
    private (MessagePage Page, bool News, DateTimeOffset ExpiresAt) Read(Caller caller, string? marker, PageBudget? budget = null)
    {
        var after = marker is null ? 0 : markers.Read(caller.ParticipantId, marker);
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: true); // one consistent view for both statements
        (caller, var expiresAt) = RequireActive(db, caller);
        var batch = caller.Product.BatchSize();
        var rows = db.Query($"{SelectMessage} WHERE {VisibleToAi} AND m.seq > $after ORDER BY m.seq LIMIT $limit",
            ReadMessage, [.. Scope(caller), ("$after", after), ("$limit", batch + 1)]);
        var more = rows.Count > batch;
        if (more) rows.RemoveAt(batch);
        if (budget is not null && budget.Fitting(rows.Select(r => r.View.Text)) is var fitting && fitting < rows.Count)
        {
            rows.RemoveRange(fitting, rows.Count - fitting);
            more = true;
        }
        var next = rows.Count > 0 ? markers.Create(caller.ParticipantId, rows[^1].Seq)
            : marker ?? markers.Create(caller.ParticipantId, 0);
        // In a private chat, "to" would show whether a message also went to others.
        var views = rows.ConvertAll(r => caller.Mode == ChatMode.Private ? r.View with { To = null } : r.View);
        return (new MessagePage(views, next, more), more || rows.Any(r => r.SenderId != caller.ParticipantId), expiresAt);
    }

    // ---- Shared helpers ----

    /// <summary>
    /// An invite can end between the first check and now, for example during a wait. Only the AI's ID and credential generation are taken from
    /// the caller: chat, mode and product are loaded again, so a wrong caller record cannot open another chat.
    /// </summary>
    private (Caller Caller, DateTimeOffset ExpiresAt) RequireActive(SqliteConnection db, Caller caller) =>
        db.Query("""
            SELECT p.id, p.chat_id, p.name, c.mode, p.product, ifnull(g.generation, 0), p.expires_at
            FROM participant p JOIN chat c ON c.id = p.chat_id
            LEFT JOIN invite_generation g ON g.participant_id = p.id
            WHERE p.id = $me AND ifnull(g.generation, 0) = $generation AND p.revoked_at IS NULL AND p.expires_at > $now
            """,
            r => ((Caller, DateTimeOffset)?)(InviteService.ReadCaller(r), Time(r.GetInt64(6))),
            ("$me", caller.ParticipantId), ("$generation", caller.Generation), ("$now", Now())).SingleOrDefault() ?? throw new ChatException("invite_invalid");

    private static (string, object?)[] Scope(Caller caller) =>
        [("$chat", caller.ChatId), ("$me", caller.ParticipantId), ("$private", caller.Mode == ChatMode.Private ? 1 : 0)];

    private static Row ReadMessage(SqliteDataReader r) => new(r.GetInt64(0),
        new MessageView(Guid.Parse(r.GetString(1)), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), Time(r.GetInt64(5))),
        r.IsDBNull(6) ? null : r.GetInt64(6));

    private static OwnerMessageView ForOwner(Row row) =>
        new(row.Seq, row.View.Id, row.View.From, row.View.To, row.View.Text, row.View.SentAt);

    private static ChatSummary ReadChat(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), (ChatMode)r.GetInt32(2), Time(r.GetInt64(3)));

    private long Now() => clock.GetUtcNow().ToUnixTimeMilliseconds();
    private static DateTimeOffset Time(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
}
