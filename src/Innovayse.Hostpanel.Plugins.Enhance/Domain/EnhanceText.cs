using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The rule every piece of text obeys before it is sent to the panel: it holds characters the panel can store and
/// nothing that could split, truncate or reshape a request.
/// </summary>
public static class EnhanceText
{
    /// <summary>
    /// The Unicode non character U+FFFE (also the byte order mark read the wrong way round), which no text may contain.
    /// </summary>
    private const char NonCharacterFffe = '￾';

    /// <summary>
    /// The Unicode non character U+FFFF, the last code point of the basic plane, which no text may contain.
    /// </summary>
    private const char NonCharacterFfff = '￿';

    /// <summary>
    /// Tells whether a value can be sent to the panel as it is.
    /// </summary>
    /// <param name="value">
    /// The value, or <see langword="null"/>.
    /// </param>
    /// <param name="maxLength">
    /// The most characters the value may have.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the value is not blank, is at most <paramref name="maxLength"/> characters long and
    /// holds no control character, no lone surrogate and neither of the non characters U+FFFE and U+FFFF.
    /// </returns>
    public static bool IsSendable([NotNullWhen(true)] string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            return false;
        }

        for (var index = 0; index < value.Length; index++)
        {
            if (char.IsSurrogatePair(value, index))
            {
                index++;
                continue;
            }

            var character = value[index];
            if (char.IsControl(character) || char.IsSurrogate(character))
            {
                return false;
            }

            if (character is NonCharacterFffe or NonCharacterFfff)
            {
                return false;
            }
        }

        return true;
    }
}
