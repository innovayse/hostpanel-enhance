namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One website held by the fake panel.
/// </summary>
internal sealed class FakeWebsite
{
    /// <summary>
    /// Gets or sets the identifier of the website.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the primary domain of the website.
    /// </summary>
    public string Domain { get; set; } = string.Empty;
}
