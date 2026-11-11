namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Enums;

/// <summary>
/// What an HTTP 404 means for a request, which depends on what the request addresses.
/// </summary>
public enum EnhanceNotFoundMeaning
{
    /// <summary>
    /// The object the request names is gone, which the caller answers as a missing account.
    /// </summary>
    Resource = 1,

    /// <summary>
    /// The request addresses the organisation the saved server works in, so a 404 means that organisation does not
    /// exist: the server setting is wrong.
    /// </summary>
    Organisation = 2,
}
