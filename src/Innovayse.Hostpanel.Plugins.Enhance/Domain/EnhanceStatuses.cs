using System.Net;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// Reads the HTTP status of a panel answer that the plugin keeps as the outcome of a command.
/// </summary>
public static class EnhanceStatuses
{
    /// <summary>
    /// Tells whether the panel accepted a command.
    /// </summary>
    /// <param name="status">
    /// The status the panel answered with.
    /// </param>
    /// <returns>
    /// <see langword="true"/> for a status in the 2xx range.
    /// </returns>
    public static bool Succeeded(HttpStatusCode status)
    {
        return status is >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices;
    }
}
