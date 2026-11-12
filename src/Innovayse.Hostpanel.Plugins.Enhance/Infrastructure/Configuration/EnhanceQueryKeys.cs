namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;

/// <summary>
/// The names of the query arguments the plugin sends, written once.
/// </summary>
internal static class EnhanceQueryKeys
{
    /// <summary>
    /// The position in a listing to start from.
    /// </summary>
    public const string Offset = "offset";

    /// <summary>
    /// The most items a page of a listing holds.
    /// </summary>
    public const string Limit = "limit";

    /// <summary>
    /// The text a listing is narrowed to.
    /// </summary>
    public const string Search = "search";

    /// <summary>
    /// The switch that makes a delete remove the data instead of only marking it.
    /// </summary>
    public const string Force = "force";

    /// <summary>
    /// The organisation a new login is created for.
    /// </summary>
    public const string OrgId = "orgId";

    /// <summary>
    /// The value of a switch that is on.
    /// </summary>
    public const string True = "true";
}
