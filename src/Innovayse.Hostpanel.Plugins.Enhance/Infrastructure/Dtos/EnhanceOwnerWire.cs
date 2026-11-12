namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that makes a member the owner of an organisation.
/// </summary>
/// <param name="MemberId">
/// The identifier of the membership.
/// </param>
internal sealed record EnhanceOwnerWire(Guid MemberId);
