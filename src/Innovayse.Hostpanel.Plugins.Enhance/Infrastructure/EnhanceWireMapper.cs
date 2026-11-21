using Innovayse.Hostpanel.Plugins.Enhance.Domain;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Enhance.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Enhance.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Enhance.Infrastructure;

/// <summary>
/// Turns the panel's JSON shapes into the plugin's own types, in the one place the shapes are known. An object the
/// panel has marked deleted maps to <see langword="null"/>: for the plugin it is gone.
/// </summary>
internal static class EnhanceWireMapper
{
    /// <summary>
    /// Maps an organisation to a customer.
    /// </summary>
    /// <param name="wire">
    /// The organisation.
    /// </param>
    /// <returns>
    /// The customer, or <see langword="null"/> when the panel has marked it deleted.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The status is not one the panel's API defines.
    /// </exception>
    public static EnhanceCustomer? ToCustomer(EnhanceOrgWire wire)
    {
        if (IsDeleted(wire.Status))
        {
            return null;
        }

        var suspended = wire.Status == EnhanceWireNames.StatusSuspended || wire.SuspendedBy is not null;
        return new EnhanceCustomer(wire.Id, wire.Name, suspended, wire.OwnerId, wire.OwnerLoginId);
    }

    /// <summary>
    /// Maps a membership to a member.
    /// </summary>
    /// <param name="wire">
    /// The membership.
    /// </param>
    /// <returns>
    /// The member.
    /// </returns>
    public static EnhanceMember ToMember(EnhanceMemberWire wire)
    {
        return new EnhanceMember(wire.Id, wire.LoginId);
    }

    /// <summary>
    /// Maps a login.
    /// </summary>
    /// <param name="wire">
    /// The login.
    /// </param>
    /// <returns>
    /// The login.
    /// </returns>
    public static EnhanceLogin ToLogin(EnhanceLoginWire wire)
    {
        return new EnhanceLogin(wire.Id, wire.Email);
    }

    /// <summary>
    /// Maps a plan.
    /// </summary>
    /// <param name="wire">
    /// The plan.
    /// </param>
    /// <returns>
    /// The plan.
    /// </returns>
    public static EnhancePlan ToPlan(EnhancePlanWire wire)
    {
        return new EnhancePlan(wire.Id, wire.Name);
    }

    /// <summary>
    /// Maps a subscription, reading its disk figures from the disk space resource and its traffic quota from the
    /// transfer resource. The API description gives no unit for the transfer resource, so it is read as megabytes like
    /// the disk space resource, an assumption the README lists for a live panel.
    /// </summary>
    /// <param name="wire">
    /// The subscription.
    /// </param>
    /// <returns>
    /// The subscription, or <see langword="null"/> when the panel has marked it deleted.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The status is not one the panel's API defines.
    /// </exception>
    public static EnhanceSubscription? ToSubscription(EnhanceSubscriptionWire wire)
    {
        if (IsDeleted(wire.Status))
        {
            return null;
        }

        var disk = wire.Resources.FirstOrDefault(
            resource => string.Equals(resource.Name, EnhanceWireNames.ResourceDiskSpace, StringComparison.Ordinal));
        var transfer = wire.Resources.FirstOrDefault(
            resource => string.Equals(resource.Name, EnhanceWireNames.ResourceTransfer, StringComparison.Ordinal));
        return new EnhanceSubscription(
            wire.Id,
            wire.PlanName,
            EnhanceMegabytes.ToBytes(disk?.Usage),
            EnhanceMegabytes.ToBytes(disk?.Total),
            EnhanceMegabytes.ToBytes(transfer?.Total));
    }

    /// <summary>
    /// Maps a website.
    /// </summary>
    /// <param name="wire">
    /// The website.
    /// </param>
    /// <returns>
    /// The website, or <see langword="null"/> when the panel has marked it deleted.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The status is not one the panel's API defines.
    /// </exception>
    public static EnhanceWebsite? ToWebsite(EnhanceWebsiteWire wire)
    {
        return IsDeleted(wire.Status) ? null : new EnhanceWebsite(wire.Id, wire.Domain.Domain);
    }

    /// <summary>
    /// Tells whether the panel has marked an object deleted.
    /// </summary>
    /// <param name="status">
    /// The status the panel wrote.
    /// </param>
    /// <returns>
    /// <see langword="true"/> for <c>deleted</c>, <see langword="false"/> for the statuses of an object in use.
    /// </returns>
    /// <exception cref="EnhanceProtocolException">
    /// The status is none of those the API defines, so the plugin cannot tell whether the object exists.
    /// </exception>
    private static bool IsDeleted(string status)
    {
        return status switch
        {
            EnhanceWireNames.StatusDeleted => true,
            EnhanceWireNames.StatusActive
                or EnhanceWireNames.StatusSuspended
                or EnhanceWireNames.StatusDisabled => false,
            _ => throw new EnhanceProtocolException(
                EnhanceFailureKind.MalformedAnswer,
                "The panel wrote an object status the plugin does not know."),
        };
    }
}
