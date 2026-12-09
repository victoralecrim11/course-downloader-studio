param(
    [string]$VerifiedSingle,
    [string]$VerifiedMulti
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $repo 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$singleName = 'CourseDownloaderStudio-single-file'
$multiName = 'CourseDownloaderStudio-multi-file'
$legacy = @(
    'CourseDownloaderStudio-single-file-import-fix',
    'CourseDownloaderStudio-single-file-titles',
    'CourseDownloaderStudio-single-file-modules',
    'CourseDownloaderStudio-single-file-local-library',
    'CourseDownloaderStudio-multi-file-fixed',
    'CourseDownloaderStudio-multi-file-import-fix',
    'CourseDownloaderStudio-multi-file-titles',
    'CourseDownloaderStudio-multi-file-modules',
    'CourseDownloaderStudio-multi-file-local-library',
    'CourseDownloaderStudio-win-x64'
)
function Assert-SafePackage([string]$path) {
    if (!(Test-Path -LiteralPath $path)) { return }
    $dir = Get-Item -LiteralPath $path -Force
    if (!$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Unsafe package path: $path" }
    $items = @(Get-ChildItem -LiteralPath $path -Recurse -Force)
    if (@($items | Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Extension -match '^\.(mp4|mkv|webm|avi|mov|m4v|ts|m3u8|mp3|wav|csv|jsonl)$' }).Count -gt 0) {
        throw "Possible user data or link in package: $path. Review manually."
    }
    if (!(Test-Path -LiteralPath (Join-Path $path 'CourseDownloaderStudio.exe') -PathType Leaf)) { throw "Not a recognized package: $path" }
    foreach ($process in @(Get-Process CourseDownloaderStudio -ErrorAction SilentlyContinue)) {
        if ($process.Path -and $process.Path.StartsWith($dir.FullName + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Close Course Downloader Studio (PID $($process.Id)) before replacing $path."
        }
    }
}
if ([bool]$VerifiedSingle -ne [bool]$VerifiedMulti) { throw 'Provide both verified packages or neither.' }
if (!$VerifiedSingle) {
    $stage = Join-Path $artifacts ('.stage-' + [Guid]::NewGuid().ToString('N'))
    $VerifiedSingle = Join-Path $stage $singleName
    $VerifiedMulti = Join-Path $stage $multiName
    & (Join-Path $PSScriptRoot 'publish-single-file.ps1') -OutputDirectory $VerifiedSingle
    & (Join-Path $PSScriptRoot 'publish-portable.ps1') -OutputDirectory $VerifiedMulti
}
$VerifiedSingle = [IO.Path]::GetFullPath($VerifiedSingle)
$VerifiedMulti = [IO.Path]::GetFullPath($VerifiedMulti)
foreach ($source in @($VerifiedSingle,$VerifiedMulti)) {
    if (!$source.StartsWith($artifacts + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Source must be inside artifacts.' }
    Assert-SafePackage $source
    if (!(Test-Path -LiteralPath (Join-Path $source 'CourseDownloaderStudio.exe') -PathType Leaf)) { throw "Missing verified executable: $source" }
}
if (@(Get-ChildItem -LiteralPath $VerifiedSingle -Force).Count -ne 1) { throw 'Invalid single-file package.' }
if (!(Test-Path -LiteralPath (Join-Path $VerifiedMulti 'SHA256SUMS.txt'))) { throw 'Missing multi-file verification manifest.' }
$single = Join-Path $artifacts $singleName
$multi = Join-Path $artifacts $multiName
if ($VerifiedSingle -eq $single -or $VerifiedMulti -eq $multi -or $VerifiedSingle -eq $VerifiedMulti) { throw 'Use staged packages, not current directories.' }
$remove = @(@($single,$multi) + @($legacy | ForEach-Object { Join-Path $artifacts $_ }) | Where-Object { $_ -ne $VerifiedSingle -and $_ -ne $VerifiedMulti -and (Test-Path -LiteralPath $_) } | Select-Object -Unique)
foreach ($path in $remove) { Assert-SafePackage $path }
# Preserve the current packages until both replacements have been moved into place.
$backup = Join-Path $artifacts ('.backup-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $backup | Out-Null
$old = @()
$new = @()
try {
    foreach ($path in @($single,$multi)) {
        if (Test-Path -LiteralPath $path) {
            $saved = Join-Path $backup (Split-Path $path -Leaf)
            Move-Item -LiteralPath $path -Destination $saved
            $old += @{ Original = $path; Saved = $saved }
        }
    }
    Move-Item -LiteralPath $VerifiedSingle -Destination $single
    $new += @{ Original = $VerifiedSingle; Current = $single }
    Move-Item -LiteralPath $VerifiedMulti -Destination $multi
    $new += @{ Original = $VerifiedMulti; Current = $multi }
} catch {
    foreach ($item in $new) { Move-Item -LiteralPath $item.Current -Destination $item.Original }
    foreach ($item in $old) { Move-Item -LiteralPath $item.Saved -Destination $item.Original }
    throw
}
foreach ($item in $old) { Remove-Item -LiteralPath $item.Saved -Recurse -Force }
Remove-Item -LiteralPath $backup
foreach ($path in $remove) {
    if ($path -ne $single -and $path -ne $multi) { Remove-Item -LiteralPath $path -Recurse -Force }
}
if ($stage -and @(Get-ChildItem -LiteralPath $stage -Force).Count -eq 0) { Remove-Item -LiteralPath $stage }
Write-Host 'Current packages:'
Get-ChildItem -LiteralPath $artifacts -Directory | Select-Object Name
