param(
    [string]$RenameFrom,
    [string]$RenameTo
)

$ErrorActionPreference = 'Stop'

$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$root = [System.IO.Path]::GetFullPath($root)

$renameRequested = $PSBoundParameters.ContainsKey('RenameFrom') -or $PSBoundParameters.ContainsKey('RenameTo')
if ($renameRequested -and (-not $PSBoundParameters.ContainsKey('RenameFrom') -or -not $PSBoundParameters.ContainsKey('RenameTo'))) {
    throw "Specify both -RenameFrom and -RenameTo, or neither."
}

if ($renameRequested -and [string]::IsNullOrEmpty($RenameFrom)) {
    throw "-RenameFrom cannot be empty."
}

$date = Get-Date -Format 'yyyyMMdd_HHmm'
$zipName = "B4U_$date.zip"
$zipPath = Join-Path $root $zipName
$zipPattern = '^B4U_\d{8}_\d{4}\.zip$'
$archiveRoot = [System.IO.Path]::GetFullPath($root)
$excludedDirectoryNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
@(
    '.git',
    '.vs',
    '.vscode',
    '.dotnet',
    '.dotnet-home',
    'artifacts',
    'scratch',
    'TestResults',
    'tmp',
    'bin',
    'obj'
) | ForEach-Object { [void]$excludedDirectoryNames.Add($_) }
$excludedRelativeDirectoryPaths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
@(
    'docs/p4api-docs',
    'native/openssl-1.1.1'
) | ForEach-Object { [void]$excludedRelativeDirectoryPaths.Add($_) }

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

function Test-IsLikelyTextFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    try {
        $stream = [System.IO.File]::OpenRead($Path)
        try {
            $bufferSize = [Math]::Min(4096, [int]$stream.Length)
            if ($bufferSize -le 0) { return $true }

            $buffer = New-Object byte[] $bufferSize
            [void]$stream.Read($buffer, 0, $bufferSize)
            return -not ($buffer -contains 0)
        }
        finally {
            $stream.Dispose()
        }
    }
    catch {
        return $false
    }
}

function Test-IsExcludedPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    $relativePath = Get-RelativePath -Path $Path
    if ([string]::IsNullOrWhiteSpace($relativePath)) {
        return $false
    }

    $segments = $relativePath -split '[\\/]+'
    $normalizedRelativePath = $relativePath -replace '\\', '/'

    for ($i = 0; $i -lt ($segments.Length - 1); $i++) {
        if ($excludedDirectoryNames.Contains($segments[$i])) {
            return $true
        }

        if ($segments[$i].StartsWith('.dotnet', [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }

    foreach ($excludedRelativeDirectoryPath in $excludedRelativeDirectoryPaths) {
        if ($normalizedRelativePath.Equals($excludedRelativeDirectoryPath, [System.StringComparison]::OrdinalIgnoreCase) -or
            $normalizedRelativePath.StartsWith("$excludedRelativeDirectoryPath/", [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }

    if ($normalizedRelativePath.StartsWith('docfx/api/', [System.StringComparison]::OrdinalIgnoreCase) -and
        $normalizedRelativePath.EndsWith('.yml', [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }

    return $false
}

function Test-IsPackagesPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    $relativePath = Get-RelativePath -Path $Path
    if ([string]::IsNullOrWhiteSpace($relativePath)) {
        return $false
    }

    $normalizedRelativePath = $relativePath -replace '\\', '/'
    return $normalizedRelativePath.StartsWith('packages/', [System.StringComparison]::OrdinalIgnoreCase)
}

function Get-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    if ($Path.StartsWith($archiveRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring($archiveRoot.Length).TrimStart('\', '/')
    }

    return $Path
}

function Get-RenamedValue {
    param(
        [string]$Value,
        [string]$RelativePath
    )

    if (-not $renameRequested) {
        return $Value
    }

    if ([string]::IsNullOrEmpty($Value)) {
        return $Value
    }

    $renamedValue = $Value.Replace($RenameFrom, $RenameTo)

    if ($RelativePath -ieq 'B4U/App.axaml.cs') {
        $renamedValue = $renamedValue.Replace('.b4u', '.' + $RenameTo.ToLowerInvariant())
    }

    return $renamedValue
}

Push-Location $root
try {
    $allowedExtensions = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    @(
        '.cs', '.csproj', '.sln', '.slnx', '.props', '.targets', '.config', '.json', '.jsonc',
        '.xml', '.xaml', '.axaml', '.yml', '.yaml', '.md', '.txt', '.rst',
        '.ps1', '.psm1', '.psd1', '.cmd', '.bat', '.sh', '.cpp', '.h',
        '.ts', '.tsx', '.js', '.jsx', '.mjs', '.cjs',
        '.css', '.scss', '.sass', '.less', '.html', '.htm',
        '.sql', '.csv', '.env', '.sample', '.png', '.glsl', '.svg', '.ico'
    ) | ForEach-Object { [void]$allowedExtensions.Add($_) }

    $allowedExtensionlessNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    @(
        'Dockerfile',
        'LICENSE',
        'README',
        'Makefile',
        '.editorconfig',
        '.gitattributes',
        '.gitignore',
        '.ignore',
        '.dockerignore'
    ) | ForEach-Object { [void]$allowedExtensionlessNames.Add($_) }

    $files = Get-ChildItem -Path . -Recurse -File -Force |
        Where-Object {
            $fullName = $_.FullName
            $extension = $_.Extension
            $name = $_.Name
            $isPackageFile = Test-IsPackagesPath -Path $fullName
            $isAllowedByName = [string]::IsNullOrEmpty($extension) -and $allowedExtensionlessNames.Contains($name)
            $isAllowedByExtension = $allowedExtensions.Contains($extension)

            $extension -ne '.zip' -and
            $fullName -ne $zipPath -and
            $name -notmatch $zipPattern -and
            ($isPackageFile -or (
                -not (Test-IsExcludedPath -Path $fullName) -and
                ($isAllowedByName -or $isAllowedByExtension) -and
                (Test-IsLikelyTextFile -Path $fullName)
            ))
        }

    if (-not $files -or $files.Count -eq 0) { throw "No files to archive." }

    Add-Type -AssemblyName System.IO.Compression -ErrorAction SilentlyContinue
    Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue

    $seenEntryNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $fs = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::Create)
    try {
        $zip = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create, $false)
        try {
            foreach ($f in $files) {
                $rel = Get-RelativePath -Path $f.FullName
                $entryName = (Get-RenamedValue -Value $rel -RelativePath $rel) -replace '\\', '/'
                if (-not $seenEntryNames.Add($entryName)) {
                    throw "Duplicate zip entry name detected after rename transformation: $entryName"
                }

                if ($renameRequested -and -not (Test-IsPackagesPath -Path $f.FullName)) {
                    $content = [System.IO.File]::ReadAllText($f.FullName)
                    $content = Get-RenamedValue -Value $content -RelativePath $rel

                    $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
                    $entryStream = $entry.Open()
                    try {
                        $writer = New-Object System.IO.StreamWriter($entryStream, [System.Text.UTF8Encoding]::new($false))
                        try {
                            $writer.Write($content)
                        }
                        finally {
                            $writer.Dispose()
                        }
                    }
                    finally {
                        $entryStream.Dispose()
                    }
                }
                else {
                    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
                }
            }
        }
        finally {
            $zip.Dispose()
        }
    }
    finally {
        $fs.Dispose()
    }

    Write-Host "Created $zipName at $root"
}
finally {
    Pop-Location
}
