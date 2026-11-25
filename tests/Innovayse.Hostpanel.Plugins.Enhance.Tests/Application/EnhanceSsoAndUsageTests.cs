using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support;
using Innovayse.Hostpanel.Plugins.Enhance.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Application;

/// <summary>
/// The single sign on link, which only Enhance's own login link request issues, and the usage figures.
/// </summary>
public sealed class EnhanceSsoAndUsageTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds the sign in request of an account.
    /// </summary>
    /// <param name="customer">
    /// The customer the account is.
    /// </param>
    /// <returns>
    /// The context.
    /// </returns>
    private static PanelSsoContext Sso(FakeCustomer customer)
    {
        return new PanelSsoContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(customer.Id.ToString()),
            "203.0.113.9");
    }

    /// <summary>
    /// The link is the one the panel's own login link request returns for the owner of the account, an https address on
    /// the panel host, and the result prints it masked.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_ExistingAccount_IssuesThePanelsOwnLinkForTheOwner()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(FakeEnhancePanel.LoginLink, result.Url);
        var request = Assert.Single(Harness.Panel.Requests, call => call.Route == FakeRoute.LoginLink);
        Assert.Contains(customer.Members[0].Id.ToString(), request.Path, StringComparison.Ordinal);
        Assert.Equal(0, Harness.Panel.Count(FakeRoute.MembersList));
        Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, result.ToString(), StringComparison.Ordinal);
        Assert.All(Harness.Log.Lines, line => Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, line));
    }

    /// <summary>
    /// A target path is ignored: the panel's login link has no deep link, so the same link is issued and the same
    /// requests are sent as without one.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_WithTargetPath_IssuesTheSameLinkWithTheSameRequests()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var plain = await Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None);
        var plainRequests = Harness.Panel.Requests.Select(request => request.Path).ToList();
        Harness.Panel.Requests.Clear();

        var targeted = await Harness.Provider.CreateSsoLinkAsync(
            Sso(customer) with { TargetPath = "/websites" },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, targeted.Outcome);
        Assert.Equal(plain.Url, targeted.Url);
        Assert.Equal(plainRequests, Harness.Panel.Requests.Select(request => request.Path).ToList());
    }

    /// <summary>
    /// An account without an owner has nobody to sign in as, so the link is refused with the catch-all reason.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_AccountWithoutAnOwner_IsRefused()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.Member);

        var result = await Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A link that is not an https address on the panel is never handed on: it is a refusal for another reason, the log
    /// says the link was not handed on, and neither the log nor the result holds the link.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_LinkNotOnThePanel_IsRefusedAsOther()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        var unsafeLinks = new[]
        {
            "https://login.other.example/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "http://" + FakeEnhancePanel.Host + "/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "https://user:pass@" + FakeEnhancePanel.Host + "/otp",
            "https://" + FakeEnhancePanel.Host + ":8443/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "/login/otp?key=" + FakeEnhancePanel.OneTimeKey,
            "javascript:alert(1)",
        };

        foreach (var link in unsafeLinks)
        {
            Harness.Panel.LinkOverride = link;

            var result = await Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None);

            Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
            Assert.Equal(PanelRefusalReason.Other, result.Reason);
            Assert.Null(result.Url);
            Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, result.ToString(), StringComparison.Ordinal);
        }

        Assert.Contains(Harness.Log.Lines, message => message.Contains("not handed on", StringComparison.Ordinal));
        Assert.DoesNotContain(
            Harness.Log.Lines,
            message => message.Contains(FakeEnhancePanel.OneTimeKey, StringComparison.Ordinal));
    }

    /// <summary>
    /// A link answer that is not JSON is not an answer: the call throws, and the message repeats neither the
    /// body nor the key.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_AnswerIsNotJson_Throws()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.LinkBody = "<html>" + FakeEnhancePanel.OneTimeKey + "</html>";

        var failure = await Assert.ThrowsAsync<EnhanceProtocolException>(
            () => Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None));

        Assert.Equal(EnhanceFailureKind.MalformedAnswer, failure.Kind);
        Assert.DoesNotContain(FakeEnhancePanel.OneTimeKey, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A token that may not issue the link is an access refusal, and an account the panel does not hold is not found.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_ForbiddenAndUnknownAccount_AreRefusedAndNotFound()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.LoginLink] = HttpStatusCode.Forbidden;

        var denied = await Harness.Provider.CreateSsoLinkAsync(Sso(customer), CancellationToken.None);
        var ghost = ProviderHarness.Ghost();
        var unknown = await Harness.Provider.CreateSsoLinkAsync(
            new PanelSsoContext(ghost.Server, ghost.Service, null),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
    }

    /// <summary>
    /// The usage is the disk used and its quota, converted from megabytes, the traffic used this month and the traffic
    /// quota of the plan's transfer resource, converted from megabytes.
    /// </summary>
    [Fact]
    public async Task GetUsage_ExistingAccount_ReportsDiskAndTrafficInBytes()
    {
        var customer = Harness.Panel.AddCustomer("acme01");

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var usage = result.Usage;
        Assert.NotNull(usage);
        Assert.Equal(12L * 1024 * 1024, usage.DiskUsedBytes);
        Assert.Equal(500L * 1024 * 1024, usage.DiskLimitBytes);
        Assert.Equal(3_145_728L, usage.BandwidthUsedBytes);
        Assert.Equal(2000L * 1024 * 1024, usage.BandwidthLimitBytes);
        Assert.Equal(ProviderHarness.Now, usage.ReadAt);
    }

    /// <summary>
    /// A plan without a traffic quota reports no traffic limit and still reports the traffic used.
    /// </summary>
    [Fact]
    public async Task GetUsage_UnlimitedTraffic_HasNoTrafficLimit()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        customer.Subscriptions[0].TrafficLimitMegabytes = null;

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.BandwidthLimitBytes);
        Assert.Equal(3_145_728L, result.Usage.BandwidthUsedBytes);
    }

    /// <summary>
    /// A plan without a disk quota reports no quota.
    /// </summary>
    [Fact]
    public async Task GetUsage_UnlimitedDisk_HasNoDiskLimit()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        customer.Subscriptions[0].DiskLimitMegabytes = null;

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.DiskLimitBytes);
        Assert.Equal(12L * 1024 * 1024, result.Usage.DiskUsedBytes);
    }

    /// <summary>
    /// An account with no subscription reports no figures but still answers.
    /// </summary>
    [Fact]
    public async Task GetUsage_AccountWithoutASubscription_ReportsNoFigures()
    {
        var customer = Harness.Panel.AddCustomer("acme01", FakeParts.None);

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.DiskUsedBytes);
        Assert.Null(result.Usage.BandwidthUsedBytes);
    }

    /// <summary>
    /// A traffic figure the panel does not have is left out, while the disk figures are still reported.
    /// </summary>
    [Fact]
    public async Task GetUsage_TrafficNotFound_IsLeftOut()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.Bandwidth] = HttpStatusCode.NotFound;

        var result = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.BandwidthUsedBytes);
        Assert.NotNull(result.Usage.DiskUsedBytes);
    }

    /// <summary>
    /// A read the token may not make is an access refusal, and an account the panel does not hold is not found.
    /// </summary>
    [Fact]
    public async Task GetUsage_ForbiddenAndUnknownAccount_AreRefusedAndNotFound()
    {
        var customer = Harness.Panel.AddCustomer("acme01");
        Harness.Panel.Failures[FakeRoute.Bandwidth] = HttpStatusCode.Forbidden;

        var denied = await Harness.Provider.GetUsageAsync(ProviderHarness.Account(customer), CancellationToken.None);
        var unknown = await Harness.Provider.GetUsageAsync(ProviderHarness.Ghost(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
    }
}
