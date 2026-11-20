namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A customer organisation of the panel: the hosting account the host sold.
/// </summary>
/// <param name="Id">
/// The identifier of the organisation, which is the provisioning reference of the account.
/// </param>
/// <param name="Name">
/// The name of the organisation, which is the user name the host chose.
/// </param>
/// <param name="IsSuspended">
/// Whether the organisation is suspended.
/// </param>
/// <param name="OwnerId">
/// The identifier of the membership that owns the organisation, as the panel records it, or <see langword="null"/> when
/// the organisation has no owner yet.
/// </param>
/// <param name="OwnerLoginId">
/// The identifier of the login behind the owning membership, as the panel records it, or <see langword="null"/> when
/// the organisation has no owner yet.
/// </param>
public sealed record EnhanceCustomer(Guid Id, string Name, bool IsSuspended, Guid? OwnerId, Guid? OwnerLoginId);
