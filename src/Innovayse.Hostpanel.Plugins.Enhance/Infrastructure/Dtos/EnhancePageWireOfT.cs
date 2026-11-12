namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// One page of a listing as the panel writes it.
/// </summary>
/// <typeparam name="T">
/// The wire shape of one item.
/// </typeparam>
internal sealed record EnhancePageWire<T>
{
    /// <summary>
    /// Gets the items on this page.
    /// </summary>
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>
    /// Gets how many items the whole listing holds.
    /// </summary>
    public required int Total { get; init; }
}
