param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../artifacts/CourseDownloaderStudio-win-x64')
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $out) {
    if (@(Get-ChildItem -LiteralPath $out -Force).Count -gt 0) {
        throw "Use an empty output directory: $out"
    }
}
New-Item -ItemType Directory -Force -Path $out | Out-Null
$project = Join-Path $repo 'src/CourseDownloader.Desktop/CourseDownloader.Desktop.csproj'
$licenseArchive = Join-Path ([IO.Path]::GetTempPath()) ("studio-notices-" + [Guid]::NewGuid().ToString('N') + ".zip")
try {
    dotnet restore $project -r win-x64 -p:SelfContained=true -p:Configuration=Release -p:PublishSingleFile=false -p:PublishTrimmed=false --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed: $LASTEXITCODE" }
    python (Join-Path $repo 'scripts/collect-license-evidence.py') (Join-Path (Split-Path $project -Parent) 'obj/project.assets.json') $licenseArchive --bundle
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $licenseArchive -PathType Leaf)) { throw 'License archive generation failed.' }
    dotnet publish $project -c Release -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=false -p:PublishTrimmed=false "-p:CourseStudioLicenseArchive=$licenseArchive" -o $out --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $LASTEXITCODE" }
    Copy-Item -LiteralPath $licenseArchive -Destination (Join-Path $out 'THIRD-PARTY-NOTICES.zip')
}
finally {
    Remove-Item -LiteralPath $licenseArchive -Force -ErrorAction SilentlyContinue
}
# Self-contained WPF needs native runtime and framework files alongside the app.
$required = @('CourseDownloaderStudio.exe','CourseDownloaderStudio.dll','coreclr.dll','hostfxr.dll','PresentationFramework.dll')
foreach ($name in $required) {
    $path = Join-Path $out $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0) {
        throw "Missing package component: $name"
    }
}
[xml]$studioProject = Get-Content -LiteralPath $project -Raw
$expectedVersion = @($studioProject.Project.PropertyGroup.Version | Where-Object { $_ })[0]
$actualVersion = (Get-Item -LiteralPath (Join-Path $out 'CourseDownloaderStudio.exe')).VersionInfo.FileVersion
if ($actualVersion -ne "$expectedVersion.0") { throw "Executable version mismatch: $actualVersion expected $expectedVersion.0" }
$packageCheck = Start-Process -FilePath (Join-Path $out 'CourseDownloaderStudio.exe') -ArgumentList '--verify-package' -PassThru
if (!$packageCheck.WaitForExit(60000)) { $packageCheck.Kill($true); throw 'Package verification timed out.' }
if ($packageCheck.ExitCode -ne 0) { throw "Package verification failed: $($packageCheck.ExitCode)" }
# Exercise the WPF grid with a synthetic TXT before distributing the executable.
$importExe = Join-Path $out 'CourseDownloaderStudio.exe'
$importCheck = Start-Process -FilePath $importExe -ArgumentList '--verify-import' -PassThru
if (!$importCheck.WaitForExit(60000)) { $importCheck.Kill($true); throw 'Import regression timed out.' }
if ($importCheck.ExitCode -ne 0) { throw "Import regression failed: $($importCheck.ExitCode)" }
Write-Host 'PASS: TXT import and WPF progress binding'
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination (Join-Path $out 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $repo 'docs/PORTABLE.md') -Destination (Join-Path $out 'LEIA-ME.md')
Copy-Item -LiteralPath (Join-Path $repo 'docs/THIRD-PARTY.md') -Destination (Join-Path $out 'THIRD-PARTY.md')
Copy-Item -LiteralPath (Join-Path $repo 'docs/UPDATES.md') -Destination (Join-Path $out 'UPDATES.md')
$sha = git -C $repo rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source commit.' }
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$version = @($projectXml.Project.PropertyGroup.Version | Where-Object { $_ })[0]
if($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$'){throw 'Invalid package version'}
[IO.File]::WriteAllText((Join-Path $out 'BUILD-INFO.txt'),("Version: {0}{2}Commit: {1}{2}" -f $version,$sha,[Environment]::NewLine),[Text.UTF8Encoding]::new($false))
Get-ChildItem -LiteralPath $out -Recurse -File | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($out.Length).TrimStart([char[]]@('\','/'))
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $relative"
} | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding utf8
Write-Host "Portable package verified: $out"
