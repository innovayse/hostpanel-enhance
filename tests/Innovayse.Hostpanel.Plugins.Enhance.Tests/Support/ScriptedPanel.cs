using System.Net;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// A panel whose every answer comes from a function the test supplies, for the failures the fake panel does not model:
/// a refused connection, a stalled answer, a body of a size the test chooses, an answer from another address.
/// </summary>
internal sealed class ScriptedPanel : HttpMessageHandler
{
    /// <summary>
    /// The function that answers each request.
    /// </summary>
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _script;

    /// <summary>
    /// Initializes the panel.
    /// </summary>
    /// <param name="script">
    /// The function that answers each request.
    /// </param>
    public ScriptedPanel(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> script)
    {
        _script = script;
    }

    /// <summary>
    /// Gets or sets the address every answer claims to come from, as after a redirect to another host, or
    /// <see langword="null"/> to answer from the address the request was sent to.
    /// </summary>
    public Uri? AnswerFromAddress { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the answers carry no request at all, as a response that was built
    /// without one.
    /// </summary>
    public bool OmitAnsweredRequest { get; set; }

    /// <summary>
    /// Builds a panel that answers every request with one status and one body.
    /// </summary>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <param name="body">
    /// The body.
    /// </param>
    /// <returns>
    /// The panel.
    /// </returns>
    public static ScriptedPanel Answering(HttpStatusCode status, string body)
    {
        return new ScriptedPanel(
            (_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) }));
    }

    /// <summary>
    /// Builds a panel that answers every request with a body that is a stream.
    /// </summary>
    /// <param name="body">
    /// The body.
    /// </param>
    /// <param name="declaredLength">
    /// The length the answer declares in its <c>Content-Length</c> header, or <see langword="null"/> to declare none.
    /// </param>
    /// <returns>
    /// The panel.
    /// </returns>
    public static ScriptedPanel Streaming(Stream body, long? declaredLength)
    {
        return new ScriptedPanel(
            (_, _) =>
            {
                var content = new StreamContent(body);
                content.Headers.ContentLength = declaredLength;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            });
    }

    /// <summary>
    /// Builds a panel that cannot be reached: every request fails the way a refused connection does.
    /// </summary>
    /// <returns>
    /// The panel.
    /// </returns>
    public static ScriptedPanel Unreachable()
    {
        return new ScriptedPanel(
            (_, _) => throw new HttpRequestException("connection refused by enhance.example.test:443"));
    }

    /// <summary>
    /// Builds a panel that never sends its headers: the client's own timeout cancels the wait, the way the host's
    /// transport does, although the caller has not cancelled.
    /// </summary>
    /// <returns>
    /// The panel.
    /// </returns>
    public static ScriptedPanel HeadersNeverArrive()
    {
        return new ScriptedPanel(
            (_, _) => throw new TaskCanceledException("The request was cancelled by enhance.example.test."));
    }

    /// <summary>
    /// Answers a request with the test's function and attaches the request to the answer, as the real handler does.
    /// </summary>
    /// <param name="request">
    /// The request.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancellation token.
    /// </param>
    /// <returns>
    /// The answer the function gives.
    /// </returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await _script(request, cancellationToken);
        if (AnswerFromAddress is { } other)
        {
            response.RequestMessage = new HttpRequestMessage(request.Method, other);
        }
        else if (!OmitAnsweredRequest)
        {
            response.RequestMessage = request;
        }

        return response;
    }
}
