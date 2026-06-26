param(
    [Parameter(Position = 0)]
    [string] $InputPath
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$outputDirectory = Join-Path $repoRoot "docs\public\media\main"
$screenRecordingsDirectory = Join-Path $env:USERPROFILE "Videos\Screen Recordings"
$videoExtensions = @(".mp4", ".mov", ".mkv", ".avi", ".webm")

function Resolve-Executable {
    param([string] $Name)

    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        return $command.Source
    }

    return $null
}

function Update-ProcessPath {
    $machinePath = [Environment]::GetEnvironmentVariable("Path", "Machine")
    $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
    $env:Path = "$machinePath;$userPath"
}

function Find-FfmpegInKnownLocations {
    $candidateRoots = New-Object System.Collections.Generic.List[string]

    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidateRoots.Add((Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"))
    }

    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidateRoots.Add((Join-Path $env:ProgramFiles "ffmpeg"))
    }

    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidateRoots.Add((Join-Path ${env:ProgramFiles(x86)} "ffmpeg"))
    }

    foreach ($candidateRoot in $candidateRoots) {
        if ([string]::IsNullOrWhiteSpace($candidateRoot) -or -not (Test-Path -LiteralPath $candidateRoot)) {
            continue
        }

        $candidate = Get-ChildItem -LiteralPath $candidateRoot -Recurse -Filter "ffmpeg.exe" -File -ErrorAction SilentlyContinue |
            Select-Object -First 1

        if ($null -ne $candidate) {
            return $candidate.FullName
        }
    }

    return $null
}

function Install-Ffmpeg {
    $winget = Resolve-Executable "winget"
    if ([string]::IsNullOrWhiteSpace($winget)) {
        throw "ffmpeg was not found and winget is not available. Install ffmpeg or winget, then rerun this script."
    }

    [Console]::Out.WriteLine("ffmpeg was not found. Installing with winget...")
    & $winget install --id Gyan.FFmpeg --exact --accept-package-agreements --accept-source-agreements | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "winget failed to install ffmpeg with exit code $LASTEXITCODE."
    }

    Update-ProcessPath
}

function Resolve-Ffmpeg {
    $ffmpeg = Resolve-Executable "ffmpeg"
    if (-not [string]::IsNullOrWhiteSpace($ffmpeg)) {
        return $ffmpeg
    }

    Install-Ffmpeg | Out-Null

    $ffmpeg = Resolve-Executable "ffmpeg"
    if (-not [string]::IsNullOrWhiteSpace($ffmpeg)) {
        return $ffmpeg
    }

    $ffmpeg = Find-FfmpegInKnownLocations
    if (-not [string]::IsNullOrWhiteSpace($ffmpeg)) {
        return $ffmpeg
    }

    throw "ffmpeg was installed, but ffmpeg.exe could not be found. Open a new PowerShell session and rerun this script."
}

function Resolve-InputVideo {
    param([string] $RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        $resolvedPath = Resolve-Path -LiteralPath $RequestedPath -ErrorAction Stop
        return $resolvedPath.ProviderPath
    }

    if (-not (Test-Path -LiteralPath $screenRecordingsDirectory)) {
        throw "Screen recordings directory was not found: '$screenRecordingsDirectory'. Pass a video path to process a specific file."
    }

    $latestVideo = Get-ChildItem -LiteralPath $screenRecordingsDirectory -File |
        Where-Object { $videoExtensions -contains $_.Extension.ToLowerInvariant() } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if ($null -eq $latestVideo) {
        throw "No supported videos were found in '$screenRecordingsDirectory'."
    }

    return $latestVideo.FullName
}

function Get-OutputFileName {
    param([string] $SourcePath)

    $defaultFileName = [IO.Path]::ChangeExtension([IO.Path]::GetFileName($SourcePath), ".mp4")
    $enteredFileName = Read-Host "Output file name [$defaultFileName]"

    if ([string]::IsNullOrWhiteSpace($enteredFileName)) {
        return $defaultFileName
    }

    $fileName = [IO.Path]::GetFileName($enteredFileName.Trim())
    if ([string]::IsNullOrWhiteSpace($fileName)) {
        return $defaultFileName
    }

    foreach ($invalidCharacter in [IO.Path]::GetInvalidFileNameChars()) {
        if ($fileName.Contains($invalidCharacter)) {
            throw "Output file name contains invalid character '$invalidCharacter'."
        }
    }

    if ([string]::IsNullOrWhiteSpace([IO.Path]::GetExtension($fileName))) {
        $fileName = "$fileName.mp4"
    }

    return $fileName
}

function Assert-DifferentPaths {
    param(
        [string] $SourcePath,
        [string] $DestinationPath
    )

    $sourceFullPath = [IO.Path]::GetFullPath($SourcePath)
    $destinationFullPath = [IO.Path]::GetFullPath($DestinationPath)

    if ([string]::Equals($sourceFullPath, $destinationFullPath, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Input and output paths are the same. Choose a different output file name."
    }
}

$ffmpeg = Resolve-Ffmpeg
$sourcePath = Resolve-InputVideo $InputPath
$outputFileName = Get-OutputFileName $sourcePath
$outputPath = Join-Path $outputDirectory $outputFileName

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
Assert-DifferentPaths $sourcePath $outputPath

if (Test-Path -LiteralPath $outputPath) {
    throw "Output file already exists: '$outputPath'. Choose a different output file name."
}

Write-Host "Input:  $sourcePath"
Write-Host "Output: $outputPath"

$ffmpegArguments = @(
    "-i", $sourcePath,
    "-vf", "scale=1280:-2,fps=30",
    "-c:v", "libx264",
    "-preset", "slow",
    "-crf", "24",
    "-pix_fmt", "yuv420p",
    "-movflags", "+faststart",
    "-an",
    $outputPath
)

& $ffmpeg @ffmpegArguments
if ($LASTEXITCODE -ne 0) {
    throw "ffmpeg exited with code $LASTEXITCODE. Source file was not deleted."
}

$outputFile = Get-Item -LiteralPath $outputPath -ErrorAction Stop
if ($outputFile.Length -le 0) {
    throw "ffmpeg completed, but output file is empty. Source file was not deleted."
}

Remove-Item -LiteralPath $sourcePath -Force
Write-Host "Wrote '$outputPath' and permanently deleted '$sourcePath'."
