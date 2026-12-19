<#
.SYNOPSIS
    Lot 21: a new contributor code. Prints the code (to give to the contributor, once) and the line to
    add to codes.txt on the server (its SHA-256 and the contributor's name). The code itself is kept
    nowhere: if it is lost, make a new one and remove the old line.
.EXAMPLE
    .\server\depot\nouveau-code.ps1 prof
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^[a-z0-9][a-z0-9-]{0,39}$')] [string] $Nom
)
$bytes = [byte[]]::new(16)
[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
# 128 bits, in 4 groups easy to read and type: 32 hex characters.
$hex = [Convert]::ToHexStringLower($bytes)
$code = ($hex -split '(.{8})' | Where-Object { $_ }) -join '-'
$hash = [Convert]::ToHexStringLower([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($code)))
Write-Host "Code à remettre à « $Nom » (affiché une seule fois) :"
Write-Host "    $code" -ForegroundColor Yellow
Write-Host "Ligne à ajouter à /etc/guitar-teacher/codes.txt sur le serveur :"
Write-Host "    $hash $Nom"
