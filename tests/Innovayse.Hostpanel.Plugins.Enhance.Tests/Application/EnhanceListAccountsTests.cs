using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The account listing the host reconciles its services against: complete, free of repeats, and not upset by accounts
/// that come and go while it is read.
/// </summary>
public sealed class EnhanceListAccountsTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Adds customers whose identifiers sort in the order they are added.
    /// </summary>
    /// <param name="count">
    /// How many customers to add.
    /// </param>
    private void AddOrdered(int count)
    {
        for (var index = 1; index <= count; index++)
        {
            var customer = Harness.Panel.AddCustomer($"user{index:000}");
            customer.Id = OrderedId(index);
        }
    }

    /// <summary>
    /// Builds the identifier of the customer at a position of the order.
    /// </summary>
    /// <param name="index">
    /// The position, from 1.
    /// </param>
    /// <returns>
    /// The identifier.
    /// </returns>
    private static Guid OrderedId(int index)
    {
        return Guid.Parse($"00000000-0000-0000-0000-{index:000000000000}");
    }

    /// <summary>
    /// Reads one page of the listing.
    /// </summary>
    /// <param name="cursor">
    /// The cursor of the page, or <see langword="null"/> for the first.
    /// </param>
    /// <returns>
    /// The page.
    /// </returns>
    private Task<PanelAccountListResult> Page(string? cursor)
    {
        return Harness.Provider.ListAccountsAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), cursor),
            CancellationToken.None);
    }

    /// <summary>
    /// An account is listed with its reference, domain, plan, state and the panel's login address, and a suspended one
    /// is reported as suspended.
    /// </summary>
    [Fact]
    public async Task ListAccounts_ExistingAccounts_AreReportedWithTheirDetails()
    {
        var active = Harness.Panel.AddCustomer("acme01", plan: "starter", domain: "example.test");
        var suspended = Harness.Panel.AddCustomer(
            "shop02",
            plan: "business",
            domain: "shop.example.test",
            suspended: true);

        var result = await Page(null);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.NextCursor);
        var first = Assert.Single(result.Accounts, account => account.ProvisioningRef == active.Id.ToString());
        var second = Assert.Single(result.Accounts, account => account.ProvisioningRef == suspended.Id.ToString());
        Assert.Equal(
            new PanelAccount(
                active.Id.ToString(),
                "example.test",
                PanelAccountStatus.Active,
                "starter",
                "https://enhance.example.test/"),
            first);
        Assert.Equal(PanelAccountStatus.Suspended, second.Status);
        Assert.Equal("business", second.PackageName);
        Assert.Equal("shop.example.test", second.Domain);
    }

    /// <summary>
    /// An account whose create stopped before the subscription and the website is listed without a domain and a plan.
    /// </summary>
    [Fact]
    public async Task ListAccounts_AccountWithoutWebsiteOrSubscription_HasNoDomainOrPackage()
    {
        Harness.Panel.AddCustomer("acme01", FakeParts.None);

        var result = await Page(null);

        var account = Assert.Single(result.Accounts);
        Assert.Null(account.Domain);
        Assert.Null(account.PackageName);
    }

    /// <summary>
    /// Customers the panel has marked deleted are not accounts.
    /// </summary>
    [Fact]
    public async Task ListAccounts_DeletedCustomers_AreLeftOut()
    {
        Harness.Panel.AddCustomer("acme01");
        Harness.Panel.AddCustomer("gone02").Deleted = true;

        var result = await Page(null);

        Assert.Single(result.Accounts);
    }

    /// <summary>
    /// A panel with no customers answers an empty last page.
    /// </summary>
    [Fact]
    public async Task ListAccounts_EmptyPanel_IsAnEmptyLastPage()
    {
        var result = await Page(null);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Accounts);
        Assert.Null(result.NextCursor);
    }

    /// <summary>
    /// Following the cursors returns every account exactly once, in pages of the page size.
    /// </summary>
    [Fact]
    public async Task ListAccounts_FollowingTheCursors_ReturnsEveryAccountOnce()
    {
        AddOrdered(60);

        var accounts = await ProvisioningContract.AssertListAccountsIsCompleteAsync(
            Harness.Provider,
            ProviderHarness.Server(),
            5,
            CancellationToken.None);

        Assert.Equal(60, accounts.Count);
        Assert.Equal(60, accounts.Select(account => account.ProvisioningRef).Distinct().Count());
        Assert.Equal(3, Harness.Panel.Count(FakeRoute.CustomersList));
    }

    /// <summary>
    /// A listing longer than one request of the panel is read page after page, so no customer is missed.
    /// </summary>
    [Fact]
    public async Task ListAccounts_MoreCustomersThanOneRequestReturns_ReadsEveryRequest()
    {
        AddOrdered(250);

        var first = await Page(null);

        Assert.Equal(EnhanceLimits.AccountsPerPage, first.Accounts.Count);
        Assert.Equal(3, Harness.Panel.Count(FakeRoute.CustomersList));
        Assert.NotNull(first.NextCursor);
    }

    /// <summary>
    /// Accounts that are created and removed between two pages do not make the listing repeat or skip an account that
    /// stays.
    /// </summary>
    [Fact]
    public async Task ListAccounts_AccountsComeAndGoBetweenPages_StaysCompleteAndFreeOfRepeats()
    {
        AddOrdered(30);
        var first = await Page(null);
        Harness.Panel.Customers.RemoveAll(customer => customer.Id == OrderedId(3));
        Harness.Panel.AddCustomer("late50").Id = OrderedId(50);

        var second = await Page(first.NextCursor);

        var seen = first.Accounts.Concat(second.Accounts).Select(account => account.ProvisioningRef).ToList();
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Contains(OrderedId(50).ToString(), seen);
        var expected = Enumerable.Range(1, 30)
            .Select(OrderedId)
            .Append(OrderedId(50))
            .Select(id => id.ToString())
            .Order()
            .ToList();
        Assert.Equal(expected, seen.Order().ToList());
        Assert.Null(second.NextCursor);
    }

    /// <summary>
    /// An account that is removed after the listing but before it is read is skipped, and the others are still listed.
    /// </summary>
    [Fact]
    public async Task ListAccounts_AccountThatVanishedWhileRead_IsSkipped()
    {
        Harness.Panel.AddCustomer("acme01");
        Harness.Panel.AddCustomer("shop02");
        Harness.Panel.VanishOnWebsitesList.Add("shop02");

        var result = await Page(null);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var account = Assert.Single(result.Accounts);
        Assert.Equal(Harness.Panel.Find("acme01")?.Id.ToString(), account.ProvisioningRef);
    }

    /// <summary>
    /// A listing the token may not read, and a detail read it may not make, are access refusals.
    /// </summary>
    [Fact]
    public async Task ListAccounts_ForbiddenReads_AreRefused()
    {
        Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.CustomersList] = HttpStatusCode.Forbidden;
        var listing = await Page(null);
        Harness.Panel.Failures.Clear();
        Harness.Panel.Failures[FakeRoute.WebsitesList] = HttpStatusCode.Forbidden;

        var detail = await Page(null);

        Assert.Equal(PanelOperationOutcome.Refused, listing.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, listing.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, detail.Reason);
        Assert.Empty(detail.Accounts);
    }

    /// <summary>
    /// A busy panel is not an answer: the listing throws so the host retries.
    /// </summary>
    [Fact]
    public async Task ListAccounts_BusyPanel_Throws()
    {
        Harness.Panel.Failures[FakeRoute.CustomersList] = HttpStatusCode.ServiceUnavailable;

        await Assert.ThrowsAsync<EnhanceProtocolException>(() => Page(null));
    }

    /// <summary>
    /// A reseller listing is refused without a request, and a user level or no level lists the customers as before.
    /// </summary>
    [Fact]
    public async Task ListAccounts_ResellerLevel_IsRefusedWithoutARequest()
    {
        Harness.Panel.AddCustomer("acme01");
        var context = new PanelListAccountsContext(ProviderHarness.Server(), null);

        var reseller = await Harness.Provider.ListAccountsAsync(
            context with { Level = PanelAccountLevel.Reseller },
            CancellationToken.None);
        var requestsAfterReseller = Harness.Panel.Requests.Count;
        var user = await Harness.Provider.ListAccountsAsync(
            context with { Level = PanelAccountLevel.User },
            CancellationToken.None);
        var none = await Harness.Provider.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, reseller.Outcome);
        Assert.Equal(PanelRefusalReason.Other, reseller.Reason);
        Assert.Equal(0, requestsAfterReseller);
        Assert.Single(user.Accounts);
        Assert.Single(none.Accounts);
    }
}
