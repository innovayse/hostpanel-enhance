namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

/// <summary>
/// The body of the request that creates a customer organisation.
/// </summary>
/// <param name="Name">
/// The name of the organisation.
/// </param>
internal sealed record EnhanceNewCustomerWire(string Name);
