#Requires -Version 7.0
param(
    [string]$Executable = (Join-Path $env:LOCALAPPDATA 'HRM-AI/MinIO/minio.exe'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'HRM-AI/MinIO/data')
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Executable -PathType Leaf)) {
    throw 'Chưa tìm thấy minio.exe. Hãy xem bài 6 trong LEARNING.md hoặc truyền -Executable.'
}
$secretsPath = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Microsoft/UserSecrets/hrm-ai-backend-dotnet/secrets.json'
$secrets = Get-Content -LiteralPath $secretsPath -Raw | ConvertFrom-Json -AsHashtable
$accessKey = $secrets['Minio:AccessKey']
$secretKey = $secrets['Minio:SecretKey']
if (-not $accessKey -or -not $secretKey) {
    throw 'Cần lưu Minio:AccessKey và Minio:SecretKey trong .NET User Secrets của backend.'
}
New-Item -ItemType Directory -Path $DataDirectory -Force | Out-Null
$oldAccess = $env:MINIO_ROOT_USER
$oldSecret = $env:MINIO_ROOT_PASSWORD
$oldUpdate = $env:MINIO_UPDATE
try {
    $env:MINIO_ROOT_USER = $accessKey
    $env:MINIO_ROOT_PASSWORD = $secretKey
    $env:MINIO_UPDATE = 'off'
    & $Executable server --address '127.0.0.1:9100' --console-address '127.0.0.1:9101' $DataDirectory
    if ($LASTEXITCODE -ne 0) { throw "MinIO đã thoát với mã $LASTEXITCODE." }
} finally {
    $env:MINIO_ROOT_USER = $oldAccess
    $env:MINIO_ROOT_PASSWORD = $oldSecret
    $env:MINIO_UPDATE = $oldUpdate
}
