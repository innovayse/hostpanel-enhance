namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One membership held by the fake panel.
/// </summary>
internal sealed class FakeMember
{
    /// <summary>
    /// Gets or sets the identifier of the membership.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the identifier of the login behind the membership.
    /// </summary>
    public Guid LoginId { get; set; }

    /// <summary>
    /// Gets or sets the roles of the member.
    /// </summary>
    public List<string> Roles { get; set; } = [];
}
