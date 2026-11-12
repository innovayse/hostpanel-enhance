namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;

/// <summary>
/// One login held by the fake panel.
/// </summary>
internal sealed class FakeLogin
{
    /// <summary>
    /// Gets or sets the identifier of the login.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the e-mail address of the login.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the password the login was created with.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the identifier of the customer the login was created for.
    /// </summary>
    public Guid CustomerId { get; set; }
}
