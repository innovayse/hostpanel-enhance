using Innovayse.Hostpanel.Plugins.Enhance.Domain;

namespace Innovayse.Hostpanel.Plugins.Enhance.Tests.Domain;

/// <summary>
/// The rule every piece of text obeys before it is sent: sendable characters only, within the limit.
/// </summary>
public sealed class EnhanceTextTests
{
    /// <summary>
    /// The limit the tests apply.
    /// </summary>
    private const int Limit = 20;

    /// <summary>
    /// Plain text, accents and a well formed surrogate pair are sent as they are.
    /// </summary>
    [Fact]
    public void IsSendable_OrdinaryText_IsAccepted()
    {
        Assert.True(EnhanceText.IsSendable("Sample Client", Limit));
        Assert.True(EnhanceText.IsSendable("Zoë Müller", Limit));
        Assert.True(EnhanceText.IsSendable("pair 😀 ok", Limit));
    }

    /// <summary>
    /// Nothing, an empty text and a text of white space only are not sent.
    /// </summary>
    [Fact]
    public void IsSendable_NullEmptyOrBlank_IsRefused()
    {
        Assert.False(EnhanceText.IsSendable(null, Limit));
        Assert.False(EnhanceText.IsSendable(string.Empty, Limit));
        Assert.False(EnhanceText.IsSendable("   ", Limit));
    }

    /// <summary>
    /// A text of exactly the limit is accepted and one character more is not.
    /// </summary>
    [Fact]
    public void IsSendable_AtAndOverTheLimit_IsAcceptedThenRefused()
    {
        Assert.True(EnhanceText.IsSendable(new string('a', Limit), Limit));
        Assert.False(EnhanceText.IsSendable(new string('a', Limit + 1), Limit));
    }

    /// <summary>
    /// Every control character, from the C0 block to the C1 block, makes the text unsendable wherever it stands.
    /// </summary>
    [Fact]
    public void IsSendable_ControlCharacter_IsRefused()
    {
        var controls = Enumerable.Range(0, 0x20).Concat(Enumerable.Range(0x7F, 0x21)).Select(code => (char)code);

        foreach (var control in controls)
        {
            Assert.False(EnhanceText.IsSendable("a" + control + "b", Limit), $"U+{(int)control:X4} was accepted.");
        }
    }

    /// <summary>
    /// A surrogate that is not half of a pair is refused, whichever half it is and wherever it stands.
    /// </summary>
    [Fact]
    public void IsSendable_LoneSurrogate_IsRefused()
    {
        Assert.False(EnhanceText.IsSendable("a\uD800b", Limit));
        Assert.False(EnhanceText.IsSendable("a\uDC00b", Limit));
        Assert.False(EnhanceText.IsSendable("trailing\uD800", Limit));
        Assert.False(EnhanceText.IsSendable("\uDE00\uD83D", Limit));
    }

    /// <summary>
    /// The non characters U+FFFE and U+FFFF are refused.
    /// </summary>
    [Fact]
    public void IsSendable_NonCharacters_AreRefused()
    {
        Assert.False(EnhanceText.IsSendable("a￾b", Limit));
        Assert.False(EnhanceText.IsSendable("a￿b", Limit));
        Assert.False(EnhanceText.IsSendable("￿", Limit));
    }
}
