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
.EXAMPLE
    .\tools\contributeur.ps1 -Zip C:\Users\me\Downloads\GuitarTeacher-contributeur-20261220-1830.zip
    .\tools\contributeur.ps1 -Folder C:\temp\contrib -Session 20261220-183012 -All
#>
[CmdletBinding()]
param(
    [string] $Zip,
    [string] $Folder,
    [string] $Session,
    [switch] $All,
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$replay = Join-Path $root "engine\build\x64-$($Configuration.ToLowerInvariant())\bin\replay_session.exe"
if (-not (Test-Path $replay)) { throw "replay_session not built: .\build.ps1 -Configuration $Configuration" }

if ($Zip) {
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
    $mode = if ($m.reglages.mode_attente) { 'attente' } else { 'normal' }
    Write-Host ("`n=== {0} : « {1} », {2} %, {3}, {4} ms de latence, score {5} %" -f $s.Name, $m.morceau.titre,
        $m.reglages.tempo_pourcent, $mode, $m.audio.latence_calibree_ms, $r.score) -ForegroundColor Cyan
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
