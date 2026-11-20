namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;

/// <summary>
/// The words of Enhance's own vocabulary that the plugin reads or sends as values, written once.
/// </summary>
internal static class EnhanceWireNames
{
    /// <summary>
    /// The status of an object that is in use.
    /// </summary>
    public const string StatusActive = "active";

    /// <summary>
    /// The status of an object that is suspended.
    /// </summary>
    public const string StatusSuspended = "suspended";

    /// <summary>
    /// The status of a website that is switched off.
    /// </summary>
    public const string StatusDisabled = "disabled";

    /// <summary>
    /// The status of an object the panel has marked deleted.
    /// </summary>
    public const string StatusDeleted = "deleted";

    /// <summary>
    /// The role a member gets before it is made the owner. It is the highest role the panel lets a member be given
    /// directly: the API's role list also holds <c>Owner</c>, but ownership is only passed on by the request that makes
    /// an existing member the owner (<c>PUT orgs/{id}/owner</c>), which demotes the previous owner to this very role.
    /// So a member is created as a super administrator, then promoted, and a customer that loses its owner keeps a
    /// working administrator. Any lower role (<c>Business</c>, <c>SiteAccess</c>, <c>Support</c>, <c>Sysadmin</c>)
    /// could not manage the organisation after the demotion.
    /// </summary>
    public const string RoleSuperAdmin = "SuperAdmin";

    /// <summary>
    /// The name of the resource that counts disk space.
    /// </summary>
    public const string ResourceDiskSpace = "diskspace";

    /// <summary>
    /// The name of the resource that counts the traffic a plan allows in a month.
    /// </summary>
    public const string ResourceTransfer = "transfer";
}
