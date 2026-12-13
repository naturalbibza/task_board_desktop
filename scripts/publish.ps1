<#
.SYNOPSIS
    Собирает portable-версию Task Board Desktop: self-contained single-file exe + zip.

.DESCRIPTION
    Публикует WPF-клиент под win-x64, переименовывает exe в TaskBoard.exe,
    кладёт рядом appsettings.json (необязательный) и упаковывает в zip
    в каталог artifacts. Установщик не создаётся.

.PARAMETER Runtime
    RID для публикации. По умолчанию win-x64.

.PARAMETER Configuration
    Конфигурация сборки. По умолчанию Release.

.PARAMETER Version
    Переопределить версию (по умолчанию из Directory.Build.props).

.PARAMETER Sign
    Подписать exe самоподписанным сертификатом через scripts/sign.ps1.

.PARAMETER NoZip
    Не создавать zip-архив.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/publish.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/publish.ps1 -Sign
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',

    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [string]$Version = '',

    [switch]$Sign,

    [switch]$NoZip
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    $propsPath = Join-Path $root 'Directory.Build.props'
    $props = [xml](Get-Content -Raw $propsPath)
    $versionText = ($props.Project.PropertyGroup | Where-Object { $_.Version } |
        Select-Object -First 1).Version
    if ($Version) {
        $versionText = $Version
    }
    if (-not $versionText) {
        throw 'Не удалось определить версию: задайте -Version или Directory.Build.props.'
    }

    $project = Join-Path $root 'src\TaskBoard.Desktop\TaskBoard.Desktop.csproj'
    $artifactRoot = Join-Path $root 'artifacts'
    $portableDir = Join-Path $artifactRoot 'portable'

    if (Test-Path $portableDir) {
        Remove-Item -Recurse -Force $portableDir
    }
    New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
    New-Item -ItemType Directory -Force -Path $artifactRoot | Out-Null

    Write-Host "Публикация Task Board Desktop $versionText ($Runtime)..." -ForegroundColor Cyan
    $publishArgs = @(
        'publish', $project,
        '-c', $Configuration,
        '-r', $Runtime,
        '--self-contained', 'true',
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        "-p:Version=$versionText",
        '-o', $portableDir
    )

    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish завершился с кодом $LASTEXITCODE"
    }

    $sourceExe = Join-Path $portableDir 'TaskBoard.Desktop.exe'
    if (-not (Test-Path $sourceExe)) {
        throw "Не найден $sourceExe после публикации."
    }

    $exePath = Join-Path $portableDir 'TaskBoard.exe'
    Move-Item -Force $sourceExe $exePath

    Get-ChildItem $portableDir -Filter '*.pdb' -ErrorAction SilentlyContinue |
        Remove-Item -Force
    Get-ChildItem $portableDir -Filter '*.xml' -ErrorAction SilentlyContinue |
        Remove-Item -Force

    if ($Sign) {
        Write-Host 'Подпись exe...' -ForegroundColor Cyan
        & (Join-Path $PSScriptRoot 'sign.ps1') -ExePath $exePath
    }

    $exeItem = Get-Item $exePath
    $sizeMb = [math]::Round($exeItem.Length / 1MB, 1)
    Write-Host ("exe: {0} ({1} МБ)" -f $exeItem.FullName, $sizeMb) -ForegroundColor Green

    if (-not $NoZip) {
        $zipPath = Join-Path $artifactRoot ("TaskBoard-desktop-{0}-{1}.zip" -f $Runtime, $versionText)
        if (Test-Path $zipPath) {
            Remove-Item -Force $zipPath
        }

        Compress-Archive -Path (Join-Path $portableDir '*') -DestinationPath $zipPath -CompressionLevel Optimal
        $zipItem = Get-Item $zipPath
        $zipMb = [math]::Round($zipItem.Length / 1MB, 1)
        Write-Host ("zip: {0} ({1} МБ)" -f $zipItem.FullName, $zipMb) -ForegroundColor Green
    }

    $hash = Get-FileHash -Algorithm SHA256 $exePath
    Write-Host ("SHA256: {0}" -f $hash.Hash)
}
finally {
    Pop-Location
}
