<#
.SYNOPSIS
    Gera credenciais aleatórias locais para o compose isolado do k6.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$environmentFile = Join-Path $repositoryRoot '.env.k6.local'

if (Test-Path -LiteralPath $environmentFile) {
    throw '.env.k6.local já existe. Preserve-o para reutilizar o banco ou remova-o apenas ao recriar o ambiente descartável.'
}

$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()

function New-K6Secret {
    param([switch]$GrafanaPassword)

    $bytes = New-Object byte[] 32
    $random.GetBytes($bytes)
    $secret = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    if ($GrafanaPassword) {
        $secret += 'aA1!'
    }
    return $secret
}

$seedPassword = New-K6Secret -GrafanaPassword
$grafanaPassword = New-K6Secret -GrafanaPassword
$lines = @(
    "K6_POSTGRES_PASSWORD=$(New-K6Secret)"
    "K6_JWT_SIGNING_KEY=$(New-K6Secret)"
    "K6_SEED_PASSWORD=$seedPassword"
    "K6_MAIL_PASSWORD=$(New-K6Secret)"
    "K6_STORAGE_ACCESS_KEY=$(New-K6Secret)"
    "K6_STORAGE_SECRET_KEY=$(New-K6Secret)"
    "K6_ACCESS_CODE_KEY=$(New-K6Secret)"
    "K6_GRAFANA_ADMIN_PASSWORD=$grafanaPassword"
    'K6_AUTH_EMAIL=dev-test@ifpe.edu.br'
    'K6_USER_COUNT=30'
)

[IO.File]::WriteAllLines($environmentFile, $lines, [Text.UTF8Encoding]::new($false))
$random.Dispose()

Write-Host 'Arquivo .env.k6.local criado com valores aleatórios; ele é ignorado pelo Git.' -ForegroundColor Green
Write-Host 'A senha do Grafana local está no arquivo como K6_GRAFANA_ADMIN_PASSWORD.'
