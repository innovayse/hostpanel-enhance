using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Application;

/// <summary>
/// Maps what the panel holds for a customer to the account and usage records of the host contract, in the one place
/// that does it.
/// </summary>
internal static class EnhanceAccountMapper
{
    /// <summary>
    /// Maps a customer to a listed account.
    /// </summary>
    /// <param name="customer">
    /// The customer organisation.
    /// </param>
    /// <param name="website">
    /// The first website of the customer, or <see langword="null"/> when it has none.
    /// </param>
    /// <param name="subscription">
    /// The first subscription of the customer, or <see langword="null"/> when it has none.
    /// </param>
    /// <param name="controlPanelUrl">
    /// The address of the panel's login page.
    /// </param>
    /// <returns>
    /// The account.
    /// </returns>
    public static PanelAccount ToAccount(
        EnhanceCustomer customer,
        EnhanceWebsite? website,
        EnhanceSubscription? subscription,
        string controlPanelUrl)
    {
        var status = customer.IsSuspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active;
        return new PanelAccount(
            EnhanceReference.Format(customer.Id),
            website?.Domain,
            status,
            subscription?.PlanName,
            controlPanelUrl);
    }

    /// <summary>
    /// Maps a subscription to the usage figures the panel reports for it.
    /// </summary>
    /// <param name="subscription">
    /// The subscription, or <see langword="null"/> when the customer has none.
    /// </param>
    /// <param name="bandwidthUsedBytes">
    /// The traffic used this month in bytes, or <see langword="null"/> when the panel reports none.
    /// </param>
    /// <param name="readAt">
    /// When the figures were read.
    /// </param>
    /// <returns>
    /// The usage; the traffic quota is the one of the plan's transfer resource.
    /// </returns>
    public static PanelUsage ToUsage(
        EnhanceSubscription? subscription,
        long? bandwidthUsedBytes,
        DateTimeOffset readAt)
    {
        return new PanelUsage(
            subscription?.DiskUsedBytes,
            subscription?.DiskLimitBytes,
            bandwidthUsedBytes,
            subscription?.TrafficLimitBytes,
            readAt);
    }
}
