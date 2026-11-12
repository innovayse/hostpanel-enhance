namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One customer organisation held by the fake panel, with what hangs under it.
/// </summary>
internal sealed class FakeCustomer
{
    /// <summary>
    /// Gets or sets the identifier of the organisation.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the name of the organisation.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value telling whether the organisation is suspended.
    /// </summary>
    public bool Suspended { get; set; }

    /// <summary>
    /// Gets or sets a value telling whether the panel has marked the organisation deleted.
    /// </summary>
    public bool Deleted { get; set; }

    /// <summary>
    /// Gets the members of the organisation.
    /// </summary>
    public List<FakeMember> Members { get; } = [];

    /// <summary>
    /// Gets the subscriptions of the organisation.
    /// </summary>
    public List<FakeSubscription> Subscriptions { get; } = [];

    /// <summary>
    /// Gets the websites of the organisation.
    /// </summary>
    public List<FakeWebsite> Websites { get; } = [];
}
