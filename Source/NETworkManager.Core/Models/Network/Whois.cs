using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using NETworkManager.Models.RDAP;
using NETworkManager.Utilities;

namespace NETworkManager.Models.Network;

public static class Whois
{
    #region Variables

    private static readonly string WhoisServerFilePath =
        Path.Combine(Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location)!, "Resources", "WhoisServers.xml");

    // Loaded on first use, so the methods without the list (e.g. GetQueryDomain) can be used without the file.
    private static readonly Lazy<ILookup<string, WhoisServerInfo>> WhoisServers = new(LoadWhoisServers);

    #endregion

    #region Methods

    public static Task<string> QueryAsync(string domain, string whoisServer)
    {
        return Task.Run(() => Query(domain, whoisServer));
    }

    private static string Query(string domain, string whoisServer)
    {
        var tcpClient = new TcpClient(whoisServer, 43);

        var networkStream = tcpClient.GetStream();

        var bufferedStream = new BufferedStream(networkStream);

        var streamWriter = new StreamWriter(bufferedStream);

        streamWriter.WriteLine(domain);
        streamWriter.Flush();

        var streamReader = new StreamReader(bufferedStream);

        var stringBuilder = new StringBuilder();

        while (!streamReader.EndOfStream)
            stringBuilder.AppendLine(streamReader.ReadLine());

        return stringBuilder.ToString();
    }

    public static string GetWhoisServer(string domain)
    {
        var domainParts = domain.TrimEnd('.').Split('.');

        // TLD to upper because the lookup is case sensitive
        return WhoisServers.Value[domainParts[^1].ToUpper()].FirstOrDefault()?.Server;
    }

    /// <summary>
    ///     Gets the domain to query: a subdomain (e.g. "www.borntoberoot.net", the host of a pasted URL) is queried as
    ///     its registered domain ("borntoberoot.net"), like in RDAP, since Whois servers only know registered domains.
    /// </summary>
    /// <param name="domain">Domain (e.g. "www.bbc.co.uk").</param>
    /// <returns>Registered domain in lowercase (e.g. "bbc.co.uk"), or the domain if it is a public suffix itself.</returns>
    public static string GetQueryDomain(string domain)
    {
        var name = domain.Trim().TrimEnd('.').ToLowerInvariant();

        // An IP address (e.g. the inherited host of a profile) is not a domain. Only complete addresses - IPAddress.TryParse
        // also accepts short forms like "1.2" or "10".
        if (RegexHelper.IPv4AddressRegex().IsMatch(name) || name.Contains(':') && IPAddress.TryParse(name, out _))
            return name;

        // A .name domain can be registered at the second or third level. "www" is a host, not a registered name.
        if (name.Split('.') is ["www", var label, "name"])
            return $"{label}.name";

        return PublicSuffixList.GetQueryDomain(name);
    }

    private static ILookup<string, WhoisServerInfo> LoadWhoisServers()
    {
        var document = new XmlDocument();
        document.Load(WhoisServerFilePath);

        return (from XmlNode node in document.SelectNodes("/WhoisServers/WhoisServer")!
                where node != null
                select new WhoisServerInfo(node.SelectSingleNode("Server")?.InnerText,
                    node.SelectSingleNode("TLD")?.InnerText)).ToLookup(x => x.Tld);
    }

    #endregion
}