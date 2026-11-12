using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;

/// <summary>
/// The panel did not answer in a way the plugin can act on: it could not be reached, was too slow, answered from
/// another host, sent too much, answered a status the API does not document for the request (a busy or broken panel,
/// HTTP 429 or 5xx), or sent something that is not the JSON that was expected. What happened to the account is
/// unknown, so it is raised instead of answered and the host retries. The message names the operation and the status
/// only, never the body, which may carry a name, a domain or a secret, and never the text of a transport fault, which
/// may name the address; it has no inner exception for the same reason.
/// </summary>
public sealed class EnhanceProtocolException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="kind">
    /// Why the request failed.
    /// </param>
    /// <param name="message">
    /// What was wrong with the answer, without any part of its body.
    /// </param>
    public EnhanceProtocolException(EnhanceFailureKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the request failed.
    /// </summary>
    public EnhanceFailureKind Kind { get; }
}
