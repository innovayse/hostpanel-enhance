namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A person who belongs to a customer organisation.
/// </summary>
/// <param name="Id">
/// The identifier of the membership.
/// </param>
/// <param name="LoginId">
/// The identifier of the login behind the membership.
/// </param>
/// <param name="IsOwner">
/// Whether the member is the owner of the organisation, the member the client signs in as.
/// </param>
public sealed record EnhanceMember(Guid Id, Guid LoginId, bool IsOwner);
