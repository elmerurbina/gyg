#!/usr/bin/env bash
# Administración de los negocios alojados en la nube de CodeTree.
#   ./negocios.sh crear "Nombre del negocio"     crea su base aislada y el archivo de conexión
#   ./negocios.sh listar
#   ./negocios.sh actualizar                     aplica migraciones a todos los negocios
#   ./negocios.sh suspender <codigo>
#   ./negocios.sh reactivar <codigo>
#   ./negocios.sh respaldar                      respalda todos ahora
#   ./negocios.sh restaurar <codigo> <archivo.dump>   (también sirve para subir un respaldo local a la nube)
set -euo pipefail
cd "$(dirname "$0")"
export MSYS_NO_PATHCONV=1
dc() { docker compose "$@"; }
sql() { dc exec -T -u postgres db psql -X -q -At -v ON_ERROR_STOP=1 -d postgres "$@"; }
env_var() { grep -E "^$1=" .env | tail -1 | cut -d= -f2- | tr -d '\r'; }
validar() {
    local n=0
    if [[ "$1" =~ ^neg_[0-9a-f]{8}$ ]]; then
        n=$(echo "SELECT count(*) FROM negocio_registrado WHERE codigo = :'c'" | sql -v c="$1" | tr -d '\r')
    fi
    [ "$n" = 1 ] || { echo "No existe el negocio: $1" >&2; exit 1; }
}

sql <<'SQL'
SET client_min_messages TO warning;
CREATE TABLE IF NOT EXISTS negocio_registrado (codigo TEXT PRIMARY KEY, nombre TEXT NOT NULL,
    activo BOOLEAN NOT NULL DEFAULT TRUE, creado_en TIMESTAMPTZ NOT NULL DEFAULT now());
SQL

case "${1:-}" in
crear)
    nombre="${2:?Indique el nombre del negocio}"
    codigo="neg_$(openssl rand -hex 4)"
    CLAVE_APP="$(openssl rand -hex 24)"; export CLAVE_APP
    dc exec -T -u postgres -e CLAVE_APP db sh /negocioplus/scripts/provisionar.sh "$codigo" < /dev/null
    echo "INSERT INTO negocio_registrado (codigo, nombre) VALUES (:'c', :'n')" | sql -v c="$codigo" -v n="$nombre"
    puerto="$(env_var PUERTO)"
    umask 077; mkdir -p conexiones
    ca="$(dc exec -T db cat /certs/ca.crt < /dev/null | tr -d '\r' | awk '{printf "%s\\n", $0}')"
    cat > "conexiones/$codigo.json" <<JSON
{
  "modo": "nube",
  "servidor": "$(env_var DOMINIO)",
  "puerto": ${puerto:-5432},
  "base": "$codigo",
  "usuario": "${codigo}_app",
  "clave": "$CLAVE_APP",
  "certificadoCa": "$ca"
}
JSON
    echo "Negocio creado: $codigo ($nombre)"
    echo "Entregue al cliente por un medio seguro: conexiones/$codigo.json" ;;
listar)
    echo "SELECT codigo, CASE WHEN activo THEN 'activo' ELSE 'suspendido' END, nombre FROM negocio_registrado ORDER BY creado_en" | sql ;;
actualizar)
    for c in $(echo "SELECT codigo FROM negocio_registrado ORDER BY 1" | sql | tr -d '\r'); do
        dc exec -T -u postgres db sh /negocioplus/scripts/provisionar.sh "$c" < /dev/null
    done ;;
suspender)
    validar "${2:-}"
    sql -v r="${2}_app" -v c="$2" <<'SQL'
ALTER ROLE :"r" NOLOGIN;
UPDATE negocio_registrado SET activo = FALSE WHERE codigo = :'c';
SELECT 'Conexiones cerradas: ' || count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE usename = :'r';
SQL
    ;;
reactivar)
    validar "${2:-}"
    sql -v r="${2}_app" -v c="$2" <<'SQL'
ALTER ROLE :"r" LOGIN;
UPDATE negocio_registrado SET activo = TRUE WHERE codigo = :'c';
SQL
    ;;
respaldar)
    dc exec -T respaldos sh /negocioplus/scripts/respaldar.sh < /dev/null ;;
restaurar)
    validar "${2:-}"
    dc exec -T -u postgres db sh -c 'umask 077; cat > /tmp/restaurar.dump' < "${3:?Indique el archivo .dump}"
    dc exec -T -u postgres db sh /negocioplus/scripts/restaurar.sh "$2" /tmp/restaurar.dump < /dev/null ;;
*)
    sed -n '2,10p' "$0"; exit 1 ;;
esac
