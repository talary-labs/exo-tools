using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Exo.Platform.Web;

/// <summary>Something an open page should learn about; <see cref="Name"/> is the event stream's event name.</summary>
/// <param name="Topic">What the event is about, such as a review or a session; a page follows one topic.</param>
public abstract record PageEvent(string Topic)
{
    public abstract string Name { get; }

    /// <summary>The event's data line, as JSON.</summary>
    public abstract string Data();
}

/// <summary>Fans events out to every listener of their topic.</summary>
public class EventHub<TEvent>
    where TEvent : PageEvent
{
    private readonly ConcurrentDictionary<Subscription, string> subscriptions = new();

    public Subscription Subscribe(string topic)
    {
        var subscription = new Subscription(this);
        subscriptions[subscription] = topic;
        return subscription;
    }

    /// <summary>How many listeners, such as open pages, follow the topic.</summary>
    public int SubscriberCount(string topic) => subscriptions.Values.Count(id => id == topic);

    public void Publish(TEvent update)
    {
        foreach (var (subscription, topic) in subscriptions)
        {
            if (topic == update.Topic)
            {
                subscription.Channel.Writer.TryWrite(update);
            }
        }
    }

    /// <summary>One listener's queue of events; dispose to stop listening.</summary>
    public sealed class Subscription(EventHub<TEvent> owner) : IDisposable
    {
        internal Channel<TEvent> Channel { get; } = System.Threading.Channels.Channel.CreateUnbounded<TEvent>();

        public ChannelReader<TEvent> Reader => Channel.Reader;

        public void Dispose()
        {
            owner.subscriptions.TryRemove(this, out _);
            Channel.Writer.TryComplete();
        }
    }
}
