Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$script:StressFolder = $PSScriptRoot
$script:ProjectRoot = Split-Path -Parent $PSScriptRoot
$script:SqlScriptsFolder = Join-Path (Split-Path -Parent $script:ProjectRoot) 'db\stres'
$script:ManifestFolder = Join-Path $PSScriptRoot 'manifest'
$script:StressDatabase = 'Seminarski-Softveri_Stres'
$script:DefaultSqlInstance = 'THINKVEKS\STRES'
$script:AllSizes = @('1k', '10k', '50k', '200k')
$script:Invariant = [System.Globalization.CultureInfo]::InvariantCulture
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Write-Step {
    param([Parameter(Mandatory)][string]$Text)
    Write-Host ''
    Write-Host "== $Text" -ForegroundColor Cyan
}

function Write-Warn {
    param([Parameter(Mandatory)][string]$Text)
    Write-Host "UPOZORENJE: $Text" -ForegroundColor Yellow
}

function Get-SizeTicketCount {
    param([Parameter(Mandatory)][string]$Size)
    switch ($Size) {
        '1k' { return 1000 }
        '10k' { return 10000 }
        '50k' { return 50000 }
        '200k' { return 200000 }
    }
    throw "Nepoznata veličina: $Size."
}

function New-SqlConnectionString {
    param(
        [Parameter(Mandatory)][string]$Instance,
        [string]$Database = 'master'
    )
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $Instance
    $builder['Initial Catalog'] = $Database
    $builder['Integrated Security'] = $true
    $builder['Pooling'] = $false
    $builder['Connect Timeout'] = 30
    $builder['Application Name'] = 'PreprodajaKarata-StressScripts'
    return $builder.ConnectionString
}

function Read-SqlBatches {
    param(
        [Parameter(Mandatory)][string]$Path,
        [hashtable]$Variables = @{}
    )
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "SQL skripta ne postoji: $Path"
    }
    $text = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
    foreach ($name in $Variables.Keys) {
        $text = $text.Replace('$(' + $name + ')', [string]$Variables[$name])
    }
    $undefined = [regex]::Match($text, '\$\(([A-Za-z_][A-Za-z0-9_]*)\)')
    if ($undefined.Success) {
        throw "Promenljiva '$($undefined.Groups[1].Value)' nije zadata za skriptu $([System.IO.Path]::GetFileName($Path))."
    }
    $batches = New-Object System.Collections.Generic.List[string]
    $current = New-Object System.Text.StringBuilder
    foreach ($line in ($text -split "\r?\n")) {
        if ($line -match '^\s*GO\s*$') {
            if ($current.ToString().Trim().Length -gt 0) { $batches.Add($current.ToString()) }
            [void]$current.Clear()
        }
        else {
            [void]$current.AppendLine($line)
        }
    }
    if ($current.ToString().Trim().Length -gt 0) { $batches.Add($current.ToString()) }
    return , $batches.ToArray()
}

function Invoke-SqlScript {
    param(
        [Parameter(Mandatory)][string]$Instance,
        [Parameter(Mandatory)][string]$Path,
        [hashtable]$Variables = @{},
        [int]$TimeoutSec = 0,
        [switch]$Quiet
    )
    $batches = Read-SqlBatches -Path $Path -Variables $Variables
    return Invoke-SqlBatches -Instance $Instance -Batches $batches -TimeoutSec $TimeoutSec -Quiet:$Quiet -Name ([System.IO.Path]::GetFileName($Path))
}

function Get-InnerMessage {
    param([Parameter(Mandatory)][System.Exception]$Exception)
    $current = $Exception
    while ($current -is [System.Management.Automation.MethodInvocationException] -and $null -ne $current.InnerException) {
        $current = $current.InnerException
    }
    return $current.Message
}

function Invoke-SqlBatches {
    param(
        [Parameter(Mandatory)][string]$Instance,
        [Parameter(Mandatory)][string[]]$Batches,
        [int]$TimeoutSec = 0,
        [switch]$Quiet,
        [string]$Name = 'upit'
    )
    $messages = New-Object System.Collections.Generic.List[string]
    $tables = New-Object System.Collections.Generic.List[System.Data.DataTable]
    $print = -not $Quiet
    $handler = [System.Data.SqlClient.SqlInfoMessageEventHandler] {
        param($sender, $eventArgs)
        foreach ($sqlError in $eventArgs.Errors) {
            if ($sqlError.Number -eq 5701 -or $sqlError.Number -eq 5703) { continue }
            $messages.Add($sqlError.Message)
            if ($print) { Write-Host "  $($sqlError.Message)" }
        }
    }.GetNewClosure()

    $connection = New-Object System.Data.SqlClient.SqlConnection (New-SqlConnectionString -Instance $Instance)
    $connection.add_InfoMessage($handler)
    try {
        $connection.Open()
        $index = 0
        foreach ($batch in $Batches) {
            $index++
            $command = $connection.CreateCommand()
            $command.CommandText = $batch
            $command.CommandTimeout = $TimeoutSec
            try {
                $reader = $command.ExecuteReader()
                try {
                    while (-not $reader.IsClosed) {
                        if ($reader.FieldCount -gt 0) {
                            $table = New-Object System.Data.DataTable
                            $table.Load($reader)
                            $tables.Add($table)
                        }
                        elseif (-not $reader.NextResult()) {
                            break
                        }
                    }
                }
                finally {
                    $reader.Dispose()
                }
            }
            catch {
                throw "Greška u $Name (paket $index od $($Batches.Count)): $(Get-InnerMessage $_.Exception)"
            }
            finally {
                $command.Dispose()
            }
        }
    }
    finally {
        $connection.Dispose()
    }
    return [pscustomobject]@{
        Tables   = $tables.ToArray()
        Messages = $messages.ToArray()
    }
}

function ConvertTo-InvariantText {
    param($Value)
    if ($null -eq $Value -or $Value -is [System.DBNull]) { return '' }
    if ($Value -is [datetime]) { return $Value.ToString('yyyy-MM-ddTHH:mm:ss.fff', $script:Invariant) }
    if ($Value -is [byte[]]) { return '0x' + [System.BitConverter]::ToString($Value).Replace('-', '') }
    if ($Value -is [System.IFormattable]) { return $Value.ToString($null, $script:Invariant) }
    return [string]$Value
}

function ConvertTo-CsvField {
    param([string]$Text)
    if ($Text -match '[",\r\n]') { return '"' + $Text.Replace('"', '""') + '"' }
    return $Text
}

function Export-DataTablesCsv {
    param(
        [Parameter(Mandatory)][System.Data.DataTable[]]$Tables,
        [Parameter(Mandatory)][string]$Path
    )
    $lines = New-Object System.Collections.Generic.List[string]
    $columns = @($Tables[0].Columns | ForEach-Object { $_.ColumnName })
    $lines.Add(($columns | ForEach-Object { ConvertTo-CsvField $_ }) -join ',')
    foreach ($table in $Tables) {
        $names = @($table.Columns | ForEach-Object { $_.ColumnName })
        if (($names -join ',') -ne ($columns -join ',')) {
            throw "Skupovi redova nemaju iste kolone, ne mogu u isti CSV: $Path"
        }
        foreach ($row in $table.Rows) {
            $fields = foreach ($column in $columns) { ConvertTo-CsvField (ConvertTo-InvariantText $row[$column]) }
            $lines.Add($fields -join ',')
        }
    }
    [System.IO.File]::WriteAllLines($Path, $lines, $script:Utf8NoBom)
}

function Format-DataTableText {
    param([Parameter(Mandatory)][System.Data.DataTable]$Table)
    $lines = New-Object System.Collections.Generic.List[string]
    $columns = @($Table.Columns | ForEach-Object { $_.ColumnName })
    $lines.Add($columns -join '|')
    foreach ($row in $Table.Rows) {
        $values = foreach ($column in $columns) { (ConvertTo-InvariantText $row[$column]) -replace '\r?\n', ' ' }
        $lines.Add($values -join '|')
    }
    return $lines.ToArray()
}

function ConvertTo-PlainObject {
    param([Parameter(Mandatory)][System.Data.DataTable]$Table)
    $result = foreach ($row in $Table.Rows) {
        $item = [ordered]@{}
        foreach ($column in $Table.Columns) {
            $value = $row[$column.ColumnName]
            if ($value -is [System.DBNull]) { $value = $null }
            elseif ($value -is [datetime]) { $value = ConvertTo-InvariantText $value }
            $item[$column.ColumnName] = $value
        }
        [pscustomobject]$item
    }
    return , @($result)
}

function Get-SqlServiceName {
    param([Parameter(Mandatory)][string]$Instance)
    $parts = $Instance.Split('\')
    $machine = $parts[0]
    $localNames = @('.', 'localhost', '(local)', $env:COMPUTERNAME)
    if (-not ($localNames -contains $machine)) { return $null }
    if ($parts.Count -lt 2 -or $parts[1] -eq 'MSSQLSERVER') { return 'MSSQLSERVER' }
    return 'MSSQL$' + $parts[1]
}

function Start-SqlInstanceService {
    param(
        [Parameter(Mandatory)][string]$Instance,
        [int]$TimeoutSec = 60
    )
    $serviceName = Get-SqlServiceName -Instance $Instance
    if ($null -eq $serviceName) {
        Write-Host "Instanca $Instance nije na ovom računaru; servis se ne proverava."
        return
    }
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($null -eq $service) {
        throw "Servis $serviceName (instanca $Instance) ne postoji na ovom računaru."
    }
    if ($service.Status -eq 'Running') {
        Write-Host "Servis $serviceName radi."
        return
    }

    $manual = "Pokreni ga ručno: PowerShell kao administrator, pa Start-Service '$serviceName'; ili Services (services.msc), " +
        "odnosno Task Manager, kartica Services, desni klik na $serviceName, Start. Zatim pokreni skriptu ponovo."
    if ($service.Status -ne 'StartPending') {
        Write-Host "Servis $serviceName ne radi (stanje: $($service.Status)); pokrećem ga..."
        try {
            Start-Service -Name $serviceName -ErrorAction Stop -WarningAction SilentlyContinue
        }
        catch {
            $reason = $_.Exception.GetBaseException().Message
            throw "Servis SQL Servera $serviceName ne radi, a pokretanje nije uspelo (verovatno nema administratorskih prava): $reason $manual"
        }
    }

    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ($true) {
        $service.Refresh()
        if ($service.Status -eq 'Running') { break }
        if ((Get-Date) -gt $deadline) {
            throw "Servis $serviceName nije prešao u stanje Running za $TimeoutSec s (stanje: $($service.Status)). $manual"
        }
        Start-Sleep -Milliseconds 500
    }
    Write-Host "Servis $serviceName je pokrenut."
}

function Invoke-Git {
    param([Parameter(Mandatory)][string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    if ($null -eq (Get-Command git -ErrorAction SilentlyContinue)) {
        return [pscustomobject]@{ ExitCode = -1; Output = @() }
    }
    $output = & git -C $script:ProjectRoot @Arguments 2>$null
    return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = @($output) }
}

function Get-GitHash {
    $result = Invoke-Git @('describe', '--always', '--dirty', '--abbrev=40', '--exclude=*')
    if ($result.ExitCode -ne 0 -or $result.Output.Count -eq 0) { return 'unknown' }
    return ([string]$result.Output[0]).Trim()
}

function Invoke-DotnetBuild {
    param([Parameter(Mandatory)][string]$Project)
    Write-Host "dotnet build $Project -c Release"
    & dotnet build $Project -c Release -nologo -v minimal -nodeReuse:false -p:UseSharedCompilation=false | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Build projekta $Project nije uspeo (izlazni kôd $LASTEXITCODE)."
    }
}

function Use-Utf8Console {
    try {
        $previous = [Console]::OutputEncoding
        [Console]::OutputEncoding = $script:Utf8NoBom
        return $previous
    }
    catch {
        return $null
    }
}

function Restore-ConsoleEncoding {
    param($Previous)
    if ($null -ne $Previous) {
        try { [Console]::OutputEncoding = $Previous } catch { Write-Verbose $_.Exception.Message }
    }
}

function Write-Utf8File {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][AllowEmptyCollection()][AllowEmptyString()][string[]]$Lines
    )
    [System.IO.File]::WriteAllLines($Path, $Lines, $script:Utf8NoBom)
}
