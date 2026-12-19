<#
.SYNOPSIS
    Builds and tests the C++ engine, then the .NET application.
.EXAMPLE
    .\build.ps1
    .\build.ps1 -Configuration Release
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$preset = "x64-$($Configuration.ToLowerInvariant())"

function Invoke-Step([string] $title, [scriptblock] $action) {
    Write-Host "`n=== $title ===" -ForegroundColor Cyan
    & $action
    if ($LASTEXITCODE -ne 0) { throw "$title failed (exit code $LASTEXITCODE)" }
}

# MSVC, CMake and Ninja come from Visual Studio and are not on PATH: enter its developer shell.
. (Join-Path $root 'tools\enter-dev-shell.ps1')

Push-Location (Join-Path $root 'engine')
try {
    Invoke-Step 'Engine: configure' { cmake --preset $preset }
    Invoke-Step 'Engine: build'     { cmake --build --preset $preset }
    Invoke-Step 'Engine: tests'     { ctest --preset $preset }
}
finally { Pop-Location }

$solution = Join-Path $root 'app\GuitarTeacher.sln'
Invoke-Step 'App: build' { dotnet build $solution -c $Configuration --nologo }
Invoke-Step 'App: tests' { dotnet test $solution -c $Configuration --no-build --nologo }

Write-Host "`nBuild OK ($Configuration)." -ForegroundColor Green
