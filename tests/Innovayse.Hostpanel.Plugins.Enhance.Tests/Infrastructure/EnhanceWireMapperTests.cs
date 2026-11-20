using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Infrastructure;

/// <summary>
/// The panel's JSON shapes read into the plugin's own types.
/// </summary>
public sealed class EnhanceWireMapperTests
{
    /// <summary>
    /// The identifier the tests use.
    /// </summary>
    private static readonly Guid Sample = Guid.Parse("0b6f2c1a-4d3e-4f58-9a21-7c5e8d9b3a10");

    /// <summary>
    /// Builds an organisation as the panel writes it.
    /// </summary>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <param name="suspendedBy">
    /// The member who suspended it, or <see langword="null"/>.
    /// </param>
    /// <param name="ownerId">
    /// The identifier of the membership that owns the organisation, or <see langword="null"/> for none.
    /// </param>
    /// <param name="ownerLoginId">
    /// The identifier of the login behind the owning membership, or <see langword="null"/> for none.
    /// </param>
    /// <returns>
    /// The organisation.
    /// </returns>
    private static EnhanceOrgWire Org(
        string status,
        Guid? suspendedBy = null,
        Guid? ownerId = null,
        Guid? ownerLoginId = null)
    {
        return new EnhanceOrgWire
        {
            Id = Sample,
            Name = "acme01",
            Status = status,
            SuspendedBy = suspendedBy,
            OwnerId = ownerId,
            OwnerLoginId = ownerLoginId,
        };
    }

    /// <summary>
    /// Builds a website as the panel writes it.
    /// </summary>
    /// <param name="domain">
    /// The primary domain.
    /// </param>
    /// <param name="status">
    /// The status.
    /// </param>
    /// <returns>
    /// The website.
    /// </returns>
    private static EnhanceWebsiteWire Website(EnhanceWebsiteDomainWire domain, string status)
    {
        return new EnhanceWebsiteWire { Id = Sample, Domain = domain, Status = status };
    }

    /// <summary>
    /// An active organisation is a customer that is not suspended.
    /// </summary>
    [Fact]
    public void ToCustomer_ActiveOrganisation_IsNotSuspended()
    {
        var customer = EnhanceWireMapper.ToCustomer(Org("active"));

        Assert.NotNull(customer);
        Assert.Equal("acme01", customer.Name);
        Assert.Equal(Sample, customer.Id);
        Assert.False(customer.IsSuspended);
    }

    /// <summary>
    /// An organisation is suspended when the panel says so by status or by naming who suspended it.
    /// </summary>
    [Fact]
    public void ToCustomer_SuspendedByStatusOrBySuspender_IsSuspended()
    {
        var byStatus = EnhanceWireMapper.ToCustomer(Org("suspended"));
        var bySuspender = EnhanceWireMapper.ToCustomer(Org("active", Guid.NewGuid()));

        Assert.NotNull(byStatus);
        Assert.NotNull(bySuspender);
        Assert.True(byStatus.IsSuspended);
        Assert.True(bySuspender.IsSuspended);
    }

    /// <summary>
    /// A deleted organisation maps to nothing, and a status the API does not define is an error, not a guess.
    /// </summary>
    [Fact]
    public void ToCustomer_DeletedAndUnknownStatus_AreNothingAndAnError()
    {
        Assert.Null(EnhanceWireMapper.ToCustomer(Org("deleted")));
        Assert.Throws<EnhanceProtocolException>(() => EnhanceWireMapper.ToCustomer(Org("archived")));
        Assert.Throws<EnhanceProtocolException>(() => EnhanceWireMapper.ToCustomer(Org("Active")));
    }

    /// <summary>
    /// The owner the panel records on an organisation is kept on the customer, and an organisation without one has
    /// none.
    /// </summary>
    [Fact]
    public void ToCustomer_RecordedOwner_IsKeptAndMissingOwnerIsNull()
    {
        var owner = Guid.NewGuid();

        var owned = EnhanceWireMapper.ToCustomer(Org("active", ownerId: owner));
        var unowned = EnhanceWireMapper.ToCustomer(Org("active"));

        Assert.NotNull(owned);
        Assert.NotNull(unowned);
        Assert.Equal(owner, owned.OwnerId);
        Assert.Null(unowned.OwnerId);
    }

    /// <summary>
    /// The login behind the owning membership is kept on the customer, and an organisation without one has none.
    /// </summary>
    [Fact]
    public void ToCustomer_RecordedOwnerLogin_IsKeptAndMissingOwnerLoginIsNull()
    {
        var login = Guid.NewGuid();

        var owned = EnhanceWireMapper.ToCustomer(Org("active", ownerId: Guid.NewGuid(), ownerLoginId: login));
        var unowned = EnhanceWireMapper.ToCustomer(Org("active"));

        Assert.NotNull(owned);
        Assert.NotNull(unowned);
        Assert.Equal(login, owned.OwnerLoginId);
        Assert.Null(unowned.OwnerLoginId);
    }

    /// <summary>
    /// A subscription reads its traffic quota from the transfer resource, in megabytes, and has none when the resource
    /// is missing or unlimited.
    /// </summary>
    [Fact]
    public void ToSubscription_TransferResource_BecomesTheTrafficLimit()
    {
        var limited = new EnhanceSubscriptionWire
        {
            Id = 5,
            PlanName = "business",
            Status = "active",
            Resources = [new EnhanceResourceWire { Name = "transfer", Total = 2000, Usage = 3 }],
        };
        var unlimited = limited with { Resources = [new EnhanceResourceWire { Name = "transfer", Usage = 3 }] };
        var absent = limited with { Resources = [] };

        Assert.Equal(2000L * 1024 * 1024, EnhanceWireMapper.ToSubscription(limited)?.TrafficLimitBytes);
        Assert.Null(EnhanceWireMapper.ToSubscription(unlimited)?.TrafficLimitBytes);
        Assert.Null(EnhanceWireMapper.ToSubscription(absent)?.TrafficLimitBytes);
    }

    /// <summary>
    /// A member keeps the identifier of its membership and of the login behind it.
    /// </summary>
    [Fact]
    public void ToMember_KeepsTheMembershipAndTheLogin()
    {
        var login = Guid.NewGuid();

        var member = EnhanceWireMapper.ToMember(new EnhanceMemberWire { Id = Sample, LoginId = login });

        Assert.Equal(Sample, member.Id);
        Assert.Equal(login, member.LoginId);
    }

    /// <summary>
    /// A subscription reads its disk figures from the disk space resource, in megabytes, and leaves out the others.
    /// </summary>
    [Fact]
    public void ToSubscription_DiskSpaceResource_BecomesBytes()
    {
        var wire = new EnhanceSubscriptionWire
        {
            Id = 5,
            PlanName = "business",
            Status = "active",
            Resources =
            [
                new EnhanceResourceWire { Name = "websites", Total = 10, Usage = 1 },
                new EnhanceResourceWire { Name = "diskspace", Total = 500, Usage = 12 },
            ],
        };

        var subscription = EnhanceWireMapper.ToSubscription(wire);

        Assert.NotNull(subscription);
        Assert.Equal(12L * 1024 * 1024, subscription.DiskUsedBytes);
        Assert.Equal(500L * 1024 * 1024, subscription.DiskLimitBytes);
        Assert.Equal("business", subscription.PlanName);
    }

    /// <summary>
    /// A subscription without a disk resource, or with an unlimited one, has no disk figure or no disk limit.
    /// </summary>
    [Fact]
    public void ToSubscription_NoDiskResourceOrNoTotal_HasNoFigure()
    {
        var without = new EnhanceSubscriptionWire
        {
            Id = 5,
            PlanName = "business",
            Status = "active",
            Resources = [],
        };
        var unlimited = new EnhanceSubscriptionWire
        {
            Id = 6,
            PlanName = "business",
            Status = "active",
            Resources = [new EnhanceResourceWire { Name = "diskspace", Usage = 7 }],
        };

        var none = EnhanceWireMapper.ToSubscription(without);
        var open = EnhanceWireMapper.ToSubscription(unlimited);

        Assert.NotNull(none);
        Assert.NotNull(open);
        Assert.Null(none.DiskUsedBytes);
        Assert.Null(none.DiskLimitBytes);
        Assert.Equal(7L * 1024 * 1024, open.DiskUsedBytes);
        Assert.Null(open.DiskLimitBytes);
    }

    /// <summary>
    /// A deleted subscription maps to nothing.
    /// </summary>
    [Fact]
    public void ToSubscription_DeletedSubscription_IsNothing()
    {
        var wire = new EnhanceSubscriptionWire
        {
            Id = 5,
            PlanName = "business",
            Status = "deleted",
            Resources = [],
        };

        Assert.Null(EnhanceWireMapper.ToSubscription(wire));
    }

    /// <summary>
    /// A website carries its primary domain, a disabled one is still a website and a deleted one is nothing.
    /// </summary>
    [Fact]
    public void ToWebsite_ActiveDisabledAndDeleted_AreWebsitesAndNothing()
    {
        var domain = new EnhanceWebsiteDomainWire { Domain = "example.test" };

        var active = EnhanceWireMapper.ToWebsite(Website(domain, "active"));
        var disabled = EnhanceWireMapper.ToWebsite(Website(domain, "disabled"));
        var deleted = EnhanceWireMapper.ToWebsite(Website(domain, "deleted"));

        Assert.NotNull(active);
        Assert.Equal("example.test", active.Domain);
        Assert.NotNull(disabled);
        Assert.Null(deleted);
    }

    /// <summary>
    /// A plan keeps its identifier and name.
    /// </summary>
    [Fact]
    public void ToPlan_KeepsTheIdentifierAndTheName()
    {
        var plan = EnhanceWireMapper.ToPlan(new EnhancePlanWire { Id = 2, Name = "business" });

        Assert.Equal(2, plan.Id);
        Assert.Equal("business", plan.Name);
    }
}
