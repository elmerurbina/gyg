# Negocio+ | Instala o actualiza el servidor de base de datos en este equipo.
# Uso:  powershell -ExecutionPolicy Bypass -File instalar.ps1 [-Puerto 5440] [-CarpetaRespaldos D:\RespaldosNegocio]
# Es seguro ejecutarlo de nuevo: conserva los datos y las claves existentes.
param(
    [int]$Puerto = 5440,
    [string]$CarpetaRespaldos = "$env:USERPROFILE\Documents\RespaldosNegocioPlus"
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function New-Clave {
    $bytes = New-Object byte[] 24
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes); $rng.Dispose()
    return -join ($bytes | ForEach-Object { $_.ToString('x2') })
}
function Write-Texto([string]$Ruta, [string]$Texto) {
    [IO.File]::WriteAllText($Ruta, $Texto, (New-Object System.Text.UTF8Encoding $false))
    # Contiene claves: solo el usuario actual puede leerlo.
    icacls $Ruta /inheritance:r /grant:r "$($env:USERNAME):F" | Out-Null
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    throw 'Docker Desktop no está instalado. Descárguelo de https://www.docker.com/products/docker-desktop y vuelva a ejecutar este instalador.'
}
docker info --format '{{.ServerVersion}}' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop no está iniciado. Ábralo y vuelva a intentar.' }

$envFile = Join-Path $PSScriptRoot '.env'
if (-not (Test-Path $envFile)) {
    if (docker volume ls -q --filter 'name=^negocioplus_datos$') { throw 'Ya existen datos de Negocio+ en este equipo pero falta el archivo .env original. Recupérelo antes de continuar.' }
    New-Item -ItemType Directory -Force $CarpetaRespaldos | Out-Null
    Write-Texto $envFile (@(
        "PUERTO=$Puerto", 'DIRECCION=127.0.0.1',
        "CARPETA_RESPALDOS=$($CarpetaRespaldos.Replace('\','/'))",
        "CLAVE_SUPERUSUARIO=$(New-Clave)", "CLAVE_APP=$(New-Clave)", '') -join "`n")
}
$cfg = @{}
Get-Content $envFile -Encoding UTF8 | Where-Object { $_ -match '^([A-Z_]+)=(.*)$' } | ForEach-Object { $cfg[$Matches[1]] = $Matches[2] }

docker compose up -d
if ($LASTEXITCODE -ne 0) { throw 'No se pudo iniciar el servidor. Revise: docker compose logs' }

$conexion = Join-Path $PSScriptRoot 'conexion-local.json'
Write-Texto $conexion (ConvertTo-Json ([ordered]@{
    modo = 'local'; servidor = 'localhost'; puerto = [int]$cfg.PUERTO; base = 'negocioplus'
    usuario = 'negocioplus_app'; clave = $cfg.CLAVE_APP; certificadoCa = $null }))

Write-Host ''
Write-Host 'Servidor de Negocio+ listo.' -ForegroundColor Green
Write-Host "  Respaldos automáticos en: $($cfg.CARPETA_RESPALDOS)"
Write-Host "  Abra Negocio+ e importe el archivo de conexión: $conexion"
Write-Host '  Active "Start Docker Desktop when you sign in" en Docker Desktop para que el servidor inicie con Windows.'
