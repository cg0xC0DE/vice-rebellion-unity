<#
.SYNOPSIS
    Download, SHA-256 verify, and extract the Vice Rebellion Unity Release asset pack (assets-v1).
#>
[CmdletBinding()]
param(
    [string]$Url = "https://github.com/cg0xC0DE/vice-rebellion-unity/releases/download/assets-v1/vice-rebellion-assets-v1.zip",
    [string]$LocalZip = "",
    [string]$TargetDir = "",
    [switch]$SkipVerify
)

$ErrorActionPreference = "Stop"
$ExpectedSha256 = "691cf780800f969017bf26b7c4f938460194e0353057d36c7f4a2f99a6087d04"

$RepoRoot = if ($TargetDir) { (Resolve-Path $TargetDir).Path } else { (Resolve-Path (Join-Path $PSScriptRoot "..")).Path }
$Cleanup = $false
$ZipPath = ""

try {
    if ($LocalZip) {
        $ZipPath = (Resolve-Path $LocalZip).Path
        if (-not (Test-Path $ZipPath -PathType Leaf)) {
            throw "Local zip not found: $LocalZip"
        }
    } else {
        $Cleanup = $true
        $ZipPath = Join-Path ([System.IO.Path]::GetTempPath()) ("vice-rebellion-assets-v1-" + [guid]::NewGuid().ToString("N") + ".zip")
        Write-Host "Downloading asset pack from:`n  $Url"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $wc = New-Object System.Net.WebClient
        $wc.Headers.Add("User-Agent", "vice-rebellion-unity-asset-fetcher/1.0")
        $wc.DownloadFile($Url, $ZipPath)
    }

    if (-not $SkipVerify) {
        $Actual = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($Actual -ne $ExpectedSha256) {
            throw "SHA-256 mismatch! Expected: $ExpectedSha256, Actual: $Actual"
        }
        Write-Host "SHA-256 verified: $Actual"
    }

    Write-Host "Extracting assets into $RepoRoot ..."
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    $count = 0
    $fullRoot = [System.IO.Path]::GetFullPath($RepoRoot)
    try {
        foreach ($entry in $archive.Entries) {
            if ([string]::IsNullOrEmpty($entry.Name)) { continue }
            $destPath = [System.IO.Path]::GetFullPath((Join-Path $fullRoot $entry.FullName))
            if (-not $destPath.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Path traversal blocked: $($entry.FullName)"
            }
            $destDir = [System.IO.Path]::GetDirectoryName($destPath)
            if (-not (Test-Path $destDir)) {
                New-Item -ItemType Directory -Path $destDir -Force | Out-Null
            }
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destPath, $true)
            $count++
        }
    } finally {
        $archive.Dispose()
    }

    Write-Host "Extracted $count asset/meta files into $RepoRoot"
    Write-Host "Done! Open this folder in Unity 6000.7.0f1 (Assets/Scenes/ViceMiamiUltra.unity)."
} finally {
    if ($Cleanup -and $ZipPath -and (Test-Path $ZipPath)) {
        Remove-Item $ZipPath -Force -ErrorAction SilentlyContinue
    }
}
