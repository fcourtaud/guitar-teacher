<#
.SYNOPSIS
    Puts MSVC, CMake and Ninja (from Visual Studio, not on PATH) in the current PowerShell session.
    Dot-source it: . .\tools\enter-dev-shell.ps1
#>
# Console in UTF-8: Ninja reads header dependencies from cl's /showIncludes lines, whose French
# prefix ("Remarque : inclusion du fichier :") holds non-breaking spaces. cl writes them in the
# console code page: in 850 they never matched the prefix CMake detected (in UTF-8), so a changed
# header did not rebuild the files including it. (VSLANG=1033 would need the English pack of VS.)
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
if (Get-Command cl.exe -ErrorAction SilentlyContinue) { return }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
# -requires the C++ tools: other products (e.g. SSMS) also register with vswhere.
$vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vsPath) { throw 'Visual Studio with C++ tools not found.' }
$env:PATH = "$(Split-Path $vswhere);$env:PATH"   # VsDevCmd calls vswhere by name
Import-Module (Join-Path $vsPath 'Common7\Tools\Microsoft.VisualStudio.DevShell.dll')
Enter-VsDevShell -VsInstallPath $vsPath -SkipAutomaticLocation -DevCmdArguments '-arch=x64 -host_arch=x64' | Out-Null
