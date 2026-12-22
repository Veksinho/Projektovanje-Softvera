[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('provera', 'osnovno', 'postepeno', 'talas', 'prijave', 'skaliranje', 'konkurentno', 'dugotrajno')]
    [string]$Scenario,

    [Parameter(Mandatory)]
    [ValidateRange(1, 1000)]
    [int]$Repetition,

    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9._-]{1,50}$')]
    [string]$Label,

    [ValidateSet('1k', '10k', '50k', '200k')]
    [string]$Size = '50k',

    [ValidateSet('ON', 'OFF')]
    [string]$QueryStore = 'ON',

    [switch]$Quick,

    [switch]$NoInstrumentation,

    [ValidateRange(0, 10000)]
    [int]$DurationMin = 0,

    [string]$ServerAddress,

    [string]$SqlInstance = 'THINKVEKS\STRES'
)

. (Join-Path $PSScriptRoot 'StressTools.ps1')

$HighPerformanceGuid = '8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c'
$SampleIntervalSec = 5
$ServerStartTimeoutSec = 30
$ServerCloseTimeoutSec = 30
$CountersExitTimeoutSec = 15
$MinFreeMemoryAtStartMB = 8192
$MinFreeMemoryDuringRunMB = 2048
$PlanCacheDropLimit = 0.2

$serverProject = Join-Path $ProjectRoot 'Server\Server.csproj'
$serverBin = Join-Path $ProjectRoot 'Server\bin\Release\net8.0-windows'
$serverExe = Join-Path $serverBin 'Server.exe'
$serverSettingsPath = Join-Path $serverBin 'appsettings.Stres.json'
$generatorProject = Join-Path $ProjectRoot 'GeneratorPodataka\GeneratorPodataka.csproj'
$generatorExe = Join-Path $ProjectRoot 'GeneratorPodataka\bin\Release\net8.0\GeneratorPodataka.exe'
$resultsRoot = Join-Path $ProjectRoot 'results\A'
$localLoadTesterResults = Join-Path $ProjectRoot 'stres\results'

$sqlCountersLoop = {
    param($Sync, $ConnectionString, $SetupBatches, $SampleBatch, $CsvPath, $SqlServerPid, $ServerPid, $IntervalSec, $Cores)

    $ErrorActionPreference = 'Stop'
    $invariant = [System.Globalization.CultureInfo]::InvariantCulture

    function Format-Value($Value) {
        if ($null -eq $Value -or $Value -is [System.DBNull]) { return '' }
        if ($Value -is [double]) { return $Value.ToString('0.###', $invariant) }
        return ([System.IFormattable]$Value).ToString($null, $invariant)
    }

    function Get-PerSecond($Row, $Previous, $Column, $Seconds) {
        if ($null -eq $Previous -or $Seconds -le 0) { return $null }
        return ([double]$Row[$Column] - [double]$Previous[$Column]) / $Seconds
    }

    function Get-CpuPercent($Current, $Before) {
        if ($null -eq $Current -or $null -eq $Before) { return $null }
        $elapsed = $Current.Time - $Before.Time
        if ($elapsed -le 0) { return $null }
        return ($Current.Ticks - $Before.Ticks) / $elapsed * 100.0 / $Cores
    }

    $columns = 'timestampUtc,batchRequests,batchRequestsPerSec,sqlCompilations,sqlCompilationsPerSec,sqlRecompilations,sqlRecompilationsPerSec,' +
        'adhocPlanCount,adhocPlanKB,preparedPlanCount,preparedPlanKB,procPlanCount,procPlanKB,sessionsTotal,sessionsActive,' +
        'sqlServerCpuPercent,sqlServerWorkingSetB,serverCpuPercent,serverWorkingSetB,freeMemoryMB'
    $writer = New-Object System.IO.StreamWriter($CsvPath, $false, (New-Object System.Text.UTF8Encoding($false)))
    $writer.WriteLine($columns)
    $writer.Flush()

    $connection = $null
    $previous = $null
    $previousCpu = @{}
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $nextMs = 0

    try {
        while ($true) {
            $final = [bool]$Sync.Stop
            try {
                if ($null -eq $connection) {
                    $connection = New-Object System.Data.SqlClient.SqlConnection $ConnectionString
                    $connection.Open()
                    foreach ($batch in $SetupBatches) {
                        $setup = $connection.CreateCommand()
                        $setup.CommandText = $batch
                        [void]$setup.ExecuteNonQuery()
                        $setup.Dispose()
                    }
                }

                $row = @{}
                $command = $connection.CreateCommand()
                $command.CommandText = $SampleBatch
                $command.CommandTimeout = 30
                $reader = $command.ExecuteReader()
                try {
                    if (-not $reader.Read()) { throw 'SqlCounters.sql nije vratio red.' }
                    for ($i = 0; $i -lt $reader.FieldCount; $i++) { $row[$reader.GetName($i)] = $reader.GetValue($i) }
                }
                finally {
                    $reader.Dispose()
                    $command.Dispose()
                }

                $cpu = @{}
                $filter = "IDProcess=$SqlServerPid OR IDProcess=$ServerPid"
                foreach ($process in @(Get-CimInstance -ClassName Win32_PerfRawData_PerfProc_Process -Filter $filter)) {
                    $cpu[[int]$process.IDProcess] = @{
                        Ticks      = [double]$process.PercentProcessorTime
                        Time       = [double]$process.Timestamp_Sys100NS
                        WorkingSet = [long]$process.WorkingSet
                    }
                }

                $memory = Get-CimInstance -ClassName Win32_OperatingSystem -Property FreePhysicalMemory
                $freeMemoryMB = [long][math]::Floor([double]$memory.FreePhysicalMemory / 1024)

                $time = [datetime]$row['Vreme']
                $seconds = 0.0
                if ($null -ne $previous) { $seconds = ($time - [datetime]$previous['Vreme']).TotalSeconds }

                $sqlCpu = $cpu[[int]$SqlServerPid]
                $serverCpu = $cpu[[int]$ServerPid]
                $values = @(
                    $time.ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffZ', $invariant),
                    (Format-Value $row['BatchRequests']),
                    (Format-Value (Get-PerSecond $row $previous 'BatchRequests' $seconds)),
                    (Format-Value $row['SqlCompilations']),
                    (Format-Value (Get-PerSecond $row $previous 'SqlCompilations' $seconds)),
                    (Format-Value $row['SqlRecompilations']),
                    (Format-Value (Get-PerSecond $row $previous 'SqlRecompilations' $seconds)),
                    (Format-Value $row['AdhocBroj']),
                    (Format-Value $row['AdhocKB']),
                    (Format-Value $row['PreparedBroj']),
                    (Format-Value $row['PreparedKB']),
                    (Format-Value $row['ProcBroj']),
                    (Format-Value $row['ProcKB']),
                    (Format-Value $row['SesijeUkupno']),
                    (Format-Value $row['SesijeAktivne']),
                    (Format-Value (Get-CpuPercent $sqlCpu $previousCpu[[int]$SqlServerPid])),
                    $(if ($null -ne $sqlCpu) { Format-Value $sqlCpu.WorkingSet } else { '' }),
                    (Format-Value (Get-CpuPercent $serverCpu $previousCpu[[int]$ServerPid])),
                    $(if ($null -ne $serverCpu) { Format-Value $serverCpu.WorkingSet } else { '' }),
                    (Format-Value $freeMemoryMB)
                )
                $writer.WriteLine($values -join ',')
                $writer.Flush()

                $previous = $row
                $previousCpu = $cpu
                $Sync.Samples = [int]$Sync.Samples + 1
            }
            catch {
                [void]$Sync.Errors.Add(('{0}: {1}' -f [datetime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ss.fffZ', $invariant), $_.Exception.Message))
                if ($null -ne $connection) { $connection.Dispose() }
                $connection = $null
            }

            if ($final) { break }

            $nextMs += $IntervalSec * 1000
            if ($nextMs -lt $clock.ElapsedMilliseconds) { $nextMs = $clock.ElapsedMilliseconds }
            while (-not $Sync.Stop -and $clock.ElapsedMilliseconds -lt $nextMs) { Start-Sleep -Milliseconds 100 }
        }
    }
    finally {
        $writer.Dispose()
        if ($null -ne $connection) { $connection.Dispose() }
    }
}

function Find-DotnetCounters {
    $command = Get-Command dotnet-counters -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $command) { return $command.Source }
    $toolPath = Join-Path $env:USERPROFILE '.dotnet\tools\dotnet-counters.exe'
    if (Test-Path -LiteralPath $toolPath) { return $toolPath }
    return $null
}

function Get-BuildProcessWarnings {
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($name in @('devenv', 'MSBuild', 'VBCSCompiler')) {
        foreach ($process in @(Get-Process -Name $name -ErrorAction SilentlyContinue)) {
            $found.Add("$($process.ProcessName) (PID $($process.Id))")
        }
    }
    foreach ($process in @(Get-CimInstance -ClassName Win32_Process -Filter "Name='dotnet.exe'" -ErrorAction SilentlyContinue)) {
        $commandLine = [string]$process.CommandLine
        if ($commandLine -match 'MSBuild\.dll|VBCSCompiler|rzc\.dll|\s(build|publish|test|watch|msbuild)(\s|$)') {
            $found.Add("dotnet (PID $($process.ProcessId)): $($commandLine.Trim())")
        }
    }
    return , $found.ToArray()
}

function Get-PowerPlan {
    $output = (& powercfg /getactivescheme) -join ' '
    $match = [regex]::Match($output, '([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s*\(([^)]*)\)')
    if (-not $match.Success) { return [pscustomobject]@{ guid = $null; name = $output.Trim() } }
    return [pscustomobject]@{ guid = $match.Groups[1].Value.ToLowerInvariant(); name = $match.Groups[2].Value }
}

function Get-FreeMemoryMB {
    $memory = Get-CimInstance -ClassName Win32_OperatingSystem -Property FreePhysicalMemory
    return [long][math]::Floor([double]$memory.FreePhysicalMemory / 1024)
}

function Test-PlanCacheDrop {
    param([object[]]$Rows, [double]$Limit)
    $previous = $null
    foreach ($row in $Rows) {
        $current = [double]$row.adhocPlanCount
        if ($null -ne $previous -and $previous -gt 0 -and ($previous - $current) / $previous -gt $Limit) { return $true }
        $previous = $current
    }
    return $false
}

function Test-PortListening {
    param([int]$Port)
    $listeners = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    return [bool]($listeners | Where-Object { $_.Port -eq $Port } | Select-Object -First 1)
}

function Get-DefaultServerAddress {
    $interfaces = @([System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
            Where-Object { $_.OperationalStatus -eq 'Up' -and $_.NetworkInterfaceType -ne 'Loopback' })
    $wiredTypes = @('Ethernet', 'GigabitEthernet')
    $candidates = New-Object System.Collections.Generic.List[object]
    foreach ($interface in $interfaces) {
        $properties = $interface.GetIPProperties()
        $gateway = $properties.GatewayAddresses |
            Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' -and $_.Address.ToString() -ne '0.0.0.0' }
        $address = $properties.UnicastAddresses | Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1
        if ($gateway -and $address) {
            $candidates.Add([pscustomobject]@{
                    Address = $address.Address.ToString()
                    Wired   = $wiredTypes -contains [string]$interface.NetworkInterfaceType
                    Name    = $interface.Name
                })
        }
    }
    $wireless = @($interfaces | Where-Object { [string]$_.NetworkInterfaceType -eq 'Wireless80211' })
    $wired = @($candidates | Where-Object { $_.Wired }) | Select-Object -First 1
    if ($null -ne $wired) {
        return [pscustomobject]@{
            Address        = $wired.Address
            Adapter        = $wired.Name
            ActiveWireless = @($wireless | ForEach-Object { $_.Name })
        }
    }
    $any = $candidates | Select-Object -First 1
    if ($null -ne $any) {
        return [pscustomobject]@{ Address = $any.Address; Adapter = $any.Name; ActiveWireless = @() }
    }
    return [pscustomobject]@{ Address = '<adresa racunara A>'; Adapter = $null; ActiveWireless = @() }
}

function Get-RunTimestamp {
    param([Parameter(Mandatory)][string]$FolderName)
    return [datetime]::ParseExact($FolderName.Substring(0, 15), 'yyyyMMdd-HHmmss', $Invariant)
}

function Format-Utc {
    param([datetime]$Time)
    return $Time.ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffZ', $Invariant)
}

$warnings = New-Object System.Collections.Generic.List[string]
function Add-Warning {
    param([Parameter(Mandatory)][string]$Text)
    $warnings.Add($Text)
    Write-Warn $Text
}

$previousEncoding = Use-Utf8Console
$completed = $false
$transcriptStarted = $false
$workFolder = $null
$serverProcess = $null
$countersProcess = $null
$sync = $null
$loop = $null
$loopHandle = $null
$instrumentationFolder = $null
$instrumentationBefore = $null
$settingsOriginalBytes = $null
$settingsOriginalTimeUtc = $null
$noInstrumentationSuffix = ''
if ($NoInstrumentation) { $noInstrumentationSuffix = '_noinstr' }

function Restore-ServerSettings {
    if ($null -eq $script:settingsOriginalBytes) { return }
    [System.IO.File]::WriteAllBytes($serverSettingsPath, $script:settingsOriginalBytes)
    [System.IO.File]::SetLastWriteTimeUtc($serverSettingsPath, $script:settingsOriginalTimeUtc)
    $script:settingsOriginalBytes = $null
    Write-Host "Vraćen je izvorni $serverSettingsPath."
}

function Move-NewInstrumentationFiles {
    if ($null -eq $instrumentationBefore -or -not (Test-Path -LiteralPath $instrumentationFolder)) { return , @() }
    $files = @(Get-ChildItem -LiteralPath $instrumentationFolder -File |
            Where-Object { $instrumentationBefore -notcontains $_.FullName })
    foreach ($file in $files) {
        Move-Item -LiteralPath $file.FullName -Destination $workFolder
        Write-Host "  $($file.Name)"
    }
    return , $files
}

try {
    $scriptStarted = Get-Date

    Write-Step 'Provera preduslova'
    if ($DurationMin -gt 0 -and $Scenario -ne 'dugotrajno') {
        throw '-DurationMin važi samo za scenario dugotrajno.'
    }
    $countersExe = Find-DotnetCounters
    if ($null -eq $countersExe) {
        throw ('Nije pronađen dotnet-counters (global tool), a bez njega merenje nije potpuno. ' +
            'Instaliraj ga komandom "dotnet tool install --global dotnet-counters", otvori novi prozor PowerShell-a ' +
            '(da PATH sadrži %USERPROFILE%\.dotnet\tools) i pokreni skriptu ponovo.')
    }
    $countersVersion = ((& $countersExe --version) -join ' ').Trim()
    Write-Host "dotnet-counters: $countersExe ($countersVersion)"

    foreach ($buildProcess in (Get-BuildProcessWarnings)) {
        Add-Warning "Otvoren je Visual Studio ili radi build proces: $buildProcess. Zatvori ga pre merenja."
    }
    $powerPlan = Get-PowerPlan
    if ($powerPlan.guid -ne $HighPerformanceGuid) {
        Add-Warning "Aktivan plan napajanja nije High performance, nego: $($powerPlan.name) ($($powerPlan.guid))."
    }
    if ($Scenario -ne 'skaliranje' -and $Size -ne '50k') {
        Add-Warning "Specifikacija za scenario $Scenario predviđa bazu 50k, a zadato je $Size."
    }

    $runningServers = @(Get-Process -Name 'Server' -ErrorAction SilentlyContinue)
    if ($runningServers.Count -gt 0) {
        throw "Server je već pokrenut (PID $(($runningServers | ForEach-Object { $_.Id }) -join ', ')). Zatvori ga, jer vraćanje backup-a traži bazu bez konekcija."
    }

    Write-Step 'SQL Server'
    Start-SqlInstanceService -Instance $SqlInstance
    $infoBatch = @"
SELECT
    @@VERSION AS Version,
    CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS ProductVersion,
    CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS Edition,
    CAST(SERVERPROPERTY('ProcessID') AS int) AS ProcessId,
    (SELECT CAST(value_in_use AS bigint) FROM sys.configurations WHERE name = N'max server memory (MB)') AS MaxServerMemoryMB,
    (SELECT CAST(value_in_use AS bigint) FROM sys.configurations WHERE name = N'max degree of parallelism') AS MaxDop,
    (SELECT CAST(value_in_use AS bigint) FROM sys.configurations WHERE name = N'cost threshold for parallelism') AS CostThresholdForParallelism,
    si.cpu_count AS CpuCount,
    si.physical_memory_kb / 1024 AS PhysicalMemoryMB
FROM sys.dm_os_sys_info si;
"@
    $sqlInfo = (ConvertTo-PlainObject (Invoke-SqlBatches -Instance $SqlInstance -Batches @($infoBatch) -TimeoutSec 30 -Quiet -Name 'podaci o instanci').Tables[0])[0]
    $sqlServerPid = [int]$sqlInfo.ProcessId
    Write-Host "$SqlInstance, $($sqlInfo.ProductVersion) $($sqlInfo.Edition), PID $sqlServerPid, max server memory $($sqlInfo.MaxServerMemoryMB) MB"

    Write-Step 'Build Servera (Release)'
    Invoke-DotnetBuild -Project $serverProject
    $serverSettings = Get-Content -LiteralPath $serverSettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $instrumentationSettings = $serverSettings.PSObject.Properties['Instrumentation']
    if ($null -eq $instrumentationSettings -or $instrumentationSettings.Value.Enabled -ne $true) {
        throw "Instrumentacija nije uključena u $serverSettingsPath (Instrumentation:Enabled)."
    }
    $port = [int]$serverSettings.Server.Port
    $workFactor = [int]$serverSettings.PasswordHashing.WorkFactor
    if ($Scenario -ne 'prijave' -and $workFactor -ne 11) {
        Add-Warning "PasswordHashing:WorkFactor u appsettings.Stres.json servera je $workFactor, a ne 11: work factor je ostao promenjen posle talasa prijava. Vrati ga na 11 u Server/appsettings.Stres.json."
    }
    $instrumentationFolder = [string]$serverSettings.Instrumentation.Folder
    if (-not [System.IO.Path]::IsPathRooted($instrumentationFolder)) {
        $instrumentationFolder = Join-Path $serverBin $instrumentationFolder
    }
    if (Test-PortListening -Port $port) {
        throw "Port $port je već zauzet; Server ne može da se pokrene."
    }
    if ($Scenario -eq 'prijave') {
        Write-Step 'Build GeneratorPodataka (Release), za ponovno heširanje šifre stres brokera'
        Invoke-DotnetBuild -Project $generatorProject
    }

    $qualifier = $null
    if ($Scenario -eq 'skaliranje') { $qualifier = $Size }
    if ($Scenario -eq 'prijave') { $qualifier = "wf$workFactor" }
    $suffix = "_$Scenario"
    if ($null -ne $qualifier) { $suffix += "_$qualifier" }
    $suffix += "_$($Label)_r$Repetition"

    New-Item -ItemType Directory -Force -Path $resultsRoot | Out-Null
    $workFolder = Join-Path $resultsRoot ('_in-progress_' + $scriptStarted.ToString('yyyyMMdd-HHmmss', $Invariant) + $suffix + $noInstrumentationSuffix)
    New-Item -ItemType Directory -Path $workFolder | Out-Null
    Start-Transcript -Path (Join-Path $workFolder 'console-log.txt') | Out-Null
    $transcriptStarted = $true
    foreach ($warning in $warnings) { Write-Host "Upozorenje iz provere: $warning" }

    Write-Step "Vraćanje backup-a $Size (RestoreBackup.sql)"
    $restore = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'RestoreBackup.sql') -Variables @{ Velicina = $Size }
    Format-DataTableText $restore.Tables[0] | ForEach-Object { Write-Host "  $_" }
    $restoreResult = (ConvertTo-PlainObject $restore.Tables[0])[0]

    if ($Scenario -eq 'prijave') {
        Write-Step "Ponovno heširanje šifre stres brokera sa work factor-om $workFactor (iz appsettings.Stres.json servera)"
        & $generatorExe --rehash-stress --work-factor $workFactor | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "GeneratorPodataka --rehash-stress nije uspeo (izlazni kôd $LASTEXITCODE)."
        }
    }

    Write-Step "PrepareForMeasurement.sql (QueryStore=$QueryStore)"
    $prepare = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'PrepareForMeasurement.sql') -Variables @{ QueryStore = $QueryStore }
    Format-DataTableText $prepare.Tables[0] | ForEach-Object { Write-Host "  $_" }
    $prepareResult = (ConvertTo-PlainObject $prepare.Tables[0])[0]

    if ($NoInstrumentation) {
        Write-Step 'Isključivanje instrumentacije (-NoInstrumentation)'
        $script:settingsOriginalTimeUtc = [System.IO.File]::GetLastWriteTimeUtc($serverSettingsPath)
        $script:settingsOriginalBytes = [System.IO.File]::ReadAllBytes($serverSettingsPath)
        $serverSettings.Instrumentation.Enabled = $false
        Write-Utf8File -Path $serverSettingsPath -Lines @(($serverSettings | ConvertTo-Json -Depth 10))
        $writtenSettings = Get-Content -LiteralPath $serverSettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($writtenSettings.Instrumentation.Enabled -ne $false) {
            throw "Instrumentation:Enabled nije postavljen na false u $serverSettingsPath."
        }
        Write-Host "Instrumentation:Enabled = false u $serverSettingsPath (privremeno; Server/appsettings.Stres.json se ne menja)."
    }

    Write-Step 'Slobodna fizička memorija'
    $freeMemoryAtStartMB = Get-FreeMemoryMB
    Write-Host "Slobodno pre pokretanja servera: $freeMemoryAtStartMB MB"
    if ($freeMemoryAtStartMB -lt $MinFreeMemoryAtStartMB) {
        Add-Warning "Pre pokretanja servera slobodno je $freeMemoryAtStartMB MB fizičke memorije, manje od $MinFreeMemoryAtStartMB MB. Zatvori programe ili restartuj računar pre merenja."
    }

    Write-Step 'Pokretanje Servera (--stres --start)'
    $instrumentationBefore = @()
    if (Test-Path -LiteralPath $instrumentationFolder) {
        $instrumentationBefore = @(Get-ChildItem -LiteralPath $instrumentationFolder -File | ForEach-Object { $_.FullName })
    }
    $serverProcess = Start-Process -FilePath $serverExe -ArgumentList '--stres --start' -WorkingDirectory $serverBin -PassThru
    [void]$serverProcess.Handle
    $serverStarted = Get-Date
    $deadline = $serverStarted.AddSeconds($ServerStartTimeoutSec)
    while (-not (Test-PortListening -Port $port)) {
        if ($serverProcess.HasExited) { throw "Server se zatvorio pri pokretanju (izlazni kôd $($serverProcess.ExitCode))." }
        if ((Get-Date) -gt $deadline) { throw "Server ne sluša na portu $port ni posle $ServerStartTimeoutSec s; proveri poruku u prozoru servera." }
        Start-Sleep -Milliseconds 250
    }
    Write-Host "Server (PID $($serverProcess.Id)) sluša na portu $port."

    Write-Step 'Prikupljanje: dotnet-counters i SQL brojači'
    $countersCsv = Join-Path $workFolder 'dotnet-counters.csv'
    $countersLog = Join-Path $workFolder 'dotnet-counters-output.txt'
    $countersErrorLog = Join-Path $workFolder 'dotnet-counters-error.txt'
    $countersArguments = "collect --process-id $($serverProcess.Id) --counters System.Runtime --format csv --refresh-interval 1 --output `"$countersCsv`""
    $countersProcess = Start-Process -FilePath $countersExe -ArgumentList $countersArguments -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $countersLog -RedirectStandardError $countersErrorLog
    [void]$countersProcess.Handle
    Start-Sleep -Seconds 2
    if ($countersProcess.HasExited) {
        $details = (Get-Content -LiteralPath $countersLog, $countersErrorLog -ErrorAction SilentlyContinue) -join ' '
        throw "dotnet-counters se odmah zatvorio (izlazni kôd $($countersProcess.ExitCode)): $details"
    }
    Write-Host "dotnet-counters (PID $($countersProcess.Id)) -> dotnet-counters.csv"

    $counterBatches = Read-SqlBatches -Path (Join-Path $SqlScriptsFolder 'SqlCounters.sql')
    $setupBatches = @($counterBatches | Select-Object -First ($counterBatches.Count - 1))
    $sampleBatch = $counterBatches[$counterBatches.Count - 1]
    $sqlCountersCsv = Join-Path $workFolder 'sql-counters.csv'
    $sync = [hashtable]::Synchronized(@{
            Stop    = $false
            Samples = 0
            Errors  = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
        })
    $loop = [PowerShell]::Create()
    [void]$loop.AddScript($sqlCountersLoop.ToString())
    foreach ($argument in @($sync, (New-SqlConnectionString -Instance $SqlInstance), $setupBatches, $sampleBatch, $sqlCountersCsv,
            $sqlServerPid, $serverProcess.Id, $SampleIntervalSec, [Environment]::ProcessorCount)) {
        [void]$loop.AddArgument($argument)
    }
    $loopHandle = $loop.BeginInvoke()
    $deadline = (Get-Date).AddSeconds(30)
    while ([int]$sync.Samples -lt 1) {
        if ($sync.Errors.Count -gt 0) { throw "SQL brojači ne rade: $($sync.Errors[0])" }
        if ($loopHandle.IsCompleted -or (Get-Date) -gt $deadline) { throw 'SQL brojači nisu upisali prvi red.' }
        Start-Sleep -Milliseconds 200
    }
    Write-Host "SQL brojači svakih $SampleIntervalSec s -> sql-counters.csv"

    $loadTesterArguments = New-Object System.Collections.Generic.List[string]
    $loadTesterArguments.AddRange([string[]]@('--scenario', $Scenario, '--repetition', [string]$Repetition, '--label', $Label))
    if ($Scenario -eq 'skaliranje') {
        $loadTesterArguments.AddRange([string[]]@('--size', $Size))
    }
    elseif ($Size -ne '50k') {
        $loadTesterArguments.AddRange([string[]]@('--manifest', "stres\manifest\manifest-$Size.json"))
    }
    if ($Scenario -eq 'prijave') { $loadTesterArguments.AddRange([string[]]@('--wf-label', [string]$workFactor)) }
    if ($Quick) { $loadTesterArguments.Add('--quick') }
    if ($DurationMin -gt 0) { $loadTesterArguments.AddRange([string[]]@('--duration-min', [string]$DurationMin)) }
    if ([string]::IsNullOrWhiteSpace($ServerAddress)) {
        $defaultAddress = Get-DefaultServerAddress
        $ServerAddress = $defaultAddress.Address
        if ($defaultAddress.ActiveWireless.Count -gt 0) {
            Add-Warning "Uz žičani adapter $($defaultAddress.Adapter) aktivan je i bežični adapter ($($defaultAddress.ActiveWireless -join ', ')); isključi Wi-Fi tokom merenja."
        }
    }
    $remoteCommand = '.\LoadTester.exe ' + ($loadTesterArguments -join ' ') + " --address $ServerAddress"
    $localCommand = 'dotnet run -c Release --project LoadTester -- ' + ($loadTesterArguments -join ' ')

    $promptTime = Get-Date
    Write-Step 'Merenje je spremno'
    Write-Host 'Na računaru B, iz foldera LoadTester-a, pokreni:'
    Write-Host ''
    Write-Host "    $remoteCommand" -ForegroundColor Green
    Write-Host ''
    Write-Host 'Proba na ovom računaru, iz foldera Projektovanje-Softvera:'
    Write-Host "    $localCommand"
    Write-Host ''
    $answer = Read-Host 'Kad se LoadTester završi, pritisni Enter (ili nalepi naziv foldera rezultata sa B, pa Enter)'
    $enterTime = Get-Date

    Write-Step 'Zaustavljanje Servera (CloseMainWindow)'
    $stopMethod = 'CloseMainWindow'
    if ($serverProcess.HasExited) {
        $stopMethod = 'exited-before-stop'
        Add-Warning "Server se ugasio pre kraja merenja (izlazni kôd $($serverProcess.ExitCode))."
    }
    else {
        $closeDeadline = (Get-Date).AddSeconds($ServerCloseTimeoutSec)
        while (-not $serverProcess.HasExited -and (Get-Date) -lt $closeDeadline) {
            $serverProcess.Refresh()
            [void]$serverProcess.CloseMainWindow()
            [void]$serverProcess.WaitForExit(1000)
        }
        if (-not $serverProcess.HasExited) {
            $stopMethod = 'Stop-Process'
            Add-Warning "Server se nije zatvorio za $ServerCloseTimeoutSec s posle CloseMainWindow, zaustavljen je sa Stop-Process; poslednji redovi instrumentacije mogu da nedostaju."
            Stop-Process -Id $serverProcess.Id -Force
            [void]$serverProcess.WaitForExit(10000)
        }
    }
    $serverStopped = Get-Date
    $serverExitCode = $null
    if ($serverProcess.HasExited) { $serverExitCode = $serverProcess.ExitCode }
    Write-Host "Server je zatvoren ($stopMethod, izlazni kôd $serverExitCode)."
    Restore-ServerSettings

    Write-Step 'Zaustavljanje prikupljanja'
    $countersStopMethod = 'target-exited'
    if (-not $countersProcess.WaitForExit($CountersExitTimeoutSec * 1000)) {
        $countersStopMethod = 'Stop-Process'
        Add-Warning "dotnet-counters se nije zatvorio $CountersExitTimeoutSec s posle servera, zaustavljen je sa Stop-Process."
        Stop-Process -Id $countersProcess.Id -Force
        [void]$countersProcess.WaitForExit(5000)
    }
    $countersExitCode = $null
    if ($countersProcess.HasExited) { $countersExitCode = $countersProcess.ExitCode }
    if (-not (Test-Path -LiteralPath $countersCsv)) {
        Add-Warning 'dotnet-counters nije napravio dotnet-counters.csv.'
    }

    $sync.Stop = $true
    if (-not $loopHandle.AsyncWaitHandle.WaitOne(60000)) {
        Add-Warning 'Petlja SQL brojača se nije zaustavila za 60 s.'
        $loop.Stop()
    }
    else {
        $loop.EndInvoke($loopHandle) | Out-Null
    }
    foreach ($loopError in $loop.Streams.Error) { $sync.Errors.Add($loopError.ToString()) | Out-Null }
    $sqlCounterErrors = @($sync.Errors | ForEach-Object { [string]$_ })
    if ($sqlCounterErrors.Count -gt 0) {
        Add-Warning "SQL brojači su imali $($sqlCounterErrors.Count) grešaka (u metadata.json, sqlCounters.errors)."
    }
    $loop.Dispose()
    $loop = $null
    Write-Host "SQL brojači: $($sync.Samples) redova."

    $sqlCounterRows = @(Import-Csv -LiteralPath $sqlCountersCsv)
    $minFreeMemoryMB = [long]($sqlCounterRows | ForEach-Object { [long]$_.freeMemoryMB } | Measure-Object -Minimum).Minimum
    Write-Host "Najmanja slobodna fizička memorija tokom merenja: $minFreeMemoryMB MB"
    if ($minFreeMemoryMB -lt $MinFreeMemoryDuringRunMB) {
        Add-Warning "Slobodna fizička memorija je tokom merenja pala na $minFreeMemoryMB MB, manje od $MinFreeMemoryDuringRunMB MB. Ponovi merenje."
    }
    if (Test-PlanCacheDrop -Rows $sqlCounterRows -Limit $PlanCacheDropLimit) {
        Add-Warning 'SQL Server je tokom merenja brisao keš planova; proveri slobodnu memoriju i ponovi merenje.'
    }

    Write-Step 'QueryStoreExport.sql'
    $queryStoreExport = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'QueryStoreExport.sql') -Quiet
    Export-DataTablesCsv -Tables $queryStoreExport.Tables -Path (Join-Path $workFolder 'query-store.csv')
    $queryStoreRows = 0
    foreach ($table in $queryStoreExport.Tables) { $queryStoreRows += $table.Rows.Count }
    Write-Host "query-store.csv: $queryStoreRows redova."

    $integrityViolations = $null
    if ($Scenario -eq 'konkurentno') {
        Write-Step 'IntegrityCheck.sql'
        $integrity = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'IntegrityCheck.sql')
        $integrityViolations = 0
        foreach ($row in $integrity.Tables[0].Rows) { $integrityViolations += [int]$row['BrojPrekrsaja'] }
        $integrityLines = New-Object System.Collections.Generic.List[string]
        $integrityLines.AddRange([string[]](Format-DataTableText $integrity.Tables[0]))
        $integrityLines.Add('')
        $integrityLines.AddRange([string[]]$integrity.Messages)
        Write-Utf8File -Path (Join-Path $workFolder 'integrity-check.txt') -Lines $integrityLines.ToArray()
        Write-Host "integrity-check.txt: $integrityViolations prekršaja."
    }

    Write-Step 'Fajlovi instrumentacije'
    $instrumentationFiles = Move-NewInstrumentationFiles
    $measurementFiles = @($instrumentationFiles | Where-Object { $_.Name -like 'measurements-*.csv' })
    $stateFiles = @($instrumentationFiles | Where-Object { $_.Name -like 'server-state-*.csv' })
    if ($NoInstrumentation) {
        if ($instrumentationFiles.Count -gt 0) {
            Add-Warning "Instrumentacija je isključena (-NoInstrumentation), a server je napravio $($instrumentationFiles.Count) fajlova instrumentacije."
        }
    }
    elseif ($measurementFiles.Count -ne 1 -or $stateFiles.Count -ne 1) {
        Add-Warning "Očekivan je po jedan measurements-*.csv i server-state-*.csv, a nađeno je $($measurementFiles.Count) i $($stateFiles.Count)."
    }
    foreach ($emptyLog in @($countersLog, $countersErrorLog)) {
        if ((Test-Path -LiteralPath $emptyLog) -and (Get-Item -LiteralPath $emptyLog).Length -eq 0) {
            Remove-Item -LiteralPath $emptyLog
        }
    }

    $folderName = $null
    $folderNameSource = 'A'
    $namePattern = '^\d{8}-\d{6}' + [regex]::Escape($suffix) + '$'
    $answer = ([string]$answer).Trim().Trim('"')
    if ($answer.Length -gt 0) {
        $pasted = Split-Path -Leaf $answer.TrimEnd('\', '/')
        if ($pasted -match $namePattern) {
            $folderName = $pasted
            $folderNameSource = 'B'
        }
        else {
            Add-Warning "Naziv '$pasted' ne odgovara merenju (očekivan je oblik yyyyMMdd-HHmmss$suffix); koristi se vreme sa računara A."
        }
    }
    if ($null -eq $folderName -and (Test-Path -LiteralPath $localLoadTesterResults)) {
        $promptSecond = $promptTime.AddTicks(-($promptTime.Ticks % [TimeSpan]::TicksPerSecond))
        $localRuns = @(Get-ChildItem -LiteralPath $localLoadTesterResults -Directory |
                Where-Object { $_.Name -match $namePattern -and (Get-RunTimestamp $_.Name) -ge $promptSecond -and (Get-RunTimestamp $_.Name) -le $enterTime })
        if ($localRuns.Count -eq 1) {
            $folderName = $localRuns[0].Name
            $folderNameSource = 'local-LoadTester'
            Write-Host "Naziv preuzet od lokalnog LoadTester-a: $($localRuns[0].FullName)"
        }
    }
    if ($null -eq $folderName) {
        $folderName = $promptTime.ToString('yyyyMMdd-HHmmss', $Invariant) + $suffix
    }
    $folderName += $noInstrumentationSuffix

    $finalFolder = Join-Path $resultsRoot $folderName
    if (Test-Path -LiteralPath $finalFolder) {
        Add-Warning "Folder $finalFolder već postoji; rezultati ostaju u $workFolder."
        $finalFolder = $workFolder
    }

    $configuration = $serverSettings
    [void]$configuration.PSObject.Properties.Remove('ConnectionStrings')
    $computer = Get-CimInstance -ClassName Win32_ComputerSystem
    $processors = @(Get-CimInstance -ClassName Win32_Processor)
    $os = Get-CimInstance -ClassName Win32_OperatingSystem
    $physicalCores = 0
    foreach ($processor in $processors) { $physicalCores += [int]$processor.NumberOfCores }

    $metadataPath = Join-Path $workFolder 'metadata.json'
    $metadata = [ordered]@{
        tool              = 'stres/Start-Measurement.ps1'
        gitHash           = Get-GitHash
        folderName        = $folderName
        folderNameSource  = $folderNameSource
        scenario          = $Scenario
        repetition        = $Repetition
        label             = $Label
        size              = $Size
        qualifier         = $qualifier
        wfLabel           = $(if ($Scenario -eq 'prijave') { $workFactor } else { $null })
        quick             = [bool]$Quick
        durationMin       = $(if ($DurationMin -gt 0) { $DurationMin } else { $null })
        queryStore        = $QueryStore
        instrumentation   = -not $NoInstrumentation
        loadTesterCommand = [ordered]@{ remote = $remoteCommand; local = $localCommand }
        timesUtc          = [ordered]@{
            scriptStarted    = Format-Utc $scriptStarted
            serverStarted    = Format-Utc $serverStarted
            loadTesterPrompt = Format-Utc $promptTime
            enterPressed     = Format-Utc $enterTime
            serverStopped    = Format-Utc $serverStopped
            finished         = Format-Utc (Get-Date)
        }
        server            = [ordered]@{
            exePath        = $serverExe
            arguments      = '--stres --start'
            processId      = $serverProcess.Id
            stopMethod     = $stopMethod
            exitCode       = $serverExitCode
            settingsFile   = 'appsettings.Stres.json'
            configuration  = $configuration
            instrumentation = @($instrumentationFiles | ForEach-Object { $_.Name })
        }
        database          = [ordered]@{
            instance            = $SqlInstance
            name                = $StressDatabase
            backup              = "Stres_$Size.bak"
            restore             = $restoreResult
            prepare             = $prepareResult
            integrityViolations = $integrityViolations
        }
        sqlServer         = $sqlInfo
        machine           = [ordered]@{
            name          = $env:COMPUTERNAME
            os            = "$($os.Caption) $($os.Version)"
            processor     = (@($processors | ForEach-Object { ([string]$_.Name).Trim() }) -join '; ')
            logicalCores  = [Environment]::ProcessorCount
            physicalCores = $physicalCores
            ramB          = [long]$computer.TotalPhysicalMemory
            ramGB         = [math]::Round([double]$computer.TotalPhysicalMemory / 1GB, 1)
            powerPlan     = $powerPlan
            freeMemoryAtStartMB = $freeMemoryAtStartMB
            minFreeMemoryMB     = $minFreeMemoryMB
        }
        dotnetCounters    = [ordered]@{
            path       = $countersExe
            version    = $countersVersion
            arguments  = $countersArguments.Replace($workFolder, '.')
            stopMethod = $countersStopMethod
            exitCode   = $countersExitCode
        }
        sqlCounters       = [ordered]@{
            intervalSec     = $SampleIntervalSec
            samples         = [int]$sync.Samples
            sqlServerPid    = $sqlServerPid
            errors          = $sqlCounterErrors
        }
        files             = @()
        warnings          = @($warnings)
    }
    $metadata.files = @((Get-ChildItem -LiteralPath $workFolder -File | ForEach-Object { $_.Name }) + 'metadata.json' | Sort-Object -Unique)
    Write-Utf8File -Path $metadataPath -Lines @(($metadata | ConvertTo-Json -Depth 8))

    Write-Step 'Gotovo'
    $completed = $true
    Stop-Transcript | Out-Null
    $transcriptStarted = $false
    if ($finalFolder -ne $workFolder) {
        Rename-Item -LiteralPath $workFolder -NewName $folderName
    }
    Write-Host "Rezultati: $finalFolder"
    Get-ChildItem -LiteralPath $finalFolder -File | ForEach-Object { Write-Host ('  {0,-45} {1,12:N0} B' -f $_.Name, $_.Length) }
    if ($warnings.Count -gt 0) {
        Write-Host ''
        Write-Host "Upozorenja ($($warnings.Count)):" -ForegroundColor Yellow
        foreach ($warning in $warnings) { Write-Host "  - $warning" -ForegroundColor Yellow }
    }
}
catch {
    Write-Host "GREŠKA: $(Get-InnerMessage $_.Exception)" -ForegroundColor Red
    throw
}
finally {
    if (-not $completed) {
        if ($null -ne $sync) { $sync.Stop = $true }
        if ($null -ne $serverProcess -and -not $serverProcess.HasExited) {
            $serverProcess.Refresh()
            [void]$serverProcess.CloseMainWindow()
            if (-not $serverProcess.WaitForExit($ServerCloseTimeoutSec * 1000)) {
                Stop-Process -Id $serverProcess.Id -Force -ErrorAction SilentlyContinue
            }
        }
        try { Restore-ServerSettings }
        catch { Write-Warn "Izvorni $serverSettingsPath nije vraćen: $($_.Exception.Message). Obriši ga i ponovo pokreni build Servera." }
        if ($null -ne $countersProcess -and -not $countersProcess.HasExited) {
            if (-not $countersProcess.WaitForExit($CountersExitTimeoutSec * 1000)) {
                Stop-Process -Id $countersProcess.Id -Force -ErrorAction SilentlyContinue
            }
        }
        if ($null -ne $loop) {
            if ($null -ne $loopHandle) { [void]$loopHandle.AsyncWaitHandle.WaitOne(60000) }
            $loop.Dispose()
        }
        if ($null -ne $workFolder) {
            try { [void](Move-NewInstrumentationFiles) } catch { Write-Warn "Fajlovi instrumentacije nisu premešteni: $($_.Exception.Message)" }
        }
        if ($transcriptStarted) { Stop-Transcript | Out-Null }
        if ($null -ne $workFolder) {
            Write-Warn "Merenje nije završeno. Delimični fajlovi su u $workFolder."
        }
    }
    Restore-ConsoleEncoding $previousEncoding
}
