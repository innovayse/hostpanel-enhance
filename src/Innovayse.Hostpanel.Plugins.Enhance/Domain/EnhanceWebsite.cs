namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A website of a customer organisation.
/// </summary>
/// <param name="Id">
/// The identifier of the website.
/// </param>
/// <param name="Domain">
/// The primary domain of the website.
/// </param>
public sealed record EnhanceWebsite(Guid Id, string Domain);
