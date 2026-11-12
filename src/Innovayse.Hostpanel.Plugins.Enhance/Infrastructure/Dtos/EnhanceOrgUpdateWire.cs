namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that suspends or unsuspends an organisation.
/// </summary>
/// <param name="IsSuspended">
/// Whether the organisation is to be suspended.
/// </param>
internal sealed record EnhanceOrgUpdateWire(bool IsSuspended);
