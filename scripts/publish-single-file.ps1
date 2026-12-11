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
$licenseArchive = Join-Path ([IO.Path]::GetTempPath()) ("studio-notices-" + [Guid]::NewGuid().ToString('N') + ".zip")
try {
    dotnet restore $project -r win-x64 -p:SelfContained=true -p:Configuration=Release -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=embedded --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed: $LASTEXITCODE" }
    python (Join-Path $repo 'scripts/collect-license-evidence.py') (Join-Path (Split-Path $project -Parent) 'obj/project.assets.json') $licenseArchive --bundle
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $licenseArchive -PathType Leaf)) { throw 'License archive generation failed.' }
    dotnet publish $project -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=embedded "-p:CourseStudioLicenseArchive=$licenseArchive" -o $out --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $LASTEXITCODE" }
}
finally {
    Remove-Item -LiteralPath $licenseArchive -Force -ErrorAction SilentlyContinue
}
$exe = Join-Path $out 'CourseDownloaderStudio.exe'
$items = @(Get-ChildItem -LiteralPath $out -Force)
if ($items.Count -ne 1 -or !(Test-Path -LiteralPath $exe -PathType Leaf) -or (Get-Item -LiteralPath $exe).Length -eq 0) {
    $items | Select-Object Name, Length | Format-Table
    throw 'Expected exactly one executable, with no sidecar files.'
}
[xml]$studioProject = Get-Content -LiteralPath $project -Raw
$expectedVersion = @($studioProject.Project.PropertyGroup.Version | Where-Object { $_ })[0]
$actualVersion = (Get-Item -LiteralPath (Join-Path $out 'CourseDownloaderStudio.exe')).VersionInfo.FileVersion
if ($actualVersion -ne "$expectedVersion.0") { throw "Executable version mismatch: $actualVersion expected $expectedVersion.0" }
# Verify the bundle contains no legacy engines, and test external discovery.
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
