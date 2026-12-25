using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using NETworkManager.Models.RDAP;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

public static class Whois
{
    #region Variables

    private static readonly string WhoisServerFilePath =
        Path.Combine(Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location)!, "Resources", "WhoisServers.xml");

    // Loaded on first use, so the methods without the list (e.g. GetQueryDomain) can be used without the file.
    private static readonly Lazy<Dictionary<string, string>> WhoisServers = new(LoadWhoisServers);

    // Throws on invalid bytes, see DecodeResponse.
    private static readonly UTF8Encoding StrictUTF8 = new(false, true);

    #endregion

    #region Methods

    /// <summary>
    ///     Queries a domain at a Whois server.
    /// </summary>
    /// <param name="domain">Domain to query, see <see cref="GetQueryDomain" />.</param>
    /// <param name="whoisServer">Whois server, see <see cref="GetWhoisServer" />.</param>
    /// <param name="timeout">Timeout for the whole query (connect and response).</param>
    /// <param name="cancellationToken">Token to cancel the query.</param>
    /// <param name="port">TCP port of the server.</param>
    /// <returns>Response of the server.</returns>
    /// <exception cref="TimeoutException">The server did not respond completely within the timeout.</exception>
    public static async Task<string> QueryAsync(string domain, string whoisServer, TimeSpan timeout,
        CancellationToken cancellationToken, int port = 43)
    {
        using var timeoutTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutTokenSource.CancelAfter(timeout);

        try
        {
            using var tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(whoisServer, port, timeoutTokenSource.Token);

            await using var networkStream = tcpClient.GetStream();
            await networkStream.WriteAsync(Encoding.ASCII.GetBytes($"{GetQueryText(domain, whoisServer)}\r\n"),
                timeoutTokenSource.Token);

            // The server closes the connection after the response.
            using var response = new MemoryStream();
            await networkStream.CopyToAsync(response, timeoutTokenSource.Token);

            return DecodeResponse(response.ToArray());
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"No complete response from {whoisServer} within {timeout.TotalSeconds} s.", ex);
        }
    }

    /// <summary>
    ///     Gets the text to send to the Whois server. The server of .jp answers in Japanese (ISO-2022-JP), "/e" requests
    ///     the response in English.
    /// </summary>
    public static string GetQueryText(string domain, string whoisServer)
    {
        return whoisServer == "whois.jprs.jp" ? $"{domain}/e" : domain;
    }

    /// <summary>
    ///     Decodes a response. The encoding isn't defined by the protocol: most servers use UTF-8, some Latin-1.
    /// </summary>
    public static string DecodeResponse(byte[] response)
    {
        string text;

        try
        {
            text = StrictUTF8.GetString(response);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(response);
        }

        return text.ReplaceLineEndings();
    }

    /// <summary>
    ///     Gets the Whois server of the top-level domain.
    /// </summary>
    /// <param name="domain">Domain, see <see cref="GetQueryDomain" />.</param>
    /// <returns>Whois server, or null / empty if there is none for the top-level domain.</returns>
    public static string GetWhoisServer(string domain)
    {
        return WhoisServers.Value.GetValueOrDefault(domain.TrimEnd('.').Split('.')[^1]);
    }

    /// <summary>
    ///     Checks if the input is a domain. Internationalized domains (e.g. "münchen.de") are checked in their ASCII form.
    /// </summary>
    public static bool IsValidDomain(string domain)
    {
        return RDAPQueryParser.ToALabel(domain) is { } name && Regex.IsMatch(name, RegexHelper.DomainRegex);
    }

    /// <summary>
    ///     Normalizes a domain: lowercase, without spaces and a dot at the end, and internationalized domains in their
    ///     ASCII form (e.g. "xn--mnchen-3ya.de" for "münchen.de"), which is used by the Whois servers.
    /// </summary>
    public static string NormalizeDomain(string domain)
    {
        var name = RDAPQueryParser.NormalizeSeparators(domain).TrimEnd('.').ToLowerInvariant();

        return RDAPQueryParser.ToALabel(name) ?? name;
    }

    /// <summary>
    ///     Gets the domain to query: a subdomain (e.g. "www.borntoberoot.net", the host of a pasted URL) is queried as
    ///     its registered domain ("borntoberoot.net"), like in RDAP, since Whois servers only know registered domains.
    /// </summary>
    /// <param name="domain">Domain (e.g. "www.bbc.co.uk").</param>
    /// <returns>Registered domain in lowercase (e.g. "bbc.co.uk"), or the domain if it is a public suffix itself.</returns>
    public static string GetQueryDomain(string domain)
    {
        var name = NormalizeDomain(domain);

        // An IP address (e.g. the inherited host of a profile) is not a domain. Only complete addresses - IPAddress.TryParse
        // also accepts short forms like "1.2" or "10".
        if (RegexHelper.IPv4AddressRegex().IsMatch(name) || name.Contains(':') && IPAddress.TryParse(name, out _))
            return name;

        return PublicSuffixList.GetQueryDomain(name);
    }

    /// <summary>
    ///     Gets the domain to query next, if a .name domain is not registered at the third level (e.g. "example.name" for
    ///     the host "mail.example.name"). Only the registry knows at which level a .name domain is registered.
    /// </summary>
    /// <param name="domain">Queried domain, see <see cref="GetQueryDomain" />.</param>
    /// <param name="response">Response of the Whois server.</param>
    /// <returns>Domain at the second level, or null if the domain was found or is not a third-level .name domain.</returns>
    public static string GetFallbackDomain(string domain, string response)
    {
        // The text for "not found" isn't standardized, so look for the record of the domain.
        return domain.Split('.') is [_, var label, "name"] &&
               !Regex.IsMatch(response, $@"^\s*Domain Name:\s*{Regex.Escape(domain)}\s*$",
                   RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline)
            ? $"{label}.name"
            : null;
    }

    private static Dictionary<string, string> LoadWhoisServers()
    {
        return XDocument.Load(WhoisServerFilePath).Root!.Elements("WhoisServer").ToDictionary(
            x => x.Element("TLD")!.Value, x => x.Element("Server")?.Value.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    #endregion
}