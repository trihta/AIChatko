namespace AIChatko.Chat;

/// <summary>Wakes requests that wait for something to change in a chat. Each AI has at most one waiter.</summary>
public sealed class ChatSignal
{
    private readonly Lock gate = new();
    private readonly Dictionary<long, Waiter> waiters = [];

    private TaskCompletionSource owner = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task OwnerChanged { get { lock (gate) return owner.Task; } }

    public void NotifyOwner()
    {
        lock (gate)
        {
            owner.TrySetResult();
            owner = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public int Waiting { get { lock (gate) return waiters.Count; } }

    /// <summary>Starts waiting and ends any older wait by the same AI.</summary>
    public Waiter Subscribe(long chatId, long participantId, long generation)
    {
        lock (gate)
        {
            if (waiters.TryGetValue(participantId, out var older))
            {
                // A request authenticated before rotation may arrive here after its successor.
                if (older.Generation > generation) throw new ChatException("invite_invalid");
                older.Wake(superseded: true);
            }
            return waiters[participantId] = new Waiter(this, chatId, participantId, generation);
        }
    }

    public void Notify(long chatId)
    {
        NotifyOwner();
        lock (gate)
            foreach (var waiter in waiters.Values)
                if (waiter.ChatId == chatId) waiter.Wake(superseded: false);
    }

    public sealed class Waiter(ChatSignal signal, long chatId, long participantId, long generation) : IDisposable
    {
        private TaskCompletionSource changed = NewSource();

        internal long Generation => generation;
        internal long ChatId => chatId;
        public bool Superseded { get; private set; }

        /// <summary>Take this before reading, then await it: a change in between completes it.</summary>
        public Task Changed { get { lock (signal.gate) return changed.Task; } }

        /// <summary>Claims the right to answer. False when a newer wait took over, so only one of the two delivers a page.</summary>
        public bool TryFinish()
        {
            lock (signal.gate)
            {
                if (Superseded) return false;
                Dispose();
                return true;
            }
        }

        internal void Wake(bool superseded)
        {
            Superseded |= superseded;
            changed.TrySetResult();
            changed = NewSource();
        }

        public void Dispose()
        {
            lock (signal.gate)
                if (signal.waiters.GetValueOrDefault(participantId) == this) signal.waiters.Remove(participantId);
        }

        private static TaskCompletionSource NewSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
