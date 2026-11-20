namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// An organisation as the panel writes it.
/// </summary>
internal sealed record EnhanceOrgWire
{
    /// <summary>
    /// Gets the identifier of the organisation.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Gets the name of the organisation.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the status of the organisation: <c>active</c>, <c>suspended</c> or <c>deleted</c>.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Gets the member who suspended the organisation, when it is suspended.
    /// </summary>
    public Guid? SuspendedBy { get; init; }

    /// <summary>
    /// Gets the identifier of the membership that owns the organisation, when it has an owner.
    /// </summary>
    public Guid? OwnerId { get; init; }

    /// <summary>
    /// Gets the identifier of the login behind the owning membership, when the organisation has an owner.
    /// </summary>
    public Guid? OwnerLoginId { get; init; }
}
