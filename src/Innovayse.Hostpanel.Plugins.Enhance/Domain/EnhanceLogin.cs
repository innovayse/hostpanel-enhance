namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// A login registered for a customer organisation.
/// </summary>
/// <param name="Id">
/// The identifier of the login.
/// </param>
/// <param name="Email">
/// The e-mail address of the login, which is the name it signs in with.
/// </param>
public sealed record EnhanceLogin(Guid Id, string Email);
