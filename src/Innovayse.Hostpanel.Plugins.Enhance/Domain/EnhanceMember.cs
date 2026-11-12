namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A person who belongs to a customer organisation.
/// </summary>
/// <param name="Id">
/// The identifier of the membership.
/// </param>
/// <param name="LoginId">
/// The identifier of the login behind the membership, which is how the member the plugin made is told from any other.
/// </param>
public sealed record EnhanceMember(Guid Id, Guid LoginId);
