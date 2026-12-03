using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Exo.Platform.Web;

/// <summary>Writes Server-Sent Events to an open page.</summary>
public static class EventStream
{
    /// <summary>
    /// Streams events from <paramref name="reader"/> until the page goes away or <paramref name="stopping"/> fires,
    /// with a comment line every <paramref name="keepAlive"/> so the stream stays open.
    /// </summary>
    public static async Task WriteAsync<TEvent>(
        HttpContext context, ChannelReader<TEvent> reader, TimeSpan keepAlive, CancellationToken stopping)
        where TEvent : PageEvent
    {
        // Ending the stream on shutdown keeps an open page from holding the server up.
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
        var aborted = ended.Token;
        var response = context.Response;
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        try
        {
            await WriteTextAsync(": connected\n\n");
            while (true)
            {
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(aborted);
                tick.CancelAfter(keepAlive);
                string message;
                try
                {
                    var update = await reader.ReadAsync(tick.Token);
                    message = $"event: {update.Name}\ndata: {update.Data()}\n\n";
                }
                catch (OperationCanceledException) when (!aborted.IsCancellationRequested)
                {
                    message = ": keep-alive\n\n";
                }
                catch (ChannelClosedException)
                {
                    return;
                }

                await WriteTextAsync(message);
            }
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested)
        {
        }

        async Task WriteTextAsync(string text)
        {
            await response.WriteAsync(text, aborted);
            await response.Body.FlushAsync(aborted);
        }
    }
}
