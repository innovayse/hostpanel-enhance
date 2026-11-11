namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// A member of an organisation as the panel writes it.
/// </summary>
internal sealed record EnhanceMemberWire
{
    /// <summary>
    /// Gets the identifier of the membership.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Gets the identifier of the login behind the membership.
    /// </summary>
    public required Guid LoginId { get; init; }

    /// <summary>
    /// Gets the roles the member has in the organisation.
    /// </summary>
    public required IReadOnlyList<string> Roles { get; init; }
}
