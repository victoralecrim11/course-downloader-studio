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
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $LASTEXITCODE" }
# Self-contained WPF needs native runtime and framework files alongside the app.
$required = @('CourseDownloaderStudio.exe','CourseDownloaderStudio.dll','coreclr.dll','hostfxr.dll','PresentationFramework.dll','N_m3u8DL-RE.exe','ffmpeg.exe')
foreach ($name in $required) {
    $path = Join-Path $out $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0) {
        throw "Missing package component: $name"
    }
}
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
if($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)
Get-ChildItem -LiteralPath $out -Recurse -File | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($out.Length).TrimStart([char[]]@('\','/'))
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $relative"
} | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding utf8
Write-Host "Portable package verified: $out"
){throw 'Invalid package version'}
[IO.File]::WriteAllText((Join-Path $out 'BUILD-INFO.txt'),"Version: $version`nCommit: $sha`n",[Text.UTF8Encoding]::new($false))
Get-ChildItem -LiteralPath $out -Recurse -File | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($out.Length).TrimStart([char[]]@('\','/'))
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $relative"
} | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding utf8
Write-Host "Portable package verified: $out"
