<#
.SYNOPSIS
    Lot 17: analyses a contributor zip (GuitarTeacher-contributeur-*.zip, "mode contributeur"):
    unpacks it, then replays every session that kept its recording through the current engine
    (engine/tools/replay_session) and compares the verdicts with the live ones.
.DESCRIPTION
    For each session: song, tempo, mode, score, faults (from seance.json), then the replay.
    "N the same, 0 different" means the engine reproduces the session exactly: a fault judged live is
    one to understand, and its prise.wav is the test case. After an engine change, a different verdict
    shows what the change does on a real take.
    The zip comes from someone else's computer: its files are data, read by this script only.
    Lot 21, -Recuperer: collects by SFTP the sessions the contributors sent on their own (the depot
    of the site), removes them from the server once downloaded, unpacks them into
    prive\contributions\<date>\<contributor>-<received>\ and analyses them like a zip. The SFTP alias
    and folder are read from prive\depot.json (not versioned), for example:
        { "sftp": "mon-alias-ssh", "dossier": "/recus" }
.EXAMPLE
    .\tools\contributeur.ps1 -Recuperer
.EXAMPLE
    .\tools\contributeur.ps1 -Zip C:\Users\me\Downloads\GuitarTeacher-contributeur-20261220-1830.zip
    .\tools\contributeur.ps1 -Folder C:\temp\contrib -Session 20261220-183012 -All
#>
[CmdletBinding()]
param(
    [string] $Zip,
    [string] $Folder,
    [string] $Session,
    [switch] $Recuperer,
    [string] $Config,
    [switch] $All,
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$replay = Join-Path $root "engine\build\x64-$($Configuration.ToLowerInvariant())\bin\replay_session.exe"
if (-not (Test-Path $replay)) { throw "replay_session not built: .\build.ps1 -Configuration $Configuration" }

if ($Recuperer) {
    if (-not $Config) { $Config = Join-Path $root 'prive\depot.json' }
    if (-not (Test-Path $Config)) { throw "Missing $Config ({ ""sftp"": ""<ssh alias>"", ""dossier"": ""/recus"" })" }
    $depot = Get-Content $Config -Raw -Encoding utf8 | ConvertFrom-Json
    $remote = if ($depot.dossier) { $depot.dossier.TrimEnd('/') } else { '/recus' }
    $download = Join-Path ([IO.Path]::GetTempPath()) "gt-recus-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $download | Out-Null
    $batch = Join-Path $download 'get.txt'
    Set-Content $batch -Encoding ascii -Value "get -r $remote/ `"$($download -replace '\\','/')/recus`""
    sftp -b $batch $depot.sftp | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'SFTP download failed' }
    # Only the finished sessions: a « .part » is still arriving.
    $zips = @(Get-ChildItem (Join-Path $download 'recus') -Recurse -File -Filter '*.zip' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '.*' })
    if ($zips.Count -eq 0) { Write-Host 'No session received.'; Remove-Item $download -Recurse -Force; return }
    $Folder = Join-Path $root ("prive\contributions\{0:yyyyMMdd-HHmmss}" -f (Get-Date))
    New-Item -ItemType Directory $Folder -Force | Out-Null
    $remove = @()
    foreach ($z in $zips) {
        $who = $z.Directory.Name
        $target = Join-Path $Folder "$who-$($z.BaseName)"
        Expand-Archive -Path $z.FullName -DestinationPath $target
        Copy-Item $z.FullName (Join-Path $Folder "$who-$($z.Name)")
        $remove += "rm $remote/$who/$($z.Name)"
    }
    # Removed from the server once safely here (the depot counts them in the contributor's quota).
    Set-Content $batch -Encoding ascii -Value $remove
    sftp -b $batch $depot.sftp | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Sessions downloaded, but not removed from the server' }
    Remove-Item $download -Recurse -Force
    Write-Host "$($zips.Count) session(s) received, kept in $Folder"
}
elseif ($Zip) {
    if (-not $Folder) { $Folder = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetFileNameWithoutExtension($Zip)) }
    if (Test-Path $Folder) { Remove-Item $Folder -Recurse -Force }
    Expand-Archive -Path $Zip -DestinationPath $Folder
}
if (-not $Folder -or -not (Test-Path $Folder)) { throw 'Give -Zip, or -Folder with the unpacked sessions.' }

$sessions = Get-ChildItem $Folder -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'seance.json') } | Sort-Object Name
if ($Session) { $sessions = $sessions | Where-Object Name -eq $Session }
Write-Host "$($sessions.Count) session(s) in $Folder"

foreach ($s in $sessions) {
    $m = Get-Content (Join-Path $s.FullName 'seance.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $r = $m.resultat
    # Lot 29: null when not calibrated; the driver's round trip is then taken off.
    $latence = if ($null -ne $m.audio.latence_calibree_ms) { "$($m.audio.latence_calibree_ms) ms de latence calibrée" } else { "non calé, $($m.audio.latence_appliquee_ms) ms du pilote" }
    $mode = if ($m.reglages.mode_attente) { 'attente' } else { 'normal' }
    Write-Host ("`n=== {0} : « {1} », {2} %, {3}, {4}, score {5} %" -f $s.Name, $m.morceau.titre,
        $m.reglages.tempo_pourcent, $mode, $latence, $r.score) -ForegroundColor Cyan
    Write-Host ("    {0} justes, {1} fausses, {2} décalées, {3} oubliées, {4} en trop, {5} accords incomplets · {6} {7} Hz, tampon {8}" -f
        $r.justes, $r.fausses, $r.decalees, $r.oubliees, $r.en_trop, $r.accords_incomplets, $m.audio.pilote, $m.audio.frequence, $m.audio.tampon)
    foreach ($f in $r.fautes) {
        Write-Host ("    mesure {0,3} : {1,-15} écart {2,6} ms  attendu {3}  joué {4}" -f $f.mesure, $f.type, $f.ecart_ms, $f.attendu, $f.note_jouee)
    }
    if (-not (Test-Path (Join-Path $s.FullName 'prise.wav'))) {
        Write-Host "    pas de prise : $($m.prise.absente_parce_que)"
        continue
    }
    $arguments = @($s.FullName)
    if ($All) { $arguments += '--all' }
    & $replay @arguments
    Write-Host ($(if ($LASTEXITCODE -eq 0) { '    rejeu identique au direct' } else { '    rejeu DIFFÉRENT du direct (voir les lignes *)' }))
}
