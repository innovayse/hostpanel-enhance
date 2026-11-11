using System.Net;
using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The reply types: a success always carries its value, a failure always carries its status.
/// </summary>
public sealed class EnhanceReplyTests
{
    /// <summary>
    /// A success hands out its value and the status it was answered with.
    /// </summary>
    [Fact]
    public void Success_CarriesTheValueAndTheStatus()
    {
        var reply = EnhanceReply<string>.Success("value", HttpStatusCode.Created);

        Assert.True(reply.TryGetValue(out var value));
        Assert.Equal("value", value);
        Assert.Equal(HttpStatusCode.Created, reply.Status);
    }

    /// <summary>
    /// A failure hands out no value and carries the status it was refused with.
    /// </summary>
    [Fact]
    public void Failure_CarriesTheStatusAndNoValue()
    {
        var reply = EnhanceReply<string>.Failure(HttpStatusCode.Conflict);

        Assert.False(reply.TryGetValue(out var value));
        Assert.Null(value);
        Assert.Equal(HttpStatusCode.Conflict, reply.Status);
    }

    /// <summary>
    /// Only statuses of the 2xx range are successes.
    /// </summary>
    [Fact]
    public void Succeeded_StatusRange_IsTwoHundreds()
    {
        Assert.True(EnhanceStatuses.Succeeded(HttpStatusCode.OK));
        Assert.True(EnhanceStatuses.Succeeded(HttpStatusCode.Created));
        Assert.True(EnhanceStatuses.Succeeded(HttpStatusCode.NoContent));
        Assert.False(EnhanceStatuses.Succeeded(HttpStatusCode.Continue));
        Assert.False(EnhanceStatuses.Succeeded(HttpStatusCode.MultipleChoices));
        Assert.False(EnhanceStatuses.Succeeded(HttpStatusCode.BadRequest));
        Assert.False(EnhanceStatuses.Succeeded(HttpStatusCode.InternalServerError));
    }
}
