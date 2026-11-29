namespace NETworkManager.Utilities;

/// <summary>
///     How a URL in an input is converted (pasted into an input or the target of a run command), see
///     <see cref="InputConverter.ConvertUrls" />.
/// </summary>
public enum UrlConversion
{
    /// <summary>
    ///     The URL is kept (e.g. the Web Console).
    /// </summary>
    None,

    /// <summary>
    ///     The host of the URL ("https://borntoberoot.net/docs" -> "borntoberoot.net").
    /// </summary>
    Host,

    /// <summary>
    ///     The query of an RDAP link ("https://rdap.arin.net/registry/ip/1.1.1.1" -> "1.1.1.1"), otherwise the host.
    /// </summary>
    RDAPQuery
}
