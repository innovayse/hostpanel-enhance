using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The create of an account: what is made, how a repeat and a half finished create are finished, and what is refused
/// before any request.
/// </summary>
public sealed class EnhanceCreateAccountTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A new account is a customer with an owner, a subscription to the plan and a website, and the answer carries the
    /// customer's identifier as the reference and the panel's login address.
    /// </summary>
    [Fact]
    public async Task Create_NewAccount_MakesCustomerOwnerSubscriptionAndWebsite()
    {
        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        var customer = Assert.Single(Harness.Panel.Customers);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(customer.Id.ToString(), result.ProvisioningRef);
        Assert.Equal("https://enhance.example.test/", result.ControlPanelUrl);
        Assert.Null(result.ExistingDomain);
        Assert.Equal("acme01", customer.Name);
        var member = Assert.Single(customer.Members);
        Assert.Equal(new[] { "Owner" }, member.Roles);
        var login = Assert.Single(Harness.Panel.Logins);
        Assert.Equal(login.Id, member.LoginId);
        Assert.Equal(ProviderHarness.SampleEmail, login.Email);
        Assert.Equal(ProviderHarness.SamplePassword, login.Password);
        Assert.Equal("starter", Assert.Single(customer.Subscriptions).PlanName);
        Assert.Equal("example.test", Assert.Single(customer.Websites).Domain);
    }

    /// <summary>
    /// A client without a name gets the e-mail address as the name of the login, because the panel requires one.
    /// </summary>
    [Fact]
    public async Task Create_ClientWithoutName_UsesTheAddressAsTheLoginName()
    {
        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(clientName: null), CancellationToken.None);

        var login = Assert.Single(Harness.Panel.Requests, request => request.Route == FakeRoute.LoginCreate);
        Assert.Contains("\"name\":\"" + ProviderHarness.SampleEmail + "\"", login.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The password and the other inputs travel in the request body and never in an address.
    /// </summary>
    [Fact]
    public async Task Create_NewAccount_SendsTheSecretsInBodiesOnly()
    {
        await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.All(
            Harness.Panel.Requests,
            request =>
            {
                Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Path, StringComparison.Ordinal);
                Assert.DoesNotContain(ProviderHarness.SamplePassword, string.Join('&', request.Query.Values));
                Assert.DoesNotContain(FakeEnhancePanel.Token, request.Path, StringComparison.Ordinal);
                Assert.DoesNotContain(FakeEnhancePanel.Token, string.Join('&', request.Query.Values));
            });
        var login = Assert.Single(Harness.Panel.Requests, request => request.Route == FakeRoute.LoginCreate);
        Assert.Contains(ProviderHarness.SamplePassword, login.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A repeat of a finished create answers that the account exists, with the same reference and the account's domain,
    /// and changes nothing.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_AnswersAlreadyAppliedWithTheSameReferenceAndDomain()
    {
        var first = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);
        var membersListed = Harness.Panel.Count(FakeRoute.MembersList);
        var second = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(first.ProvisioningRef, second.ProvisioningRef);
        Assert.Equal("example.test", second.ExistingDomain);
        Assert.Single(Harness.Panel.Customers);
        Assert.Single(Harness.Panel.Logins);
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.CustomerCreate));
        Assert.Equal(1, Harness.Panel.Count(FakeRoute.WebsiteCreate));
        Assert.Equal(membersListed, Harness.Panel.Count(FakeRoute.MembersList));
    }

    /// <summary>
    /// A create that stopped after the customer is finished, whatever step it stopped at, without a second customer.
    /// </summary>
    [Fact]
    public async Task Create_HalfFinishedAtEveryStep_IsFinishedWithoutRepeatingTheStepsDone()
    {
        var stoppedAfter = new[]
        {
            FakeParts.None,
            FakeParts.Member,
            FakeParts.Member | FakeParts.Owner,
            FakeParts.Member | FakeParts.Owner | FakeParts.Subscription,
        };

        foreach (var parts in stoppedAfter)
        {
            var harness = new ProviderHarness();
            var customer = harness.Panel.AddCustomer("acme01", parts);
            var context = ProviderHarness.Create(email: FakeEnhancePanel.LoginEmailOf("acme01"));

            var result = await harness.Provider.CreateAccountAsync(context, CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
            Assert.Equal(customer.Id.ToString(), result.ProvisioningRef);
            Assert.Equal("example.test", result.ExistingDomain);
            Assert.Single(harness.Panel.Customers);
            Assert.Equal(new[] { "Owner" }, Assert.Single(customer.Members).Roles);
            Assert.Single(customer.Subscriptions);
            Assert.Single(customer.Websites);
            Assert.Single(harness.Panel.Logins);
        }
    }

    /// <summary>
    /// A customer that has a member but no owner is finished with the member of the client's login, found by the login,
    /// and never with whichever member happens to be listed first: the other member keeps its role.
    /// </summary>
    [Fact]
    public async Task Create_ExistingMemberOfAnotherLogin_IsNotMadeTheOwnerByGuess()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.Member);
        var bystander = Assert.Single(customer.Members);

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(new[] { "SuperAdmin" }, bystander.Roles);
        var owner = Assert.Single(customer.Members, member => member.Roles.Contains("Owner"));
        Assert.NotEqual(bystander.Id, owner.Id);
        var ownerLogin = Assert.Single(Harness.Panel.Logins, login => login.Id == owner.LoginId);
        Assert.Equal(ProviderHarness.SampleEmail, ownerLogin.Email);
    }

    /// <summary>
    /// A login an earlier attempt made before it stopped is found among the customer's logins and reused, instead of
    /// the create being refused because the address is taken.
    /// </summary>
    [Fact]
    public async Task Create_LoginMadeButNeverMadeAMember_ReusesTheLogin()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.None);
        var login = Harness.Panel.AddLogin(customer, ProviderHarness.SampleEmail);

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Single(Harness.Panel.Logins);
        Assert.Equal(login.Id, Assert.Single(customer.Members).LoginId);
        Assert.Equal(new[] { "Owner" }, Assert.Single(customer.Members).Roles);
    }

    /// <summary>
    /// A repeat of a finished create is answered even when the plan has since left the panel's list: the plan is only
    /// read when it is needed.
    /// </summary>
    [Fact]
    public async Task Create_FinishedAccountWhosePlanLeftTheList_IsStillAlreadyApplied()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Plans.Clear();

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(customer.Id.ToString(), result.ProvisioningRef);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.PlansList));
    }

    /// <summary>
    /// A package the panel does not offer is refused before anything is made, so nothing needs to be undone.
    /// </summary>
    [Fact]
    public async Task Create_UnknownPlanForANewAccount_IsRefusedBeforeAnythingIsMade()
    {
        var result = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create(package: "platinum"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Panel.Customers);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.CustomerCreate));
    }

    /// <summary>
    /// A create that finishes an account an earlier attempt made and finds the plan gone refuses, but does not remove
    /// the customer: this call did not make it.
    /// </summary>
    [Fact]
    public async Task Create_UnknownPlanForAnExistingAccount_IsRefusedAndTheAccountStays()
    {
        Harness.Panel.AddCustomer("acme01", FakeParts.Member | FakeParts.Owner);

        var result = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create(package: "platinum"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Single(Harness.Panel.Customers);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.CustomerDelete));
    }

    /// <summary>
    /// Every input the panel would misread is refused before any request, with the reason that fits it, including the
    /// control characters, lone surrogates and non characters that the text rule names.
    /// </summary>
    [Fact]
    public async Task Create_UnsendableInput_IsRefusedBeforeAnyRequestWithTheMatchingReason()
    {
        var cases = new (PanelCreateAccountContext Context, PanelRefusalReason Reason)[]
        {
            (ProviderHarness.Create(username: "acme\n01"), PanelRefusalReason.UsernameInvalid),
            (ProviderHarness.Create(username: "acme￾"), PanelRefusalReason.UsernameInvalid),
            (ProviderHarness.Create(username: string.Empty), PanelRefusalReason.UsernameInvalid),
            (ProviderHarness.Create(domain: "exa\nmple.test"), PanelRefusalReason.DomainInvalid),
            (ProviderHarness.Create(domain: "example"), PanelRefusalReason.DomainInvalid),
            (ProviderHarness.Create(domain: "exa\uD800mple.test"), PanelRefusalReason.DomainInvalid),
            (ProviderHarness.Create(password: "pass\u0000word"), PanelRefusalReason.PasswordRejected),
            (ProviderHarness.Create(password: "pass\uDC00word"), PanelRefusalReason.PasswordRejected),
            (ProviderHarness.Create(password: "pass￿word"), PanelRefusalReason.PasswordRejected),
            (ProviderHarness.Create(password: "   "), PanelRefusalReason.PasswordRejected),
            (ProviderHarness.Create(email: null), PanelRefusalReason.Other),
            (ProviderHarness.Create(email: "not an address"), PanelRefusalReason.Other),
            (ProviderHarness.Create(email: "owner@exam￾ple.test"), PanelRefusalReason.Other),
            (ProviderHarness.Create(package: "star\u0007ter"), PanelRefusalReason.PackageUnknown),
            (ProviderHarness.Create(package: "star\uD800ter"), PanelRefusalReason.PackageUnknown),
            (ProviderHarness.Create(package: string.Empty), PanelRefusalReason.PackageUnknown),
            (ProviderHarness.Create(clientName: "Sam\nple"), PanelRefusalReason.Other),
            (ProviderHarness.Create(clientName: "Sam￿ple"), PanelRefusalReason.Other),
        };

        foreach (var (context, reason) in cases)
        {
            var result = await Harness.Provider.CreateAccountAsync(context, CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
            Assert.Equal(reason, result.Reason);
        }

        Assert.Empty(Harness.Panel.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }

    /// <summary>
    /// A password the panel's policy rejects is refused as such, and the customer this call made is removed again, so
    /// no half account is left.
    /// </summary>
    [Fact]
    public async Task Create_PasswordRejectedByThePanel_IsRefusedAndTheNewCustomerIsRemoved()
    {
        var result = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create(password: FakeEnhancePanel.WeakPassword),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(Harness.Panel.Customers);
        var removal = Assert.Single(Harness.Panel.Requests, request => request.Route == FakeRoute.CustomerDelete);
        Assert.Equal("true", removal.Query["force"]);
    }

    /// <summary>
    /// An address that already has a login elsewhere is refused with the catch-all reason, and the new customer is
    /// removed again.
    /// </summary>
    [Fact]
    public async Task Create_AddressTakenByAnotherLogin_IsRefusedAndTheNewCustomerIsRemoved()
    {
        var other = Harness.Panel.AddCustomer("other01", FakeParts.None);
        Harness.Panel.AddLogin(other, ProviderHarness.SampleEmail);

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Null(Harness.Panel.Find("acme01"));
        Assert.NotNull(Harness.Panel.Find("other01"));
    }

    /// <summary>
    /// A domain the panel already hosts is refused as an invalid domain, and the new customer is removed again.
    /// </summary>
    [Fact]
    public async Task Create_DomainAlreadyHosted_IsRefusedAsTheDomainAndTheNewCustomerIsRemoved()
    {
        Harness.Panel.AddCustomer("other01", domain: "example.test");

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Null(Harness.Panel.Find("acme01"));
        Assert.Single(Harness.Panel.Customers);
    }

    /// <summary>
    /// A create that is refused, whose rollback is refused too, is not answered: what the panel holds is unknown, so
    /// the host is told to retry.
    /// </summary>
    [Fact]
    public async Task Create_RollbackRefused_Throws()
    {
        Harness.Panel.AddCustomer("other01", domain: "example.test");
        Harness.Panel.Failures[FakeRoute.CustomerDelete] = HttpStatusCode.Forbidden;

        await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>
    /// A token that is valid but not allowed to create customers is an access refusal.
    /// </summary>
    [Fact]
    public async Task Create_TokenWithoutPermission_IsRefusedAsAccessDenied()
    {
        Harness.Panel.Failures[FakeRoute.CustomerCreate] = HttpStatusCode.Forbidden;

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A token the panel does not accept is a wrong server setting: it is raised, never answered as a refusal.
    /// </summary>
    [Fact]
    public async Task Create_RejectedToken_Throws()
    {
        var context = ProviderHarness.Create() with { Server = ProviderHarness.Server(token: "wrong-token-0000") };

        await Assert.ThrowsAsync<EnhanceAccessRejectedException>(
            () => Harness.Provider.CreateAccountAsync(context, CancellationToken.None));
    }

    /// <summary>
    /// A create whose answer is lost is not answered: it throws, and the retry finds the customer and finishes the
    /// account without making a second one.
    /// </summary>
    [Fact]
    public async Task Create_AnswerLost_ThrowsAndTheRetryFinishesTheAccount()
    {
        Harness.Panel.AppliedButAnswered[FakeRoute.CustomerCreate] = HttpStatusCode.ServiceUnavailable;

        await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None));
        Harness.Panel.AppliedButAnswered.Clear();
        var retry = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Single(Harness.Panel.Customers);
        Assert.Single(Harness.Panel.Customers[0].Websites);
    }

    /// <summary>
    /// A create that the panel carries out and answers as a conflict is taken as what it is: the customer is there, and
    /// the account is finished from it.
    /// </summary>
    [Fact]
    public async Task Create_ConflictAfterTheCustomerWasMade_AdoptsTheCustomer()
    {
        Harness.Panel.AppliedButAnswered[FakeRoute.CustomerCreate] = HttpStatusCode.Conflict;

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Single(Harness.Panel.Customers);
        Assert.Single(Harness.Panel.Customers[0].Websites);
    }

    /// <summary>
    /// A conflict over a name the plugin cannot find is a refusal with the catch-all reason.
    /// </summary>
    [Fact]
    public async Task Create_ConflictOverANameThatCannotBeFound_IsRefused()
    {
        Harness.Panel.Failures[FakeRoute.CustomerCreate] = HttpStatusCode.Conflict;

        var result = await Harness.Provider.CreateAccountAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Customers);
    }

    /// <summary>
    /// A reseller create is refused as <c>Other</c> without a request and makes no customer, while a user level and no
    /// level create the ordinary account.
    /// </summary>
    [Fact]
    public async Task Create_ResellerLevel_IsRefusedAndMakesNothing()
    {
        var reseller = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create() with { Level = PanelAccountLevel.Reseller },
            CancellationToken.None);
        var requestsAfterReseller = Harness.Panel.Requests.Count;
        var user = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create("acme02", domain: "second.test", email: "second@example.test")
                with { Level = PanelAccountLevel.User },
            CancellationToken.None);
        var none = await Harness.Provider.CreateAccountAsync(
            ProviderHarness.Create("acme03", domain: "third.test", email: "third@example.test"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, reseller.Outcome);
        Assert.Equal(PanelRefusalReason.Other, reseller.Reason);
        Assert.Equal(0, requestsAfterReseller);
        Assert.Equal(PanelOperationOutcome.Succeeded, user.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, none.Outcome);
        Assert.Equal(2, Harness.Panel.Customers.Count);
    }
}
