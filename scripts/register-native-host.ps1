param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-p]{32}$')][string]$ExtensionId,
    [ValidateSet('Chrome','Edge')][string]$Browser = 'Chrome',
    [string]$ExecutablePath
)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$exe=if($ExecutablePath){$ExecutablePath}else{Join-Path $repo 'artifacts/CourseDownloaderStudio-single-file/CourseDownloaderStudio.exe'}
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Executável não encontrado. Publique o Studio ou informe -ExecutablePath.'}
$exe=(Resolve-Path -LiteralPath $exe).Path
if([IO.Path]::GetExtension($exe) -ne '.exe'){throw 'Informe o executável do Studio (.exe).'}
$folder=Join-Path $env:LOCALAPPDATA 'CourseDownloaderStudio/native-host'
New-Item -ItemType Directory -Force $folder | Out-Null
$manifest=Join-Path $folder "$Browser.json"
$json = @{name='com.coursestudio.capture';description='Course Downloader Studio';path=$exe;type='stdio';allowed_origins=@("chrome-extension://$ExtensionId/")} | ConvertTo-Json
[IO.File]::WriteAllText($manifest,$json, (New-Object System.Text.UTF8Encoding($false)))
$base=if($Browser -eq 'Chrome'){'HKCU:\Software\Google\Chrome\NativeMessagingHosts'}else{'HKCU:\Software\Microsoft\Edge\NativeMessagingHosts'}
$key=Join-Path $base 'com.coursestudio.capture'
New-Item -Path $key -Force | Out-Null
Set-Item -Path $key -Value $manifest
Write-Host 'Host registrado para a extensão informada. Políticas corporativas continuam aplicáveis.'
