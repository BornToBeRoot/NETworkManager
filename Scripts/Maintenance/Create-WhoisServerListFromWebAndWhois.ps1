#Requires -Version 7.0

param (
    # Number of parallel queries. whois.iana.org limits the queries, so use a lower number if many of them fail.
    [int]$ThrottleLimit = 5
)

# Stop on every error, so an incomplete list is never saved
$ErrorActionPreference = "Stop"

# Filepath in the resources
[string]$OutFilePath = Join-Path -Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -ChildPath "Source\NETworkManager.Core\Models\Resources\WhoisServers.xml"

# Top-level domains from IANA, without the comment in the first line
$IANA_TLDs = (Invoke-WebRequest -Uri "https://data.iana.org/TLD/tlds-alpha-by-domain.txt").Content -split "[`r`n]+" |
    ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith("#") }

if ($IANA_TLDs.Count -lt 1000) {
    throw "The list of top-level domains is not complete ($($IANA_TLDs.Count) entries)."
}

# Query the Whois server of each top-level domain
$Servers = @{}

$IANA_TLDs | ForEach-Object -ThrottleLimit $ThrottleLimit -Parallel {
    $Tld = $_

    foreach ($Attempt in 1..3) {
        $Response = ""

        try {
            $TcpClient = [System.Net.Sockets.TcpClient]::new()

            try {
                if (-not $TcpClient.ConnectAsync("whois.iana.org", 43).Wait(15000)) {
                    throw "Timeout"
                }

                $TcpClient.ReceiveTimeout = 15000

                $Stream = $TcpClient.GetStream()
                $Query = [System.Text.Encoding]::ASCII.GetBytes("$Tld`r`n")
                $Stream.Write($Query, 0, $Query.Length)

                $Response = [System.IO.StreamReader]::new($Stream).ReadToEnd()
            }
            finally {
                $TcpClient.Dispose()
            }
        }
        catch {
            Write-Warning "$($Tld): $($_.Exception.Message)"
        }

        # Sleep 1 because there is a rate limit
        Start-Sleep -Seconds 1

        # Only a complete record is used. The server is empty if the top-level domain has none.
        if ($Response -match "(?m)^domain:" -and $Response -match "(?m)^source:\s+IANA") {
            return [PSCustomObject]@{
                TLD    = $Tld
                Server = [regex]::Match($Response, "(?m)^whois:[ \t]*(\S*)").Groups[1].Value
            }
        }

        Write-Warning "$($Tld): no valid response (attempt $Attempt of 3)"

        if ($Attempt -lt 3) {
            Start-Sleep -Seconds (10 * $Attempt)
        }
    }
} | ForEach-Object {
    $Servers[$_.TLD] = $_.Server

    Write-Progress -Activity "Query Whois servers" -Status "$($Servers.Count) of $($IANA_TLDs.Count)" -PercentComplete (100 * $Servers.Count / $IANA_TLDs.Count)
}

$Failed = $IANA_TLDs | Where-Object { -not $Servers.ContainsKey($_) }

if ($Failed) {
    throw "The list was not saved, because these top-level domains could not be queried: $($Failed -join ", ")"
}

# Servers of the current list, to show the changes
$OldServers = @{}

foreach ($Node in ([xml](Get-Content -Path $OutFilePath -Raw)).SelectNodes("/WhoisServers/WhoisServer")) {
    $OldServers[$Node.SelectSingleNode("TLD").InnerText] = $Node.SelectSingleNode("Server").InnerText.Trim()
}

# Create xml document
[xml]$Document = New-Object System.Xml.XmlDocument
$Declaration = $Document.CreateXmlDeclaration("1.0", "UTF-8", $null)

[void]$Document.AppendChild($Declaration)

# Description
$Description = @"
Whois servers by domain from IANA
Generated $(Get-Date)
"@

[void]$Document.AppendChild($Document.CreateComment($Description))

# Root node
$RootNode = $Document.CreateNode("element", "WhoisServers", $null)

foreach ($Tld in $IANA_TLDs) {
    $WhoisServerNode = $Document.CreateNode("element", "WhoisServer", $null)

    $TldElement = $Document.CreateElement("TLD")
    $TldElement.InnerText = $Tld
    [void]$WhoisServerNode.AppendChild($TldElement)

    $ServerElement = $Document.CreateElement("Server")
    $ServerElement.InnerText = $Servers[$Tld]
    [void]$WhoisServerNode.AppendChild($ServerElement)

    [void]$RootNode.AppendChild($WhoisServerNode)
}

[void]$Document.AppendChild($RootNode)
$Document.Save($OutFilePath)

# Show the changes, e.g. to check removed servers
foreach ($Tld in @($OldServers.Keys) + $IANA_TLDs | Sort-Object -Unique) {
    if ("$($OldServers[$Tld])" -ne "$($Servers[$Tld])") {
        Write-Host -Object "$($Tld): '$($OldServers[$Tld])' -> '$($Servers[$Tld])'"
    }
}

Write-Host -Object "$($IANA_TLDs.Count) top-level domains saved, $(@($Servers.Values | Where-Object { $_ }).Count) with a Whois server."
