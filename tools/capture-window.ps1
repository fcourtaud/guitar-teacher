<#
.SYNOPSIS
    Starts an executable (or attaches to a running process), waits for its main window
    and saves a PNG capture of it, even if other windows cover it.
.EXAMPLE
    .\tools\capture-window.ps1 -Exe app\App\bin\Debug\net10.0-windows10.0.19041.0\GuitarTeacher.App.exe -Out shot.png
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, ParameterSetName = 'Start')] [string] $Exe,
    [Parameter(Mandatory, ParameterSetName = 'Attach')] [int] $ProcessId,
    [Parameter(Mandatory, ParameterSetName = 'Title')] [string] $WindowTitle,
    [Parameter(Mandatory)] [string] $Out,
    [int] $DelaySeconds = 3,
    [switch] $KeepOpen
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WinCapture {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
}
'@
[WinCapture]::SetProcessDPIAware() | Out-Null

if ($WindowTitle) {
    # Another top-level window (e.g. a plugin editor): captured as it is, left open.
    $hwnd = [WinCapture]::FindWindowW($null, $WindowTitle)
    if ($hwnd -eq [IntPtr]::Zero) {
        # Fallback through UI Automation (some toolkits set the title in a way FindWindow misses).
        Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
        $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $WindowTitle)
        $element = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($element) { $hwnd = [IntPtr]$element.Current.NativeWindowHandle }
    }
    if ($hwnd -eq [IntPtr]::Zero) { throw "No window titled '$WindowTitle'." }
    $rect = New-Object WinCapture+RECT
    [WinCapture]::GetWindowRect($hwnd, [ref] $rect) | Out-Null
    $width = $rect.Right - $rect.Left; $height = $rect.Bottom - $rect.Top
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    [WinCapture]::PrintWindow($hwnd, $hdc, 2) | Out-Null
    $graphics.ReleaseHdc($hdc); $graphics.Dispose()
    $outPath = [System.IO.Path]::GetFullPath($Out)
    $bitmap.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png); $bitmap.Dispose()
    return [pscustomobject]@{ File = $outPath; Title = $WindowTitle; Width = $width; Height = $height }
}

$process = if ($Exe) { Start-Process (Resolve-Path $Exe) -PassThru } else { Get-Process -Id $ProcessId }

$deadline = (Get-Date).AddSeconds(20)
while ($process.MainWindowHandle -eq 0) {
    if ($process.HasExited) { throw "Process exited early with code $($process.ExitCode)." }
    if ((Get-Date) -gt $deadline) { throw 'No main window after 20 s.' }
    Start-Sleep -Milliseconds 200
    $process.Refresh()
}
Start-Sleep -Seconds $DelaySeconds   # let the first frames render

# The first handle can belong to a transient window: wait for a real-sized main window.
$rect = New-Object WinCapture+RECT
$deadline = (Get-Date).AddSeconds(10)
do {
    $process.Refresh()
    $hwnd = $process.MainWindowHandle
    [WinCapture]::GetWindowRect($hwnd, [ref] $rect) | Out-Null
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -ge 200 -and $height -ge 100) { break }
    Start-Sleep -Milliseconds 250
} while ((Get-Date) -lt $deadline)
if ($width -lt 200 -or $height -lt 100) { throw "Main window still tiny (${width}x${height})." }

$bitmap = New-Object System.Drawing.Bitmap $width, $height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$hdc = $graphics.GetHdc()
# PW_RENDERFULLCONTENT (2) also captures GPU-composed content (Avalonia/Skia).
$ok = [WinCapture]::PrintWindow($hwnd, $hdc, 2)
$graphics.ReleaseHdc($hdc)
$graphics.Dispose()
if (-not $ok) { throw 'PrintWindow failed.' }

$outPath = [System.IO.Path]::GetFullPath($Out)
$bitmap.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()

[pscustomobject]@{ File = $outPath; Title = $process.MainWindowTitle; Width = $width; Height = $height; ProcessId = $process.Id }

if (-not $KeepOpen) {
    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(3000)) { $process.Kill() }
}
