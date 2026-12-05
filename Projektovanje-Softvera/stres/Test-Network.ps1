[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$ServerAddress,

    [ValidateRange(1, 65535)]
    [int]$Port,

    [ValidateRange(1, 10000)]
    [int]$Count = 100,

    [ValidateRange(0, 10000)]
    [int]$IntervalMs = 200,

    [ValidateRange(100, 60000)]
    [int]$TimeoutMs = 1000,

    [string]$OutputFile
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
$invariant = [System.Globalization.CultureInfo]::InvariantCulture

function Find-LoadTesterConfig {
    foreach ($candidate in @(
            (Join-Path (Split-Path -Parent $PSScriptRoot) 'loadtester.json'),
            (Join-Path (Split-Path -Parent $PSScriptRoot) 'LoadTester\loadtester.json'))) {
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

$portSource = 'parametar -Port'
if (-not $PSBoundParameters.ContainsKey('Port')) {
    $Port = 9999
    $portSource = 'podrazumevano'
    $configPath = Find-LoadTesterConfig
    if ($null -ne $configPath) {
        $Port = [int](Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json).Port
        $portSource = $configPath
    }
}

$started = Get-Date
if ([string]::IsNullOrWhiteSpace($OutputFile)) {
    $OutputFile = Join-Path $PSScriptRoot ('results\network-check-' + $started.ToString('yyyyMMdd-HHmmss', $invariant) + '.txt')
}
$outputFolder = Split-Path -Parent $OutputFile
if (-not [string]::IsNullOrWhiteSpace($outputFolder)) {
    New-Item -ItemType Directory -Force -Path $outputFolder | Out-Null
}

Write-Host "Ping $ServerAddress, $Count puta (pauza $IntervalMs ms, timeout $TimeoutMs ms)..."
$times = New-Object System.Collections.Generic.List[long]
$failures = @{}
$ping = New-Object System.Net.NetworkInformation.Ping
try {
    for ($i = 1; $i -le $Count; $i++) {
        try {
            $reply = $ping.Send($ServerAddress, $TimeoutMs)
            if ($reply.Status -eq [System.Net.NetworkInformation.IPStatus]::Success) {
                $times.Add($reply.RoundtripTime)
            }
            else {
                $failures[[string]$reply.Status] = 1 + [int]$failures[[string]$reply.Status]
            }
        }
        catch {
            $reason = $_.Exception.GetBaseException().Message
            $failures[$reason] = 1 + [int]$failures[$reason]
        }
        if ($i % 10 -eq 0) { Write-Host "  $i/$Count" }
        if ($i -lt $Count -and $IntervalMs -gt 0) { Start-Sleep -Milliseconds $IntervalMs }
    }
}
finally {
    $ping.Dispose()
}

$received = $times.Count
$lost = $Count - $received
$lostPercent = 100.0 * $lost / $Count
$averageMs = $null
$maxMs = $null
$minMs = $null
if ($received -gt 0) {
    $stats = $times | Measure-Object -Average -Maximum -Minimum
    $averageMs = [double]$stats.Average
    $maxMs = [long]$stats.Maximum
    $minMs = [long]$stats.Minimum
}

Write-Host "TCP konekcija na $($ServerAddress):$Port..."
$tcpOk = $false
$tcpMs = $null
$tcpError = $null
$client = New-Object System.Net.Sockets.TcpClient
try {
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $task = $client.ConnectAsync($ServerAddress, $Port)
    if ($task.Wait(5000)) {
        $clock.Stop()
        $tcpOk = $client.Connected
        $tcpMs = $clock.Elapsed.TotalMilliseconds
    }
    else {
        $tcpError = 'nije uspostavljena za 5 s'
    }
}
catch {
    $tcpError = $_.Exception.GetBaseException().Message
}
finally {
    $client.Close()
}

function Format-Ms($Value) {
    if ($null -eq $Value) { return '-' }
    return ([double]$Value).ToString('0.##', $invariant) + ' ms'
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("Provera mreže: $($started.ToString('yyyy-MM-dd HH:mm:ss', $invariant)) (lokalno vreme)")
$lines.Add("Računar: $env:COMPUTERNAME")
$lines.Add("Server: $ServerAddress, port $Port ($portSource)")
$lines.Add('')
$lines.Add("Ping: poslato $Count, primljeno $received, izgubljeno $lost ($($lostPercent.ToString('0.#', $invariant))%), pauza $IntervalMs ms, timeout $TimeoutMs ms")
$lines.Add("Prosečna latencija: $(Format-Ms $averageMs)")
$lines.Add("Najveća latencija: $(Format-Ms $maxMs)")
$lines.Add("Najmanja latencija: $(Format-Ms $minMs)")
foreach ($reason in $failures.Keys) { $lines.Add("Neuspeh: $reason ($($failures[$reason])x)") }
$lines.Add('')
if ($tcpOk) {
    $lines.Add("TCP konekcija: uspešna, $(Format-Ms $tcpMs)")
}
else {
    $lines.Add("TCP konekcija: neuspešna ($tcpError)")
}

[System.IO.File]::WriteAllLines($OutputFile, $lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ''
$lines | ForEach-Object { Write-Host $_ }
Write-Host ''
Write-Host "Upisano u $OutputFile"

if ($lost -gt 0 -or -not $tcpOk) { exit 1 }
exit 0
