namespace Exo.Platform.Conversations;

/// <summary>
/// Whether the agent waits on a tool, counting each blocking wait and each watcher's check. A short grace after the last
/// one ends hides the gap between two checks, so the page does not flicker.
/// </summary>
/// <param name="changed">Called, outside any lock, each time <see cref="Waiting"/> changes.</param>
public sealed class AgentPresence(TimeProvider time, Action changed)
{
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(5);

    private readonly Lock gate = new();
    private int visits;
    private bool waiting;
    private ITimer? expiry;

    public bool Waiting
    {
        get
        {
            lock (gate)
            {
                return waiting;
            }
        }
    }

    /// <summary>Counts the agent as waiting until the returned visit is disposed.</summary>
    public AgentVisit Enter()
    {
        bool started;
        lock (gate)
        {
            visits++;
            expiry?.Dispose();
            expiry = null;
            started = !waiting;
            waiting = true;
        }

        if (started)
        {
            changed();
        }

        return new AgentVisit(this);
    }

    private void Leave(bool tookWork)
    {
        lock (gate)
        {
            visits--;
            if (visits > 0)
            {
                return;
            }

            // An agent that took work is busy with it now, so the grace would only delay "working".
            if (!tookWork)
            {
                expiry = time.CreateTimer(_ => Expire(), null, Grace, Timeout.InfiniteTimeSpan);
                return;
            }

            waiting = false;
        }

        changed();
    }

    private void Expire()
    {
        lock (gate)
        {
            if (visits > 0 || !waiting)
            {
                return;
            }

            expiry?.Dispose();
            expiry = null;
            waiting = false;
        }

        changed();
    }

    /// <summary>One wait or check by the agent.</summary>
    public sealed class AgentVisit : IDisposable
    {
        private readonly AgentPresence presence;
        private bool tookWork;
        private int left;

        internal AgentVisit(AgentPresence presence) => this.presence = presence;

        /// <summary>Marks that the agent was handed work, so it stops counting as waiting at once.</summary>
        public void TookWork() => tookWork = true;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref left, 1) == 0)
            {
                presence.Leave(tookWork);
            }
        }
    }
}
