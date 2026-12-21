# Run with Windows PowerShell in an interactive Windows session.
param(
    [string] $AppPath = ".scratch/bin/B4U/debug/B4U.exe",
    [ValidateRange(1, 60)]
    [int] $TimeoutSeconds = 20,
    [switch] $Capture
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repoRoot
if ($PSVersionTable.PSEdition -ne "Desktop" -or -not [Environment]::UserInteractive) {
    throw "Use Windows PowerShell (powershell.exe) in an interactive Windows session."
}
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = (Resolve-Path -LiteralPath $AppPath).Path
$runFolder = Join-Path $repoRoot (".scratch/desktop-smoke/" + [Guid]::NewGuid().ToString("N"))
New-Item -Path $runFolder -ItemType Directory | Out-Null
@{
    Connections = @()
    Onboarding = @{ ShowOnStartup = $false; SkippedVersion = 1 }
    TopBarAnimation = @{ Pattern = 7 }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $runFolder "usersettings.json") -Encoding UTF8

function Find-AppElement([string] $AutomationId) {
    $processCondition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ProcessIdProperty, $appProcess.Id)
    $idCondition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, $AutomationId)
    $root = [Windows.Automation.AutomationElement]::RootElement
    foreach ($window in $root.FindAll([Windows.Automation.TreeScope]::Children, $processCondition)) {
        try {
            $element = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $idCondition)
            if ($null -ne $element) {
                return @{ Element = $element; Window = $window }
            }
        }
        catch [Windows.Automation.ElementNotAvailableException] {
            # A transient popup can close between enumeration and lookup.
        }
    }
}

function Wait-AppElement([string] $AutomationId, [switch] $Absent) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($appProcess.HasExited) {
            throw "B4U exited with code $($appProcess.ExitCode) while waiting for '$AutomationId'."
        }
        $match = Find-AppElement $AutomationId
        if (($null -eq $match) -eq $Absent.IsPresent) {
            return $match
        }
        Start-Sleep -Milliseconds 150
    } while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds)
    throw "Timed out waiting for '$AutomationId' (absent: $($Absent.IsPresent))."
}

function Invoke-AppButton($Element) {
    $Element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Save-WindowScreenshot($Window, [string] $Path) {
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    $bounds = $Window.Current.BoundingRectangle
    $windowRect = [Drawing.Rectangle]::FromLTRB($bounds.Left, $bounds.Top, $bounds.Right, $bounds.Bottom)
    $region = [Drawing.Rectangle]::Intersect($windowRect, [Windows.Forms.SystemInformation]::VirtualScreen)
    if ($region.Width -lt 1 -or $region.Height -lt 1) {
        throw "The application window is outside the visible desktop."
    }
    $bitmap = [Drawing.Bitmap]::new($region.Width, $region.Height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($region.Location, [Drawing.Point]::Empty, $region.Size)
        $bitmap.Save($Path, [Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

Write-Host "Desktop smoke artifacts: $runFolder"
$appProcess = Start-Process -FilePath $exe -ArgumentList @("--config-dir", ('"{0}"' -f $runFolder)) -PassThru -WindowStyle Hidden
try {
    $menu = Wait-AppElement ApplicationMenu
    if ($Capture) {
        $menu.Element.SetFocus()
        # Let the first dock layout and startup transitions settle before capturing.
        Start-Sleep -Milliseconds 900
        Save-WindowScreenshot -Window $menu.Window -Path (Join-Path $runFolder "main.png")
    }
    Invoke-AppButton $menu.Element
    $settings = Wait-AppElement OpenSettings
    Invoke-AppButton $settings.Element
    $cancel = Wait-AppElement CancelSettings
    $version = Wait-AppElement ApplicationVersion
    $expectedVersion = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion.Split('+')[0]
    $displayedVersion = $version.Element.Current.Name
    if ($displayedVersion -ne "B4U v$expectedVersion") {
        throw "Settings showed '$displayedVersion' for executable version '$expectedVersion'."
    }
    Write-Host "Verified Settings version: $displayedVersion"
    if ($Capture) {
        $cancel.Element.SetFocus()
        Start-Sleep -Milliseconds 400
        Save-WindowScreenshot -Window $cancel.Window -Path (Join-Path $runFolder "settings.png")
    }
    Invoke-AppButton $cancel.Element
    Wait-AppElement CancelSettings -Absent
    Wait-AppElement ApplicationMenu | Out-Null
    Write-Host "Passed: launch without an access key, open Settings, cancel Settings."
}
finally {
    if (-not $appProcess.HasExited) {
        if (-not $appProcess.CloseMainWindow() -or -not $appProcess.WaitForExit(5000)) {
            Stop-Process -Id $appProcess.Id -Force
        }
    }
    $appProcess.Dispose()
}
