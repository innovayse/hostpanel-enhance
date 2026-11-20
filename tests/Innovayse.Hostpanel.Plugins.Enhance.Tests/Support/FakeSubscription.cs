namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One subscription held by the fake panel.
/// </summary>
internal sealed class FakeSubscription
{
    /// <summary>
    /// Gets or sets the identifier of the subscription.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the plan the subscription is on.
    /// </summary>
    public int PlanId { get; set; }

    /// <summary>
    /// Gets or sets the name of the plan the subscription is on, as the panel last wrote it.
    /// </summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the disk space used, in megabytes.
    /// </summary>
    public long DiskUsedMegabytes { get; set; } = 12;

    /// <summary>
    /// Gets or sets the disk quota in megabytes, or <see langword="null"/> for none.
    /// </summary>
    public long? DiskLimitMegabytes { get; set; } = 500;

    /// <summary>
    /// Gets or sets the traffic used this month, in bytes.
    /// </summary>
    public long BandwidthBytes { get; set; } = 3_145_728;

    /// <summary>
    /// Gets or sets the traffic quota of the plan in megabytes, or <see langword="null"/> for none.
    /// </summary>
    public long? TrafficLimitMegabytes { get; set; } = 2000;
}
