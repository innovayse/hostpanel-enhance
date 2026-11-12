namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// A login as the panel writes it.
/// </summary>
internal sealed record EnhanceLoginWire
{
    /// <summary>
    /// Gets the identifier of the login.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Gets the e-mail address of the login.
    /// </summary>
    public required string Email { get; init; }
}
