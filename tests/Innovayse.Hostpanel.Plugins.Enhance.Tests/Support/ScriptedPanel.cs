using System.Net;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// A panel whose every answer comes from a function the test supplies, for the failures the fake panel does not model:
/// a refused connection, a stalled answer, a body of a size the test chooses.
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
    /// Answers a request with the test's function.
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
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return _script(request, cancellationToken);
    }
}
