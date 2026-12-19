<#
.SYNOPSIS
    Builds the delivery for another computer (lot 15): a self-contained installer, the user guide
    in PDF and the test songs, zipped for a USB key.
.DESCRIPTION
    1. Engine in Release (configure, build, ctest).
    2. App published self-contained for win-x64 (no .NET to install), with gt_engine.dll and the
       Visual C++ runtime next to it (app-local, no redistributable to install).
    3. First-start content next to the exe ("premier-demarrage"): the test songs of
       installer\morceaux and the FreePats notes (CC0) from %APPDATA%\GuitarTeacher\sons-freepats.
    4. Installer compiled by Inno Setup (installer\GuitarTeacher.iss).
    5. User guide: prive\livraison\mode-operatoire.html (kept out of the public repository) printed to PDF by Edge.
    6. Everything zipped in dist\.
    Run .\build.ps1 first: tests are its job.
.EXAMPLE
    .\tools\package.ps1
#>
[CmdletBinding()]
param(
    [string] $Version = '0.17.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
$publish = Join-Path $dist 'publish'
$date = Get-Date -Format 'yyyy-MM-dd'
$bundleName = "GuitarTeacher-$Version-cle-USB-$date"
$bundle = Join-Path $dist $bundleName

function Invoke-Step([string] $title, [scriptblock] $action) {
    Write-Host "`n=== $title ===" -ForegroundColor Cyan
    & $action
    if ($LASTEXITCODE -ne 0) { throw "$title failed (exit code $LASTEXITCODE)" }
}

. (Join-Path $root 'tools\enter-dev-shell.ps1')

Push-Location (Join-Path $root 'engine')
try {
    Invoke-Step 'Engine: configure' { cmake --preset x64-release }
    Invoke-Step 'Engine: build'     { cmake --build --preset x64-release }
    Invoke-Step 'Engine: tests'     { ctest --preset x64-release }
}
finally { Pop-Location }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force $publish | Out-Null

# The RID-specific publish builds into bin\Release\...\win-x64: a Release app already running from
# bin\Release does not lock it.
Invoke-Step 'App: publish' {
    dotnet publish (Join-Path $root 'app\App\GuitarTeacher.App.csproj') -c Release -r win-x64 --self-contained `
        -p:PublishReadyToRun=false -o $publish --nologo
}

Write-Host "`n=== Visual C++ runtime, first-start content ===" -ForegroundColor Cyan
$crt = Get-ChildItem (Join-Path $env:VCToolsRedistDir 'x64') -Directory -Filter 'Microsoft.VC*.CRT' | Select-Object -First 1
if (-not $crt) { throw "Visual C++ runtime not found under $env:VCToolsRedistDir" }
foreach ($dll in 'msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') {
    Copy-Item (Join-Path $crt.FullName $dll) $publish
}
foreach ($dll in 'gt_engine.dll', 'msvcp140.dll', 'vcruntime140.dll', 'GuitarTeacher.App.exe') {
    if (-not (Test-Path (Join-Path $publish $dll))) { throw "$dll missing from the published app" }
}
# Debug symbols and the tools' leftovers are not delivered.
Get-ChildItem $publish -Filter '*.pdb' -Recurse | Remove-Item

$seed = Join-Path $publish 'premier-demarrage'
New-Item -ItemType Directory -Force (Join-Path $seed 'morceaux'), (Join-Path $seed 'sons-freepats') | Out-Null
Copy-Item (Join-Path $root 'installer\morceaux\*') (Join-Path $seed 'morceaux')
$sounds = Join-Path $env:APPDATA 'GuitarTeacher\sons-freepats'
$wavs = Get-ChildItem $sounds -Filter '*.wav' -ErrorAction SilentlyContinue
if (-not $wavs) { throw "No FreePats notes in $sounds (see docs\lots\LOT-08.md to import them)" }
$wavs | Copy-Item -Destination (Join-Path $seed 'sons-freepats')
Write-Host "$((Get-ChildItem (Join-Path $seed 'morceaux')).Count) songs, $($wavs.Count) FreePats notes"

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }
Invoke-Step 'Installer' {
    & $iscc /Q "/DAppVersion=$Version" "/DPublishDir=$publish" "/DOutputDir=$dist" (Join-Path $root 'installer\GuitarTeacher.iss')
}
$setup = Join-Path $dist "GuitarTeacher-Setup-$Version.exe"

Write-Host "`n=== User guide (PDF) ===" -ForegroundColor Cyan
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
$guideHtml = Join-Path $root 'prive\livraison\mode-operatoire.html'
$guidePdf = Join-Path $dist 'mode-operatoire.pdf'
$edgeProfile = Join-Path $dist 'edge-profile'
$edgeProcess = Start-Process $edge -PassThru -Wait -WindowStyle Hidden -ArgumentList @(
    '--headless', '--disable-gpu', "--user-data-dir=`"$edgeProfile`"", '--no-pdf-header-footer',
    "--print-to-pdf=`"$guidePdf`"", "`"file:///$($guideHtml -replace '\\', '/')`"")
if (-not (Test-Path $guidePdf)) { throw "PDF not written (Edge exit code $($edgeProcess.ExitCode))" }
Remove-Item $edgeProfile -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "`n=== USB bundle ===" -ForegroundColor Cyan
New-Item -ItemType Directory -Force $bundle | Out-Null
Copy-Item (Join-Path $root 'installer\LISEZ-MOI.txt') (Join-Path $bundle '1 - LISEZ-MOI.txt')
Copy-Item $guidePdf (Join-Path $bundle '2 - Mode opératoire.pdf')
Copy-Item $setup (Join-Path $bundle "3 - Installer Guitar Teacher $Version.exe")
New-Item -ItemType Directory -Force (Join-Path $bundle 'Morceaux de test') | Out-Null
Copy-Item (Join-Path $root 'installer\morceaux\*') (Join-Path $bundle 'Morceaux de test')

# Nothing personal leaves with the bundle.
$leaks = Get-ChildItem $bundle, $publish -Recurse -File -Include '*.txt', '*.tex', '*.json', '*.md', '*.html', '*.config' |
    Select-String -Pattern 'fcourtaud', 'ROUTER_API_KEY', 'API_KEY=', 'sk-ant' -SimpleMatch
if ($leaks) { $leaks | ForEach-Object { Write-Warning "$($_.Path):$($_.LineNumber) $($_.Line)" }; throw 'Personal data found in the bundle' }

# The user's LLM keys (lot 10) live in environment variables only: their values must appear in no
# delivered file, binaries included. The installer is compressed, so its source (publish) is searched.
# The values are compared, never printed.
foreach ($name in 'GT_ROUTER_API_KEY', 'ANTHROPIC_API_KEY') {
    $value = [Environment]::GetEnvironmentVariable($name, 'User')
    if (-not $value) { $value = [Environment]::GetEnvironmentVariable($name, 'Process') }
    if (-not $value) { continue }
    $needle = [Text.Encoding]::Latin1.GetString([Text.Encoding]::UTF8.GetBytes($value))
    foreach ($file in Get-ChildItem $bundle, $publish -Recurse -File) {
        if ([Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($file.FullName)).Contains($needle)) {
            throw "The value of $name was found in $($file.FullName): delivery stopped"
        }
    }
    Write-Host "$name : absent from the delivery"
}

$zip = Join-Path $dist "$bundleName.zip"
Compress-Archive -Path $bundle -DestinationPath $zip -CompressionLevel Optimal
$size = '{0:0.0} Mo' -f ((Get-Item $zip).Length / 1MB)
Write-Host "`nDelivery: $zip ($size)" -ForegroundColor Green
