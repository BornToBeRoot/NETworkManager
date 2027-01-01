using System.Net;
using System.Numerics;
using IPAddress = System.Net.IPAddress;

namespace NETworkManager.Models.Network;

public class IPNetworkInfo
{
    public IPNetworkInfo()
    {
    }

    public IPNetworkInfo(IPNetwork2 ipNetwork)
    {
        Network = ipNetwork.Network;
        Broadcast = ipNetwork.Broadcast;
        Total = ipNetwork.Total;
        Netmask = ipNetwork.Netmask;
        Cidr = ipNetwork.Cidr;
        FirstUsable = ipNetwork.FirstUsable;
        LastUsable = ipNetwork.LastUsable;
        Usable = ipNetwork.Usable;
    }

    public IPAddress Network { get; set; }
    public IPAddress Broadcast { get; set; }
    public BigInteger Total { get; set; }
    public IPAddress Netmask { get; set; }
    public int Cidr { get; set; }
    public IPAddress FirstUsable { get; set; }
    public IPAddress LastUsable { get; set; }
    public BigInteger Usable { get; set; }
}