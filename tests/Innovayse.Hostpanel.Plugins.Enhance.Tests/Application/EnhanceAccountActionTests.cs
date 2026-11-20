using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// Suspend, unsuspend, terminate, change package and change password: the state is read first, a refusal is read again,
/// and an account that is gone is answered as the contract says.
/// </summary>
public sealed class EnhanceAccountActionTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds the suspend of an account.
    /// </summary>
    /// <param name="customer">
    /// The customer the account is.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    private static PanelSuspendContext Suspend(FakeCustomer customer)
    {
        return new PanelSuspendContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(customer.Id.ToString()),
            "overdue");
    }

    /// <summary>
    /// Builds the terminate of an account.
    /// </summary>
    /// <param name="reference">
    /// The reference the host stored, or <see langword="null"/>.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    private static PanelTerminateContext Terminate(string? reference)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "cancelled");
    }

    /// <summary>
    /// Builds the package change of an account.
    /// </summary>
    /// <param name="customer">
    /// The customer the account is.
    /// </param>
    /// <param name="package">
    /// The plan name to move to.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    private static PanelChangePackageContext Change(FakeCustomer customer, string package)
    {
        return new PanelChangePackageContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(customer.Id.ToString()),
            new PanelPackage(package));
    }

    /// <summary>
    /// An active account is suspended with one request.
    /// </summary>
    [Fact]
    public async Task Suspend_ActiveAccount_Suspends()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(customer.Suspended);
        var request = Assert.Single(Harness.Panel.Requests, call => call.Route == FakeRoute.CustomerSuspend);
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("{\"isSuspended\":true}", request.Body);
    }

    /// <summary>
    /// An account that is already suspended is a success and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Suspend_AlreadySuspended_IsAlreadyAppliedWithoutAChange()
    {
        var customer = Harness.Panel.AddCustomer("acme01", suspended: true);

        var result = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.CustomerSuspend));
    }

    /// <summary>
    /// A suspended account is unsuspended with one request, and an active one is already done.
    /// </summary>
    [Fact]
    public async Task Unsuspend_SuspendedThenActive_UnsuspendsThenIsAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01", suspended: true);

        var context = ProviderHarness.Account(customer);

        var first = await Harness.Provider.UnsuspendAccountAsync(context, CancellationToken.None);
        var second = await Harness.Provider.UnsuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.False(customer.Suspended);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerSuspend));
    }

    /// <summary>
    /// An account the panel does not hold, and a reference that names no account, are not found; the second sends
    /// nothing.
    /// </summary>
    [Fact]
    public async Task Suspend_AccountThePanelDoesNotHold_IsNotFound()
    {
        var ghost = ProviderHarness.Ghost();
        var unknown = await Harness.Provider.SuspendAccountAsync(
            new PanelSuspendContext(ghost.Server, ghost.Service, "overdue"),
            CancellationToken.None);
        var requestsBefore = Harness.Panel.Requests.Count;
        var references = new[] { null, string.Empty, "acme01", "00000000-0000-0000-0000-000000000000" };

        foreach (var reference in references)
        {
            var result = await Harness.Provider.SuspendAccountAsync(
                new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "overdue"),
                CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        }

        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.Equal(requestsBefore, Harness.Panel.Requests.Count);
    }

    /// <summary>
    /// A suspend whose answer was an error although the panel did it is read again and answered as already done.
    /// </summary>
    [Fact]
    public async Task Suspend_AnswerLostAsABadRequest_RereadsTheStateAndIsAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.AppliedButAnswered[FakeRoute.CustomerSuspend] = HttpStatusCode.BadRequest;

        var result = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.True(customer.Suspended);
    }

    /// <summary>
    /// A suspend that was refused and left the account active is a refusal: access when the token lacks the permission,
    /// the catch-all reason otherwise.
    /// </summary>
    [Fact]
    public async Task Suspend_RefusedWhileTheAccountStaysActive_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.CustomerSuspend] = HttpStatusCode.Forbidden;
        var denied = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.CustomerSuspend] = HttpStatusCode.BadRequest;

        var other = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal(PanelRefusalReason.Other, other.Reason);
        Assert.False(customer.Suspended);
    }

    /// <summary>
    /// A token that is valid but may not read the account is a refusal, not a missing account.
    /// </summary>
    [Fact]
    public async Task Suspend_ReadForbidden_IsRefusedAsAccessDenied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.CustomerRead] = HttpStatusCode.Forbidden;

        var result = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A customer the panel has marked deleted is a missing account.
    /// </summary>
    [Fact]
    public async Task Suspend_DeletedCustomer_IsNotFound()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        customer.Deleted = true;

        var result = await Harness.Provider.SuspendAccountAsync(Suspend(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// An existing account is deleted together with its data, and the answer says it was removed now.
    /// </summary>
    [Fact]
    public async Task Terminate_ExistingAccount_RemovesItWithItsData()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await Harness.Provider.TerminateAccountAsync(
            Terminate(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Panel.Customers);
        var removal = Assert.Single(Harness.Panel.Requests, call => call.Route == FakeRoute.CustomerDelete);
        Assert.Equal(HttpMethod.Delete, removal.Method);
        Assert.Equal("true", removal.Query["force"]);
    }

    /// <summary>
    /// An account that is gone is already terminated, whether the panel holds no customer, marks it deleted or the
    /// reference names no account, and nothing is deleted.
    /// </summary>
    [Fact]
    public async Task Terminate_AccountThatIsGone_IsAlreadyApplied()
    {
        var deleted = Harness.Panel.AddCustomer("acme01");
        deleted.Deleted = true;
        var references = new[]
        {
            Guid.NewGuid().ToString(),
            deleted.Id.ToString(),
            null,
            "acme01",
            "00000000-0000-0000-0000-000000000000",
        };

        foreach (var reference in references)
        {
            var result = await Harness.Provider.TerminateAccountAsync(Terminate(reference), CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        }

        Assert.Equal(0, Harness.Panel.Count(FakeRoute.CustomerDelete));
    }

    /// <summary>
    /// A delete the panel answers as missing is already terminated.
    /// </summary>
    [Fact]
    public async Task Terminate_DeleteAnsweredAsMissing_IsAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.CustomerDelete] = HttpStatusCode.NotFound;

        var result = await Harness.Provider.TerminateAccountAsync(
            Terminate(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A delete that was refused while the account is still there is a refusal, not already applied.
    /// </summary>
    [Fact]
    public async Task Terminate_RefusedWhileTheAccountStays_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.CustomerDelete] = HttpStatusCode.Forbidden;
        var denied = await Harness.Provider.TerminateAccountAsync(
            Terminate(customer.Id.ToString()),
            CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.CustomerDelete] = HttpStatusCode.BadRequest;

        var other = await Harness.Provider.TerminateAccountAsync(
            Terminate(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, denied.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal(PanelRefusalReason.Other, other.Reason);
        Assert.Single(Harness.Panel.Customers);
    }

    /// <summary>
    /// A delete that was refused although the account is gone afterwards reaches the wanted state: already applied.
    /// </summary>
    [Fact]
    public async Task Terminate_RefusedButTheAccountIsGone_IsAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.AppliedButAnswered[FakeRoute.CustomerDelete] = HttpStatusCode.BadRequest;

        var result = await Harness.Provider.TerminateAccountAsync(
            Terminate(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Panel.Customers);
    }

    /// <summary>
    /// An account moves to another plan, and a repeat answers that it is already on it.
    /// </summary>
    [Fact]
    public async Task ChangePackage_ToAKnownPlan_MovesTheSubscriptionOnce()
    {
        var customer = Harness.Panel.AddCustomer("acme01", plan: "starter");

        var first = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);
        var second = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal("business", Assert.Single(customer.Subscriptions).PlanName);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.SubscriptionChange));
    }

    /// <summary>
    /// An account already on the plan is answered before the plan list is read, so the answer survives the plan leaving
    /// the list.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AlreadyOnThePlan_IsAnsweredBeforeThePlanListIsRead()
    {
        var customer = Harness.Panel.AddCustomer("acme01", plan: "business");
        Harness.Panel.Plans.RemoveAll(plan => plan.Name == "business");

        var result = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.PlansList));
    }

    /// <summary>
    /// A plan the panel does not offer is refused as an unknown package, and so is a plan name with a control
    /// character, which is refused before any request.
    /// </summary>
    [Fact]
    public async Task ChangePackage_UnknownOrUnsendablePlan_IsRefusedAsAnUnknownPackage()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var unknown = await Harness.Provider.ChangePackageAsync(Change(customer, "platinum"), CancellationToken.None);
        var requestsBefore = Harness.Panel.Requests.Count;

        var unsendable = await Harness.Provider.ChangePackageAsync(
            Change(customer, "busi\nness"),
            CancellationToken.None);
        var lone = await Harness.Provider.ChangePackageAsync(
            Change(customer, "busi\uD800ness"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, unknown.Reason);
        Assert.Equal(PanelRefusalReason.PackageUnknown, unsendable.Reason);
        Assert.Equal(PanelRefusalReason.PackageUnknown, lone.Reason);
        Assert.Equal(requestsBefore, Harness.Panel.Requests.Count);
        Assert.Equal("starter", Assert.Single(customer.Subscriptions).PlanName);
    }

    /// <summary>
    /// An account with no subscription has no plan to move from, so the change is refused with the catch-all reason.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AccountWithoutASubscription_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.Member | FakeParts.Owner);

        var result = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A change whose answer was an error although the panel did it is read again and answered as already done.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AnswerLostAsABadRequest_RereadsThePlanAndIsAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01", plan: "starter");
        Harness.Panel.AppliedButAnswered[FakeRoute.SubscriptionChange] = HttpStatusCode.BadRequest;

        var result = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A change the panel refuses is refused as an unknown package, or as access when the token lacks the permission.
    /// </summary>
    [Fact]
    public async Task ChangePackage_RefusedByThePanel_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01", plan: "starter");
        Harness.Panel.Failures[FakeRoute.SubscriptionChange] = HttpStatusCode.BadRequest;
        var invalid = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.SubscriptionChange] = HttpStatusCode.Forbidden;

        var denied = await Harness.Provider.ChangePackageAsync(Change(customer, "business"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, invalid.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal("starter", Assert.Single(customer.Subscriptions).PlanName);
    }

    /// <summary>
    /// A package change for an account the panel does not hold is not found.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AccountThePanelDoesNotHold_IsNotFound()
    {
        var ghost = ProviderHarness.Ghost();

        var result = await Harness.Provider.ChangePackageAsync(
            new PanelChangePackageContext(ghost.Server, ghost.Service, new PanelPackage("business")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// Builds the password change of an account.
    /// </summary>
    /// <param name="reference">
    /// The reference the host stored, or <see langword="null"/>.
    /// </param>
    /// <param name="password">
    /// The new password.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    private static PanelChangePasswordContext ChangePassword(string? reference, string password = "Fresh-pass-6071")
    {
        return new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.Service(reference), password);
    }

    /// <summary>
    /// The password is set on the login that owns the organisation, with the password in the body and nowhere else.
    /// </summary>
    [Fact]
    public async Task ChangePassword_ExistingAccount_SetsThePasswordOfTheOwningLogin()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var ownerLogin = Harness.Panel.Logins.Single(login => login.CustomerId == customer.Id);

        var result = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("Fresh-pass-6071", ownerLogin.Password);
        var request = Assert.Single(Harness.Panel.Requests, entry => entry.Route == FakeRoute.LoginPassword);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("api/v2/logins/" + ownerLogin.Id + "/password", request.Path);
        Assert.Equal("{\"newPassword\":\"Fresh-pass-6071\"}", request.Body);
        Assert.DoesNotContain("Fresh-pass-6071", request.Path, StringComparison.Ordinal);
        Assert.DoesNotContain("Fresh-pass-6071", string.Join('&', request.Query.Values));
    }

    /// <summary>
    /// Setting the same password again is a success, so a repeat after a lost answer ends in the same state.
    /// </summary>
    [Fact]
    public async Task ChangePassword_Repeated_SucceedsAgain()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var first = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);
        var second = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, second.Outcome);
    }

    /// <summary>
    /// A password the plugin cannot send is refused as a rejected password without a request.
    /// </summary>
    [Fact]
    public async Task ChangePassword_UnsendablePassword_IsRejectedWithoutARequest()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString(), "pass\u0000word"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>
    /// A password the panel's policy rejects is refused as a rejected password, and a token without the permission is
    /// refused as access denied.
    /// </summary>
    [Fact]
    public async Task ChangePassword_RefusedByThePanel_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var weak = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString(), FakeEnhancePanel.WeakPassword),
            CancellationToken.None);
        Harness.Panel.Failures[FakeRoute.LoginPassword] = HttpStatusCode.Forbidden;

        var denied = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, weak.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
    }

    /// <summary>
    /// An organisation without an owner has no login to set the password of, so the change is refused and nothing is
    /// sent to the login address.
    /// </summary>
    [Fact]
    public async Task ChangePassword_AccountWithoutOwner_IsRefusedWithoutAPasswordRequest()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.None);

        var result = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.LoginPassword));
    }

    /// <summary>
    /// An owner login that is not registered for this organisation may belong to other organisations too, so the change
    /// is refused and no password request is sent.
    /// </summary>
    [Fact]
    public async Task ChangePassword_OwnerLoginOfAnotherOrganisation_IsRefusedWithoutAPasswordRequest()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var other = Harness.Panel.AddCustomer("other01");
        var foreignLogin = Harness.Panel.Logins.Single(login => login.CustomerId == other.Id);
        customer.Members.Single().LoginId = foreignLogin.Id;

        var result = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(customer.Id.ToString()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.LoginPassword));
        Assert.Equal(string.Empty, foreignLogin.Password);
    }

    /// <summary>
    /// A password change for an account the panel does not hold, or for a reference that is no account, is not found.
    /// </summary>
    [Fact]
    public async Task ChangePassword_UnknownAccount_IsNotFound()
    {
        var ghost = ProviderHarness.Ghost();

        var unknown = await Harness.Provider.ChangePasswordAsync(
            ChangePassword(ghost.Service.ProvisioningRef),
            CancellationToken.None);
        var missing = await Harness.Provider.ChangePasswordAsync(ChangePassword(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, missing.Outcome);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.LoginPassword));
    }

    /// <summary>
    /// A token the panel rejects is raised by every operation that reads or changes an account.
    /// </summary>
    [Fact]
    public async Task Operations_RejectedToken_Throw()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var server = ProviderHarness.Server(token: "wrong-token-0000");
        var service = ProviderHarness.Service(customer.Id.ToString());

        await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => Harness.Provider.SuspendAccountAsync(
                new PanelSuspendContext(server, service, "x"),
                CancellationToken.None));
        await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => Harness.Provider.TerminateAccountAsync(
                new PanelTerminateContext(server, service, "x"),
                CancellationToken.None));
        await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => Harness.Provider.ChangePackageAsync(
                new PanelChangePackageContext(server, service, new PanelPackage("business")),
                CancellationToken.None));
    }
}
