[CmdletBinding()]
param(
    [ValidateSet('1k', '10k', '50k', '200k')]
    [string[]]$Sizes = @('1k', '10k', '50k', '200k'),
    [string]$SqlInstance = 'THINKVEKS\STRES'
)

. (Join-Path $PSScriptRoot 'StressTools.ps1')

$previousEncoding = Use-Utf8Console
try {
    $generatorProject = Join-Path $ProjectRoot 'GeneratorPodataka\GeneratorPodataka.csproj'
    $generatorExe = Join-Path $ProjectRoot 'GeneratorPodataka\bin\Release\net8.0\GeneratorPodataka.exe'
    $generatorSettings = Join-Path $ProjectRoot 'GeneratorPodataka\appsettings.json'

    $settings = Get-Content -LiteralPath $generatorSettings -Raw -Encoding UTF8 | ConvertFrom-Json
    $builder = New-Object System.Data.Common.DbConnectionStringBuilder
    $builder.set_ConnectionString([string]$settings.ConnectionStrings.SeminarskiSoftveri)
    $generatorInstance = $null
    foreach ($key in @('Data Source', 'Server', 'Address', 'Addr', 'Network Address')) {
        if ($builder.ContainsKey($key)) { $generatorInstance = [string]$builder[$key] }
    }
    if ($generatorInstance -ne $SqlInstance) {
        throw "GeneratorPodataka piše na instancu $generatorInstance (appsettings.json), a skripta radi sa $SqlInstance. Uskladi -SqlInstance sa podešavanjem generatora."
    }

    Write-Step 'Servis SQL Servera'
    Start-SqlInstanceService -Instance $SqlInstance

    $orderedSizes = @($AllSizes | Where-Object { $Sizes -contains $_ })
    $total = [System.Diagnostics.Stopwatch]::StartNew()
    $summary = New-Object System.Collections.Generic.List[object]

    Write-Step 'Build GeneratorPodataka (Release)'
    Invoke-DotnetBuild -Project $generatorProject

    foreach ($size in $orderedSizes) {
        $timer = [System.Diagnostics.Stopwatch]::StartNew()
        $ticketCount = Get-SizeTicketCount $size

        Write-Step "$($size): CreateStressDatabase.sql"
        $result = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'CreateStressDatabase.sql')
        foreach ($table in $result.Tables) { Format-DataTableText $table | ForEach-Object { Write-Host "  $_" } }

        Write-Step "$($size): GeneratorPodataka --karata $ticketCount"
        & $generatorExe --karata $ticketCount | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "GeneratorPodataka nije uspeo za $size (izlazni kôd $LASTEXITCODE)."
        }

        Write-Step "$($size): IntegrityCheck.sql"
        $check = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'IntegrityCheck.sql')
        $violations = 0
        foreach ($row in $check.Tables[0].Rows) { $violations += [int]$row['BrojPrekrsaja'] }
        if ($violations -ne 0) {
            Format-DataTableText $check.Tables[0] | ForEach-Object { Write-Host "  $_" }
            throw "Provera ispravnosti za $size je našla $violations prekršaja; backup nije napravljen."
        }

        Write-Step "$($size): CreateBackup.sql"
        $backup = Invoke-SqlScript -Instance $SqlInstance -Path (Join-Path $SqlScriptsFolder 'CreateBackup.sql') -Variables @{ Velicina = $size }
        $backupPath = ($backup.Messages | Where-Object { $_ -like 'Backup je napravljen:*' } | Select-Object -Last 1)
        if ($null -ne $backupPath) { $backupPath = $backupPath.Substring('Backup je napravljen:'.Length).Trim() }

        $timer.Stop()
        $summary.Add([pscustomobject]@{
                Velicina = $size
                Karata   = $ticketCount
                Trajanje = '{0:0.0} s' -f $timer.Elapsed.TotalSeconds
                Backup   = $backupPath
                Manifest = Join-Path $ManifestFolder "manifest-$size.json"
            })
    }

    $total.Stop()
    Write-Step ('Gotovo za {0:0.0} s' -f $total.Elapsed.TotalSeconds)
    $summary | Format-Table -AutoSize | Out-Host

    $changed = Invoke-Git @('status', '--porcelain', '--', 'stres/manifest')
    if ($changed.ExitCode -eq 0) {
        if ($changed.Output.Count -gt 0) {
            Write-Warn 'Manifesti su se promenili u odnosu na git. Isti seed daje iste manifeste, pa proveri razlog pre commit-a:'
            $changed.Output | ForEach-Object { Write-Host "  $_" }
        }
        else {
            Write-Host 'Manifesti su isti kao u git-u.'
        }
    }
}
finally {
    Restore-ConsoleEncoding $previousEncoding
}
