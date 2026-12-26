# Negocio+ | Genera los archivos para instalar la base de datos con pgAdmin, sin Docker.
#   preparar-sql.ps1 [-Puerto 5432]   instalación nueva: 1-usuarios.sql, 2-base.sql, 3-despues-de-restaurar.sql y conexion-local.json
#   preparar-sql.ps1 -Desde 5         actualización: actualizar.sql con las migraciones 005 en adelante
param([int]$Puerto = 5432, [int]$Desde = 0)
$ErrorActionPreference = 'Stop'
$comun = Join-Path $PSScriptRoot '..\comun'
$utf8 = New-Object System.Text.UTF8Encoding $false

function Read-Sql([string]$Ruta) { return [IO.File]::ReadAllText((Resolve-Path $Ruta).Path, $utf8) }
function Write-Archivo([string]$Nombre, [string[]]$Partes, [switch]$Secreto) {
    $ruta = Join-Path $PSScriptRoot $Nombre
    [IO.File]::WriteAllText($ruta, ($Partes -join "`n`n"), $utf8)
    # Contiene claves: solo el usuario actual puede leerlo.
    if ($Secreto) { icacls $ruta /inheritance:r /grant:r "$($env:USERNAME):F" | Out-Null }
    Write-Host "  $ruta"
}

$migraciones = @(Get-ChildItem (Join-Path $comun 'migraciones') -Filter '*.sql' | Sort-Object Name |
    Where-Object { [int]$_.Name.Substring(0, 3) -ge $Desde })
if ($migraciones.Count -eq 0) { throw "No hay migraciones desde la $Desde; la base ya está al día." }
# Cada migración queda registrada, igual que en el servidor con Docker.
$cambios = @('SET ROLE negocioplus_dueno;')
foreach ($m in $migraciones) { $cambios += (Read-Sql $m.FullName), "INSERT INTO migracion (nombre) VALUES ('$($m.Name)');" }
$cambios += 'RESET ROLE;'
# permisos.sql usa variables de psql, que pgAdmin no entiende.
$permisos = (Read-Sql (Join-Path $comun 'permisos.sql')).Replace(':"app"', 'negocioplus_app').Replace(':"dueno"', 'negocioplus_dueno')
$acceso = @'
REVOKE ALL ON DATABASE negocioplus FROM PUBLIC;
GRANT CONNECT ON DATABASE negocioplus TO negocioplus_app;
ALTER DATABASE negocioplus SET timezone TO 'America/Managua';
'@
$fin = "SELECT 'Base de Negocio+ lista' AS resultado, count(*) AS migraciones FROM migracion;"

if ($Desde -gt 0) {
    Write-Host 'Archivo creado:' -ForegroundColor Green
    Write-Archivo 'actualizar.sql' ($cambios + $permisos + $fin)
    return
}

# Repetirlo cambiaría la clave de conexión de una instalación que ya funciona.
if (Test-Path (Join-Path $PSScriptRoot 'conexion-local.json')) { throw 'Los archivos ya existen. Para una instalación nueva, mueva antes conexion-local.json a otra carpeta.' }
$bytes = New-Object byte[] 24
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($bytes); $rng.Dispose()
$clave = -join ($bytes | ForEach-Object { $_.ToString('x2') })

Write-Host 'Archivos creados:' -ForegroundColor Green
Write-Archivo '1-usuarios.sql' -Secreto @"
CREATE ROLE negocioplus_dueno NOLOGIN;
CREATE ROLE negocioplus_app LOGIN NOINHERIT CONNECTION LIMIT 40 PASSWORD '$clave';
ALTER ROLE negocioplus_app SET statement_timeout TO '60s';
ALTER ROLE negocioplus_app SET idle_in_transaction_session_timeout TO '60s';
"@
Write-Archivo '2-base.sql' (@(@'
CREATE EXTENSION IF NOT EXISTS pgcrypto;
ALTER SCHEMA public OWNER TO negocioplus_dueno;
CREATE TABLE migracion (nombre TEXT PRIMARY KEY, aplicada_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP);
ALTER TABLE migracion OWNER TO negocioplus_dueno;
'@) + $cambios + $permisos + $acceso + $fin)
Write-Archivo '3-despues-de-restaurar.sql' @($permisos, $acceso, $fin)
Write-Archivo 'conexion-local.json' -Secreto (ConvertTo-Json ([ordered]@{
    modo = 'local'; servidor = 'localhost'; puerto = $Puerto; base = 'negocioplus'
    usuario = 'negocioplus_app'; clave = $clave; certificadoCa = $null }))
