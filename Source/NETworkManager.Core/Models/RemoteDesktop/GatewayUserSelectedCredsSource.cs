namespace NETworkManager.Models.RemoteDesktop;

/// <summary>
///     Specifies the RD Gateway authentication method.
///     Docs:
///     https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclienttransportsettings-gatewayuserselectedcredssource
/// </summary>
public enum GatewayUserSelectedCredsSource : uint
{
    /// <summary>
    ///     Use a password (NTLM) as the authentication method for RD Gateway.
    /// </summary>
    Userpass = 0,

    /// <summary>
    ///     Use a smart card as the authentication method for RD Gateway.
    ///     Should also support Windows Hello for Business.
    /// </summary>
    Smartcard = 1,

    /// <summary>
    ///     Use any authentication method for RD Gateway.
    /// </summary>
    Any = 4
}