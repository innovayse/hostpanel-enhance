namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

/// <summary>
/// The parts of an account the fake panel is given, so a test can arrange an account whose create stopped half way.
/// </summary>
[Flags]
public enum FakeParts
{
    /// <summary>
    /// Only the customer organisation.
    /// </summary>
    None = 0,

    /// <summary>
    /// A login that is a member, without the ownership.
    /// </summary>
    Member = 1,

    /// <summary>
    /// The member is the owner. Needs <see cref="Member"/>.
    /// </summary>
    Owner = 2,

    /// <summary>
    /// A subscription to the plan.
    /// </summary>
    Subscription = 4,

    /// <summary>
    /// A website on the domain.
    /// </summary>
    Website = 8,

    /// <summary>
    /// A complete account.
    /// </summary>
    All = Member | Owner | Subscription | Website,
}
