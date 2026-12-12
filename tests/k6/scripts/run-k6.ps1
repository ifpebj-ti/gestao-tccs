<#
.SYNOPSIS
    Script facilitador para execução de testes de carga k6 (Local ou Docker).

.PARAMETER Scenario
    Nome do cenário a executar: 'smoke' (~100 reqs), 'load' (~1.000 reqs) ou 'stress' (~5.000 - 10.000 reqs).

.PARAMETER BaseUrl
    URL base da API backend (padrão: http://gestao-backend:8080 para Docker ou http://localhost:8080 para execução local).

.PARAMETER Email
    E-mail de uma conta sintética. Também pode ser definido em K6_AUTH_EMAIL.

.PARAMETER Password
    Senha da conta sintética. Também pode ser definida em K6_AUTH_PASSWORD.

.PARAMETER Network
    Nome da rede Docker do Docker Compose (padrão: gestao-tccs_back_net).

.PARAMETER UseDocker
    Força o uso do Docker com a imagem 'grafana/k6'.
#>

param(
    [ValidateSet('smoke', 'load', 'stress')]
    [string]$Scenario = 'smoke',

    [string]$BaseUrl,
    [string]$Email = $env:K6_AUTH_EMAIL,
    [string]$Password = $env:K6_AUTH_PASSWORD,
    [string]$Network = 'gestao-tccs_back_net',
    [switch]$UseDocker
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$k6RootDir = Split-Path -Parent $scriptDir
$targetScenarioFile = "scenarios/$Scenario.js"
$fullScenarioPath = Join-Path $k6RootDir $targetScenarioFile

if (-not (Test-Path $fullScenarioPath)) {
    Write-Error "Cenário não encontrado: $fullScenarioPath"
    exit 1
}

if ([string]::IsNullOrWhiteSpace($Email) -or [string]::IsNullOrWhiteSpace($Password)) {
    Write-Error 'Defina K6_AUTH_EMAIL e K6_AUTH_PASSWORD localmente ou informe -Email e -Password.'
    exit 1
}

$hasLocalK6 = (Get-Command k6 -ErrorAction SilentlyContinue) -ne $null
$shouldUseDocker = $UseDocker -or (-not $hasLocalK6)

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " [k6] Teste de Carga e Performance - Gestão de TCCs" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "Cenário: $Scenario"
Write-Host "Arquivo: $fullScenarioPath"

if ($shouldUseDocker) {
    Write-Host "Modo de execução: Docker (grafana/k6)" -ForegroundColor Yellow

    # Se a URL não foi explicitada, conecta diretamente ao serviço gestao-backend dentro da rede Docker
    if (-not $BaseUrl) {
        $dockerBaseUrl = 'http://gestao-backend:8080'
    } else {
        # Se foi passado localhost:8080 ou 127.0.0.1:8080, converte para gestao-backend:8080
        $dockerBaseUrl = $BaseUrl.Replace('localhost:8080', 'gestao-backend:8080').Replace('127.0.0.1:8080', 'gestao-backend:8080')
        $dockerBaseUrl = $dockerBaseUrl.Replace('localhost', 'host.docker.internal').Replace('127.0.0.1', 'host.docker.internal')
    }

    Write-Host "URL de destino no Docker: $dockerBaseUrl"

    # Monta o volume da pasta tests/k6 no container
    $volumeMount = "${k6RootDir}:/scripts"

    $dockerArgs = @(
        "run", "--rm", "-i"
    )

    if ($Network) {
        $dockerArgs += @("--network", $Network)
        Write-Host "Rede Docker: $Network" -ForegroundColor DarkGray
    }

    $dockerArgs += @(
        "-v", "$volumeMount",
        "-e", "BASE_URL=$dockerBaseUrl",
        "-e", "AUTH_EMAIL=$Email",
        "-e", "AUTH_PASSWORD=$Password",
        "grafana/k6", "run", "/scripts/$targetScenarioFile"
    )

    Write-Host "Executando k6 no Docker; valores de autenticação omitidos." -ForegroundColor DarkGray
    & docker @dockerArgs
} else {
    Write-Host "Modo de execução: CLI k6 local" -ForegroundColor Green
    $localBaseUrl = if ($BaseUrl) { $BaseUrl } else { 'http://localhost:8080' }
    Write-Host "URL: $localBaseUrl"

    $env:BASE_URL = $localBaseUrl
    $env:AUTH_EMAIL = $Email
    $env:AUTH_PASSWORD = $Password

    Push-Location $k6RootDir
    try {
        & k6 run $targetScenarioFile
    } finally {
        Pop-Location
    }
}
