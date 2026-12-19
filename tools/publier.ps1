<#
.SYNOPSIS
    Publishes a version of Guitar Teacher (lot 20): Velopack packages, update feed and web site.
.DESCRIPTION
    Steps (-Step All runs Publish, Pack, then Upload when -Upload is given):
    Publish  Checks the version, builds and tests everything in Release (build.ps1), publishes the
             app self-contained for win-x64 (no single file: deltas are computed file by file)
             with the Visual C++ runtime and the first-start content, and checks that no API key
             leaves with it.
    Pack     Reads the online feed (the new version must be higher), downloads the latest full
             package (base of the deltas), runs vpk pack, checks the feed produced, and prepares
             the web site with the version.
    Upload   SFTP to the publication server: packages and Setup first, then the site, then
             releases.win.json under a temporary name renamed last, so a client never reads a
             feed whose packages are missing. Then reads the public feed back.
    The GitHub workflow (.github/workflows/release.yml) runs the steps one by one, with the
    SignPath signatures between them. Locally: .\tools\publier.ps1 -Version 0.20.0 -Upload
.EXAMPLE
    .\tools\publier.ps1 -Version 0.20.0
    .\tools\publier.ps1 -Version 0.20.0 -Step Upload -SshTarget guitar-teacher-pub
#>
#Requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [ValidateSet('All', 'Publish', 'Pack', 'Upload')] [string] $Step = 'All',
    [switch] $Upload,
    # An ~/.ssh/config alias (this PC) or user@host (the workflow).
    [string] $SshTarget = 'guitar-teacher-pub',
    [string] $IdentityFile,
    [string] $KnownHostsFile
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path $root 'dist\velopack'
$publish = Join-Path $work 'publish'
$releases = Join-Path $work 'Releases'
$siteOut = Join-Path $work 'site'
$packId = 'GuitarTeacher'
$feedUrl = 'https://guitar-teacher.cheapbutsmart.com/maj/win'
$remoteRoot = '/guitar-teacher'          # inside the SFTP chroot; served at the site's root
$remoteFeed = "$remoteRoot/maj/win"

function Invoke-Step([string] $title, [scriptblock] $action) {
    Write-Host "`n=== $title ===" -ForegroundColor Cyan
    & $action
    if ($LASTEXITCODE -ne 0) { throw "$title failed (exit code $LASTEXITCODE)" }
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must be X.Y.Z (got '$Version')" }

# The versions published so far, from the online feed (none before the first publication).
function Get-RemoteVersions {
    try {
        $feed = Invoke-RestMethod "$feedUrl/releases.win.json" -Headers @{ 'Cache-Control' = 'no-cache' }
    }
    catch {
        if ($_.Exception.Response.StatusCode.value__ -eq 404) { return @() }
        throw "Feed unreadable: $($_.Exception.Message)"
    }
    return @($feed.Assets | Where-Object { $_.PackageId -eq $packId } | ForEach-Object { [version] $_.Version })
}

function Invoke-Publish {
    $git = git -C $root status --porcelain --untracked-files=no
    if ($git -and -not $env:GITHUB_ACTIONS) { throw "Uncommitted changes: publish a committed state only.`n$git" }
    $published = Get-RemoteVersions
    if ($published | Where-Object { $_ -ge [version] $Version }) {
        throw "Version $Version is not higher than the published $(($published | Measure-Object -Maximum).Maximum)"
    }

    Invoke-Step 'Build and tests (Release)' { & (Join-Path $root 'build.ps1') -Configuration Release }
    . (Join-Path $root 'tools\enter-dev-shell.ps1')

    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
    New-Item -ItemType Directory -Force $publish | Out-Null
    Invoke-Step 'App: publish' {
        dotnet publish (Join-Path $root 'app\App\GuitarTeacher.App.csproj') -c Release -r win-x64 --self-contained `
            -p:PublishReadyToRun=false -p:Version=$Version -o $publish --nologo
    }

    Write-Host "`n=== Visual C++ runtime, first-start content ===" -ForegroundColor Cyan
    $crt = Get-ChildItem (Join-Path $env:VCToolsRedistDir 'x64') -Directory -Filter 'Microsoft.VC*.CRT' | Select-Object -First 1
    if (-not $crt) { throw "Visual C++ runtime not found under $env:VCToolsRedistDir" }
    foreach ($dll in 'msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') {
        Copy-Item (Join-Path $crt.FullName $dll) $publish
    }
    foreach ($file in 'gt_engine.dll', 'msvcp140.dll', 'vcruntime140.dll', 'GuitarTeacher.App.exe') {
        if (-not (Test-Path (Join-Path $publish $file))) { throw "$file missing from the published app" }
    }
    Get-ChildItem $publish -Filter '*.pdb' -Recurse | Remove-Item

    $seed = Join-Path $publish 'premier-demarrage'
    New-Item -ItemType Directory -Force (Join-Path $seed 'morceaux'), (Join-Path $seed 'sons-freepats') | Out-Null
    Copy-Item (Join-Path $root 'installer\morceaux\*') (Join-Path $seed 'morceaux')
    Copy-Item (Join-Path $root 'installer\sons-freepats\*.wav') (Join-Path $seed 'sons-freepats')
    Copy-Item (Join-Path $root 'installer\sons-freepats\LICENSE-CC0.txt') (Join-Path $seed 'sons-freepats')
    Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD-PARTY-NOTICES.md') $publish

    Test-NoSecrets $publish
}

# The user's LLM keys (environment variables, or the Windows credential manager since the « Modèle
# d'IA » screen) must appear in no delivered file, binaries included. Values compared, never printed.
function Test-NoSecrets([string] $folder) {
    Write-Host "`n=== No API key in the delivered files ===" -ForegroundColor Cyan
    $texts = Get-ChildItem $folder -Recurse -File -Include '*.txt', '*.tex', '*.json', '*.md', '*.html', '*.config' |
        Select-String -Pattern 'ROUTER_API_KEY=', 'API_KEY=', 'sk-ant' -SimpleMatch
    if ($texts) { $texts | ForEach-Object { Write-Warning "$($_.Path):$($_.LineNumber)" }; throw 'Something like a key found in the delivered files' }

    $secrets = @()
    foreach ($name in 'GT_ROUTER_API_KEY', 'ANTHROPIC_API_KEY') {
        foreach ($scope in 'Process', 'User') {
            $value = [Environment]::GetEnvironmentVariable($name, $scope)
            if ($value) { $secrets += $value }
        }
    }
    if ($IsWindows -or $env:OS -eq 'Windows_NT') {
        if (-not ('GtCredentials' -as [type])) {
            Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class GtCredentials {
    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr buffer);
    public static string Read(string target) {
        IntPtr p;
        if (!CredRead(target, 1, 0, out p)) return null;
        try {
            int size = Marshal.ReadInt32(p, 32);            // CredentialBlobSize (x64 layout)
            IntPtr blob = Marshal.ReadIntPtr(p, 40);        // CredentialBlob
            return size == 0 ? null : Marshal.PtrToStringUni(blob, size / 2);
        } finally { CredFree(p); }
    }
}
'@
        }
        foreach ($target in 'GuitarTeacher/router-api-key', 'GuitarTeacher/anthropic-api-key') {
            $value = [GtCredentials]::Read($target)
            if ($value) { $secrets += $value }
        }
    }
    foreach ($secret in $secrets | Select-Object -Unique) {
        $needles = @([Text.Encoding]::UTF8.GetBytes($secret), [Text.Encoding]::Unicode.GetBytes($secret)) |
            ForEach-Object { [Text.Encoding]::Latin1.GetString($_) }
        foreach ($file in Get-ChildItem $folder -Recurse -File) {
            $content = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($file.FullName))
            foreach ($needle in $needles) {
                if ($content.Contains($needle)) { throw "An API key value was found in $($file.FullName)" }
            }
        }
    }
    Write-Host "$($secrets.Count) key value(s) compared, none found."
}

function Invoke-Pack {
    if (-not (Test-Path (Join-Path $publish 'GuitarTeacher.App.exe'))) { throw 'Run -Step Publish first.' }
    if (Test-Path $releases) { Remove-Item $releases -Recurse -Force }
    New-Item -ItemType Directory -Force $releases | Out-Null
    Push-Location $root
    try {
        Invoke-Step 'vpk: tool' { dotnet tool restore }
        # The latest full package is the base of the deltas; none before the first publication.
        if (@(Get-RemoteVersions).Count -gt 0) {
            Invoke-Step 'vpk: latest published package' { dotnet vpk download http --url $feedUrl --outputDir $releases }
        }
        Invoke-Step 'vpk: pack' {
            dotnet vpk pack --packId $packId --packVersion $Version --runtime win-x64 --packDir $publish --mainExe 'GuitarTeacher.App.exe' `
                --packTitle 'Guitar Teacher' --packAuthors 'Fabrice Courtaud' --icon (Join-Path $root 'app\App\Assets\GuitarTeacher.ico') `
                --shortcuts 'Desktop,StartMenuRoot' --outputDir $releases
        }
    }
    finally { Pop-Location }

    Write-Host "`n=== Feed check ===" -ForegroundColor Cyan
    $feed = Get-Content (Join-Path $releases 'releases.win.json') -Raw | ConvertFrom-Json
    $foreign = @($feed.Assets | Where-Object { $_.PackageId -ne $packId })
    if ($foreign) { throw "Foreign package in the feed: $($foreign.PackageId -join ', ')" }
    $highest = ($feed.Assets | ForEach-Object { [version] $_.Version } | Measure-Object -Maximum).Maximum
    if ($highest -ne [version] $Version) { throw "The feed announces $highest, not $Version" }
    $full = "$packId-$Version-full.nupkg"
    if (-not ($feed.Assets | Where-Object { $_.FileName -eq $full })) { throw "$full is not in the feed" }
    foreach ($asset in $feed.Assets) {
        if (-not (Test-Path (Join-Path $releases $asset.FileName))) {
            # An asset of an older version, downloaded only as the delta base, is already online.
            if ($asset.Version -eq $Version) { throw "$($asset.FileName) announced but missing" }
        }
    }
    $setup = Join-Path $releases "$packId-win-Setup.exe"
    if (-not (Test-Path $setup)) { throw 'Setup not produced' }
    Write-Host "Feed OK: $Version, $(@($feed.Assets).Count) asset(s)."

    Write-Host "`n=== Web site ===" -ForegroundColor Cyan
    if (Test-Path $siteOut) { Remove-Item $siteOut -Recurse -Force }
    Copy-Item (Join-Path $root 'site') $siteOut -Recurse
    $sizeMb = [math]::Round((Get-Item $setup).Length / 1MB)
    # Lot 22: French at the root, the other languages in /en/, /de/ and /es/, each with its own date format.
    $dateFormats = @{
        'fr' = @('fr-FR', 'd MMMM yyyy'); 'en' = @('en-US', 'MMMM d, yyyy')
        'de' = @('de-DE', 'd. MMMM yyyy'); 'es' = @('es-ES', "d 'de' MMMM 'de' yyyy")
    }
    $today = Get-Date
    # Browsers keep an old style.css for a while: each version of it gets its own address.
    $cssHash = (Get-FileHash (Join-Path $siteOut 'style.css') -Algorithm SHA256).Hash.Substring(0, 10).ToLowerInvariant()
    foreach ($page in Get-ChildItem $siteOut -Recurse -Filter '*.html') {
        $language = ([IO.Path]::GetRelativePath($siteOut, $page.FullName) -split '[\\/]')[0]
        if (-not $dateFormats.ContainsKey($language)) { $language = 'fr' }
        $culture, $pattern = $dateFormats[$language]
        $date = $today.ToString($pattern, [Globalization.CultureInfo]::GetCultureInfo($culture))
        $text = [IO.File]::ReadAllText($page.FullName)
        $text = $text.Replace('{{VERSION}}', $Version).Replace('{{SETUP_MB}}', "$sizeMb").Replace('{{DATE}}', $date)
        $text = $text.Replace('href="/style.css"', "href=`"/style.css?v=$cssHash`"")
        [IO.File]::WriteAllText($page.FullName, $text, [Text.UTF8Encoding]::new($false))
    }
    Write-Host "Site ready (fr, en, de, es): version $Version, Setup $sizeMb Mo."
}

function Invoke-Upload {
    $feedFile = Join-Path $releases 'releases.win.json'
    if (-not (Test-Path $feedFile)) { throw 'Run -Step Pack first.' }
    $sftpArgs = @('-b', '-')
    if ($IdentityFile) { $sftpArgs += @('-i', $IdentityFile, '-o', 'IdentitiesOnly=yes') }
    if ($KnownHostsFile) { $sftpArgs += @('-o', "UserKnownHostsFile=$KnownHostsFile", '-o', 'StrictHostKeyChecking=yes') }
    $sftpArgs += $SshTarget

    # Packages and Setup first (each version's names are new), then the site, then the feed.
    $batch = [Collections.Generic.List[string]]::new()
    $batch.Add("-mkdir $remoteRoot/maj")
    $batch.Add("-mkdir $remoteFeed")
    # The previous full package (downloaded as the base of the deltas) is already online.
    $files = Get-ChildItem $releases -File | Where-Object {
        $_.Name -ne 'releases.win.json' -and ($_.Extension -ne '.nupkg' -or $_.Name.Contains("-$Version-"))
    }
    foreach ($file in $files) {
        $batch.Add("put `"$($file.FullName)`" `"$remoteFeed/$($file.Name)`"")
    }
    foreach ($dir in Get-ChildItem $siteOut -Recurse -Directory) {
        $batch.Add("-mkdir `"$remoteRoot/$([IO.Path]::GetRelativePath($siteOut, $dir.FullName).Replace('\', '/'))`"")
    }
    foreach ($file in Get-ChildItem $siteOut -Recurse -File) {
        $batch.Add("put `"$($file.FullName)`" `"$remoteRoot/$([IO.Path]::GetRelativePath($siteOut, $file.FullName).Replace('\', '/'))`"")
    }
    $batch.Add("put `"$feedFile`" `"$remoteFeed/releases.win.json.tmp`"")
    $batch.Add("rename `"$remoteFeed/releases.win.json.tmp`" `"$remoteFeed/releases.win.json`"")
    Invoke-Step "SFTP upload ($($batch.Count) commands)" { $batch | sftp @sftpArgs }

    Write-Host "`n=== Public feed read back ===" -ForegroundColor Cyan
    $online = Invoke-RestMethod "$feedUrl/releases.win.json" -Headers @{ 'Cache-Control' = 'no-cache' }
    if (-not ($online.Assets | Where-Object { $_.Version -eq $Version -and $_.Type -eq 'Full' })) {
        throw "The public feed does not announce $Version"
    }
    Write-Host "Published: $Version on $feedUrl" -ForegroundColor Green
}

switch ($Step) {
    'Publish' { Invoke-Publish }
    'Pack' { Invoke-Pack }
    'Upload' { Invoke-Upload }
    'All' {
        Invoke-Publish
        Invoke-Pack
        if ($Upload) { Invoke-Upload } else { Write-Host "`nNot uploaded (add -Upload). Packages in $releases" -ForegroundColor Yellow }
    }
}
