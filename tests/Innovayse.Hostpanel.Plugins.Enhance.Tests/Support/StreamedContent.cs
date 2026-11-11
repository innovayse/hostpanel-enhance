using System.Net;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// A response body of unannounced length that is written as a stream: it keeps writing until the reader stops it, or it
/// has written the bytes it was given and then waits as a stalled server does. It is how the tests prove that the
/// plugin's read is bounded and can be cancelled.
/// </summary>
internal sealed class StreamedContent : HttpContent
{
    /// <summary>
    /// The size of the pieces the body is written in.
    /// </summary>
    private const int ChunkSize = 8192;

    /// <summary>
    /// The number of bytes to write before stopping, or <see langword="null"/> to write without end.
    /// </summary>
    private readonly long? _bytes;

    /// <summary>
    /// Whether to wait for the cancellation after the bytes are written, instead of ending the body.
    /// </summary>
    private readonly bool _stallAfterwards;

    /// <summary>
    /// Completed when the first bytes have been written, so a test knows the reader is inside the body.
    /// </summary>
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Initializes the content.
    /// </summary>
    /// <param name="bytes">
    /// The number of bytes to write, or <see langword="null"/> to write without end.
    /// </param>
    /// <param name="stallAfterwards">
    /// Whether to wait for the cancellation once the bytes are written, instead of ending the body.
    /// </param>
    public StreamedContent(long? bytes, bool stallAfterwards)
    {
        _bytes = bytes;
        _stallAfterwards = stallAfterwards;
    }

    /// <summary>
    /// Gets a task that completes when the first bytes have been written.
    /// </summary>
    public Task Started => _started.Task;

    /// <summary>
    /// Wraps a body in an answer that carries it.
    /// </summary>
    /// <param name="content">
    /// The body.
    /// </param>
    /// <returns>
    /// A successful answer with the body.
    /// </returns>
    public static HttpResponseMessage Answer(StreamedContent content)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>
    /// Writes the body for a writer that cannot be cancelled.
    /// </summary>
    /// <param name="stream">
    /// The stream to write to.
    /// </param>
    /// <param name="context">
    /// The transport context, which is not used.
    /// </param>
    /// <returns>
    /// A task that completes when the body is written.
    /// </returns>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return SerializeToStreamAsync(stream, context, CancellationToken.None);
    }

    /// <summary>
    /// Writes the body.
    /// </summary>
    /// <param name="stream">
    /// The stream to write to.
    /// </param>
    /// <param name="context">
    /// The transport context, which is not used.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// A task that completes when the body is written, or never for a body without end.
    /// </returns>
    protected override async Task SerializeToStreamAsync(
        Stream stream,
        TransportContext? context,
        CancellationToken cancellationToken)
    {
        var chunk = new byte[ChunkSize];
        Array.Fill(chunk, (byte)' ');
        long written = 0;
        while (_bytes is null || written < _bytes)
        {
            var size = _bytes is { } total ? (int)Math.Min(ChunkSize, total - written) : ChunkSize;
            await stream.WriteAsync(chunk.AsMemory(0, size), cancellationToken);
            written += size;
            _started.TrySetResult();
        }

        if (_stallAfterwards)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    /// <summary>
    /// Reports that the length of the body is not known, as for a body that is streamed.
    /// </summary>
    /// <param name="length">
    /// Set to -1.
    /// </param>
    /// <returns>
    /// Always <see langword="false"/>.
    /// </returns>
    protected override bool TryComputeLength(out long length)
    {
        length = -1;
        return false;
    }
}
