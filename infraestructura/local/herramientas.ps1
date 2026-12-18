# Negocio+ | Mantenimiento del servidor local.
#   .\herramientas.ps1 respaldar
#   .\herramientas.ps1 restaurar -Archivo C:\ruta\negocioplus-20260101-120000.dump
#   .\herramientas.ps1 importar  -Archivo C:\ruta\sacuanjoche.sql     (datos del sistema anterior, solo en instalación nueva)
#   .\herramientas.ps1 estado
param(
    [Parameter(Mandatory = $true)][ValidateSet('respaldar', 'restaurar', 'importar', 'estado')][string]$Accion,
    [string]$Archivo
)
$ErrorActionPreference = 'Stop'
if ($Accion -in 'restaurar', 'importar') {
    if (-not $Archivo) { throw 'Indique -Archivo.' }
    $Archivo = (Resolve-Path $Archivo).Path
}
Set-Location $PSScriptRoot

function Invoke-ConArchivo([string]$Script) {
    docker compose cp $Archivo db:/tmp/entrada
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo copiar el archivo.' }
    docker compose exec -T db chown postgres:postgres /tmp/entrada
    docker compose exec -T -u postgres db sh "/negocioplus/scripts/$Script" negocioplus /tmp/entrada
    $codigo = $LASTEXITCODE
    docker compose exec -T db rm -f /tmp/entrada
    if ($codigo -ne 0) { throw 'La operación falló; los datos actuales no se modificaron.' }
}

switch ($Accion) {
    'respaldar' { docker compose exec -T respaldos sh /negocioplus/scripts/respaldar.sh }
    'restaurar' { Invoke-ConArchivo 'restaurar.sh' }
    'importar'  { Invoke-ConArchivo 'importar-legado.sh' }
    'estado'    { docker compose ps -a; docker compose logs --tail 5 respaldos }
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
