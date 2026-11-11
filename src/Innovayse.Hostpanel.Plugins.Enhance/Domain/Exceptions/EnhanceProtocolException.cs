namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;

/// <summary>
/// The panel answered, but not with an outcome the plugin can act on: a busy or broken panel (HTTP 429 or 5xx), a
/// status the API does not use, an answer that is not the JSON that was expected, or a link that is not on the panel.
/// What happened to the account is unknown, so it is raised instead of answered and the host retries. The message names
/// the operation and the status only, never the body, which may carry a name, a domain or a secret.
/// </summary>
public sealed class EnhanceProtocolException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="message">
    /// What was wrong with the answer, without any part of its body.
    /// </param>
    public EnhanceProtocolException(string message)
        : base(message)
    {
    }
}
