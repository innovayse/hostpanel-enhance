namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that makes a login a member of an organisation.
/// </summary>
/// <param name="LoginId">
/// The identifier of the login.
/// </param>
/// <param name="Roles">
/// The roles the member gets.
/// </param>
internal sealed record EnhanceNewMemberWire(Guid LoginId, IReadOnlyList<string> Roles);
