<#
.SYNOPSIS
    Подписывает portable exe самоподписанным code-signing сертификатом.

.DESCRIPTION
    Ищет сертификат CN=Task Board Desktop в хранилище CurrentUser\My.
    Если сертификата нет — создаёт самоподписанный (срок 5 лет) и использует его.
    Приватный ключ остаётся в хранилище пользователя; pfx/cer не коммитятся.
    Публичный .cer сохраняется в artifacts/certs для добавления в доверенные.

.PARAMETER ExePath
    Путь к exe. По умолчанию artifacts/portable/TaskBoard.exe.

.PARAMETER Subject
    Subject сертификата. По умолчанию CN=Task Board Desktop.

.PARAMETER PfxPath
    Дополнительно экспортировать сертификат с приватным ключом в pfx (не коммитить!).

.PARAMETER PfxPassword
    Пароль для pfx (SecureString).

.PARAMETER NoTimestamp
    Не ставить метку времени (для офлайн-среды).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/sign.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/sign.ps1 -PfxPath D:\secrets\taskboard.pfx
#>
[CmdletBinding()]
param(
    [string]$ExePath = '',

    [string]$Subject = 'CN=Task Board Desktop',

    [string]$PfxPath = '',

    [System.Security.SecureString]$PfxPassword,

    [switch]$NoTimestamp
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $ExePath) {
    $ExePath = Join-Path $root 'artifacts\portable\TaskBoard.exe'
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path

$codeSigningOid = '1.3.6.1.5.5.7.3.3'
$cert = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object {
        $_.Subject -eq $Subject -and
        $_.HasPrivateKey -and
        (@($_.EnhancedKeyUsageList | ForEach-Object { $_.ObjectId }) -contains $codeSigningOid)
    } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1

if (-not $cert) {
    Write-Host "Создаю самоподписанный code-signing сертификат $Subject..." -ForegroundColor Cyan
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -CertStoreLocation Cert:\CurrentUser\My `
        -KeyExportPolicy Exportable `
        -KeyAlgorithm RSA `
        -KeyLength 3072 `
        -HashAlgorithm SHA256 `
        -NotAfter (Get-Date).AddYears(5)
}

Write-Host ("Сертификат: {0}" -f $cert.Thumbprint) -ForegroundColor Cyan

$certDir = Join-Path $root 'artifacts\certs'
New-Item -ItemType Directory -Force -Path $certDir | Out-Null
$cerPath = Join-Path $certDir 'task-board-desktop.cer'
Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
Write-Host ("Публичный сертификат: {0}" -f $cerPath)

if ($PfxPath) {
    $pfxDirectory = Split-Path -Parent $PfxPath
    if ($pfxDirectory) {
        New-Item -ItemType Directory -Force -Path $pfxDirectory | Out-Null
    }
    if (-not $PfxPassword) {
        $PfxPassword = Read-Host -AsSecureString 'Пароль для pfx'
    }
    Export-PfxCertificate -Cert $cert -FilePath $PfxPath -Password $PfxPassword | Out-Null
    Write-Host ("pfx (не коммитить): {0}" -f $PfxPath) -ForegroundColor Yellow
}

function Find-SignTool {
    $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $bases = @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin",
        "${env:ProgramFiles}\Windows Kits\10\bin"
    ) | Where-Object { $_ -and (Test-Path $_) }

    foreach ($base in $bases) {
        $candidate = Get-ChildItem -Path $base -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($candidate) {
            return $candidate.FullName
        }
    }

    return $null
}

$timestampUrl = 'http://timestamp.digicert.com'
$signTool = Find-SignTool

if ($signTool) {
    Write-Host ("signtool: {0}" -f $signTool)
    $arguments = @('sign', '/sha1', $cert.Thumbprint, '/fd', 'SHA256')
    if (-not $NoTimestamp) {
        $arguments += @('/tr', $timestampUrl, '/td', 'SHA256')
    }
    $arguments += $ExePath

    & $signTool @arguments
    if ($LASTEXITCODE -ne 0 -and -not $NoTimestamp) {
        Write-Warning 'Не удалось поставить метку времени — повторяю подпись без неё.'
        & $signTool sign /sha1 $cert.Thumbprint /fd SHA256 $ExePath
    }
    if ($LASTEXITCODE -ne 0) {
        throw "signtool завершился с кодом $LASTEXITCODE"
    }
}
else {
    Write-Host 'signtool.exe не найден — подписываю через Set-AuthenticodeSignature.' -ForegroundColor Yellow
    try {
        if ($NoTimestamp) {
            Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert -HashAlgorithm SHA256 | Out-Null
        }
        else {
            Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $timestampUrl | Out-Null
        }
    }
    catch {
        Write-Warning ("Метка времени недоступна: {0}" -f $_.Exception.Message)
        Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert -HashAlgorithm SHA256 | Out-Null
    }
}

$signature = Get-AuthenticodeSignature -FilePath $ExePath
Write-Host ("Подпись: {0}" -f $signature.Status) -ForegroundColor Green
if ($signature.Status -eq 'UnknownError') {
    Write-Host 'UnknownError ожидаем для самоподписанного сертификата без доверия к корню.' -ForegroundColor Yellow
}
if ($signature.SignerCertificate) {
    Write-Host ("Кому выдан: {0}" -f $signature.SignerCertificate.Subject)
}
Write-Host ''
Write-Host 'Сертификат самоподписанный: на других ПК SmartScreen может предупреждать.' -ForegroundColor Yellow
Write-Host 'Доверие (необязательно, для текущего пользователя):'
Write-Host ("  certutil -addstore -user TrustedPublisher `"{0}`"" -f $cerPath)
Write-Host ("  certutil -addstore -user Root `"{0}`"" -f $cerPath)
