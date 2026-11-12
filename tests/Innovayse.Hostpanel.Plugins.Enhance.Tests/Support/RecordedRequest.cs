using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One request the plugin sent to the fake Enhance panel, captured for assertions.
/// </summary>
/// <param name="Route">
/// Which request the fake took it for.
/// </param>
/// <param name="Method">
/// The HTTP method.
/// </param>
/// <param name="Scheme">
/// The scheme of the address, <c>https</c> or <c>http</c>.
/// </param>
/// <param name="Host">
/// The host the request was addressed to.
/// </param>
/// <param name="Port">
/// The port the request was addressed to.
/// </param>
/// <param name="Path">
/// The path without its leading slash.
/// </param>
/// <param name="Query">
/// The query arguments, names and values decoded.
/// </param>
/// <param name="Body">
/// The request body; empty when there was none.
/// </param>
/// <param name="Authorization">
/// The authorization header as sent, scheme and value; empty when the request carried none.
/// </param>
internal sealed record RecordedRequest(
    FakeRoute Route,
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    IReadOnlyDictionary<string, string> Query,
    string Body,
    string Authorization);
