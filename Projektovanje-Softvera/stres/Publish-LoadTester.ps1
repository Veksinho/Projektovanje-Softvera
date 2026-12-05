[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'StressTools.ps1')

$previousEncoding = Use-Utf8Console
try {
    Write-Step 'Provera git stanja'
    $gitHash = Get-GitHash
    if ($gitHash -eq 'unknown') {
        throw 'Git hash nije dostupan (git nije instaliran ili folder nije git repozitorijum).'
    }
    if ($gitHash.EndsWith('-dirty')) {
        throw "Radni folder ima izmene koje nisu u commit-u (git hash $gitHash). LoadTester se objavljuje samo iz čistog commit-a: commit-uj ili poništi izmene, pa pokreni skriptu ponovo."
    }
    $shortHash = ([string](Invoke-Git @('rev-parse', '--short', 'HEAD')).Output[0]).Trim()
    Write-Host "Commit: $gitHash"

    $publishRoot = Join-Path $ProjectRoot 'publish'
    $target = Join-Path $publishRoot "LoadTester-$shortHash"
    $zipPath = "$target.zip"
    if (Test-Path -LiteralPath $target) {
        Write-Host "Brišem prethodnu objavu istog commit-a: $target"
        Remove-Item -LiteralPath $target -Recurse -Force
    }
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null

    Write-Step 'dotnet publish LoadTester (Release, win-x64, self-contained)'
    $project = Join-Path $ProjectRoot 'LoadTester\LoadTester.csproj'
    & dotnet publish $project -c Release -r win-x64 --self-contained -o $target -nologo -v minimal -nodeReuse:false -p:UseSharedCompilation=false | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish nije uspeo (izlazni kôd $LASTEXITCODE)."
    }

    Write-Step 'Konfiguracija, manifesti i skripta za proveru mreže'
    Copy-Item -LiteralPath (Join-Path $ProjectRoot 'LoadTester\loadtester.json') -Destination $target -Force
    $targetStres = Join-Path $target 'stres'
    $targetManifests = Join-Path $targetStres 'manifest'
    New-Item -ItemType Directory -Force -Path $targetManifests | Out-Null
    $manifests = @(Get-ChildItem -LiteralPath $ManifestFolder -Filter 'manifest-*.json' -File)
    if ($manifests.Count -eq 0) {
        throw "U $ManifestFolder nema manifesta; pokreni New-StressDatabases.ps1."
    }
    foreach ($manifest in $manifests) {
        Copy-Item -LiteralPath $manifest.FullName -Destination $targetManifests
        Write-Host "  stres\manifest\$($manifest.Name)"
    }
    Copy-Item -LiteralPath (Join-Path $StressFolder 'Test-Network.ps1') -Destination $targetStres
    Copy-Item -LiteralPath (Join-Path $StressFolder 'README.md') -Destination $targetStres
    Write-Host '  loadtester.json, stres\Test-Network.ps1, stres\README.md'

    Write-Step 'Zip za prenos na računar B'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($target, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $true)

    $fileCount = @(Get-ChildItem -LiteralPath $target -Recurse -File).Count
    $zipSize = (Get-Item -LiteralPath $zipPath).Length
    Write-Step 'Gotovo'
    Write-Host "Folder: $target ($fileCount fajlova)"
    Write-Host ('Zip:    {0} ({1:N1} MB)' -f $zipPath, ($zipSize / 1MB))
    Write-Host ''
    Write-Host 'Na računaru B raspakuj zip, pa iz foldera LoadTester-a pokreni proveru mreže i scenario:'
    Write-Host "    cd LoadTester-$shortHash"
    Write-Host '    powershell -ExecutionPolicy Bypass -File .\stres\Test-Network.ps1 -ServerAddress <adresa racunara A>'
}
finally {
    Restore-ConsoleEncoding $previousEncoding
}
