namespace Innovayse.Hostpanel.Plugins.Enhance.Domain;

/// <summary>
/// The provisioning reference of an account: the identifier of its customer organisation in Enhance, written as a
/// lower case UUID. It is the one value the host stores, so it is read and written in this one place.
/// </summary>
public static class EnhanceReference
{
    /// <summary>
    /// The format of the reference: 32 digits in five hyphen separated groups.
    /// </summary>
    private const string GuidFormat = "D";

    /// <summary>
    /// The length of a reference: the parser also accepts surrounding white space, which a reference never has.
    /// </summary>
    private const int ReferenceLength = 36;

    /// <summary>
    /// Reads the reference the host stored.
    /// </summary>
    /// <param name="reference">
    /// The reference the host sent, or <see langword="null"/>.
    /// </param>
    /// <param name="id">
    /// The identifier of the customer organisation; the empty identifier when the reference is not one.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the reference is a UUID that is not all zeros. Anything else names no account the
    /// panel could hold.
    /// </returns>
    public static bool TryParse(string? reference, out Guid id)
    {
        if (reference?.Length == ReferenceLength && Guid.TryParseExact(reference, GuidFormat, out id)
            && id != Guid.Empty)
        {
            return true;
        }

        id = Guid.Empty;
        return false;
    }

    /// <summary>
    /// Writes the reference of an account.
    /// </summary>
    /// <param name="id">
    /// The identifier of the customer organisation.
    /// </param>
    /// <returns>
    /// The lower case UUID the host stores and sends back.
    /// </returns>
    public static string Format(Guid id)
    {
        return id.ToString(GuidFormat);
    }
}
