namespace Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;

/// <summary>
/// The panel does not accept the saved access token: it answered HTTP 401. That is a wrong server setting, not an
/// outcome for one account, so it is raised for every operation; the connection test reports it as a failed
/// authentication. A valid token that lacks a permission is a different case (HTTP 403) and is answered as a refusal.
/// The message never holds the token.
/// </summary>
public sealed class EnhanceAccessRejectedException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="message">
    /// What was refused, without the token or any part of the answer body.
    /// </param>
    public EnhanceAccessRejectedException(string message)
        : base(message)
    {
    }
}
