param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../artifacts/CourseDownloaderStudio-single-file')
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $out) -and @(Get-ChildItem -LiteralPath $out -Force).Count -gt 0) {
    throw "Use an empty output directory: $out"
}
New-Item -ItemType Directory -Force -Path $out | Out-Null
$project = Join-Path $repo 'src/CourseDownloader.Desktop/CourseDownloader.Desktop.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=embedded -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $LASTEXITCODE" }
$exe = Join-Path $out 'CourseDownloaderStudio.exe'
$items = @(Get-ChildItem -LiteralPath $out -Force)
if ($items.Count -ne 1 -or !(Test-Path -LiteralPath $exe -PathType Leaf) -or (Get-Item -LiteralPath $exe).Length -eq 0) {
    $items | Select-Object Name, Length | Format-Table
    throw 'Expected exactly one executable, with no sidecar files.'
}
# Check the actual bundle and both embedded engines, without accessing any video.
$process = Start-Process -FilePath $exe -ArgumentList '--verify-package' -PassThru
if (!$process.WaitForExit(120000)) {
    $process.Kill($true)
    throw 'Single-file verification timed out.'
}
if ($process.ExitCode -ne 0) { throw "Single-file verification failed: $($process.ExitCode)" }
# Exercise the WPF grid with a synthetic TXT before distributing the executable.
$importExe = Join-Path $out 'CourseDownloaderStudio.exe'
$importCheck = Start-Process -FilePath $importExe -ArgumentList '--verify-import' -PassThru
if (!$importCheck.WaitForExit(60000)) { $importCheck.Kill($true); throw 'Import regression timed out.' }
if ($importCheck.ExitCode -ne 0) { throw "Import regression failed: $($importCheck.ExitCode)" }
Write-Host 'PASS: TXT import and WPF progress binding'
$hash = Get-FileHash -LiteralPath $exe -Algorithm SHA256
Write-Host "Verified single EXE: $exe"
Write-Host "SHA256: $($hash.Hash)"
