using AIChatko.Data;

namespace AIChatko.Chat;

public sealed partial class ChatService
{
    // Bounded owner navigation. The existing forward feed and opaque AI markers are independent.
    internal OwnerMessagePage OwnerHistory(long chatId, long? before, long? after)
    {
        if (before is <= 0 || after is <= 0 || (before.HasValue && after.HasValue))
            throw new ChatException("request_invalid");
        const int size = 50;
        using var db = database.Open();
        using var snapshot = db.BeginTransaction(deferred: true);
        if (db.Scalar("SELECT count(*) FROM chat WHERE id=$chat", ("$chat", chatId)) == 0)
            throw new ChatException("not_found");
        var direction = after.HasValue ? "AND m.seq > $cursor ORDER BY m.seq"
            : before.HasValue ? "AND m.seq < $cursor ORDER BY m.seq DESC"
            : "ORDER BY m.seq DESC";
        var rows = db.Query($"{SelectMessage} WHERE m.chat_id = $chat {direction} LIMIT $limit",
            ReadMessage, ("$chat", chatId), ("$cursor", before ?? after), ("$limit", size + 1));
        var more = rows.Count > size;
        if (more) rows.RemoveAt(size);
        if (!after.HasValue) rows.Reverse();
        return new OwnerMessagePage(rows.ConvertAll(ForOwner), more);
    }
}
