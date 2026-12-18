#!/bin/sh
# Crea (o actualiza) la base de datos de UN negocio. Es seguro ejecutarlo muchas veces.
# Uso: provisionar.sh <base>
# CLAVE_APP (entorno): contraseña del rol de la aplicación; vacía = conservar la actual.
set -eu
BASE="$1"
case "$BASE" in ''|*[!a-z0-9_]*) echo "Nombre de base inválido: $BASE" >&2; exit 1;; esac
DUENO="${BASE}_dueno"; APP="${BASE}_app"
DIR="${DIR_COMUN:-/negocioplus}"
export CLAVE_APP="${CLAVE_APP:-}"
sql() { psql -X -q -v ON_ERROR_STOP=1 "$@"; }

# \getenv: la clave no aparece en la lista de procesos.
sql -d postgres -v base="$BASE" -v dueno="$DUENO" -v app="$APP" <<'SQL'
\getenv clave CLAVE_APP
SELECT format('CREATE ROLE %I NOLOGIN', :'dueno') WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'dueno') \gexec
SELECT format('CREATE ROLE %I LOGIN NOINHERIT CONNECTION LIMIT 40', :'app') WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'app') \gexec
SELECT format('ALTER ROLE %I PASSWORD %L', :'app', :'clave') WHERE :'clave' <> '' \gexec
SELECT format('CREATE DATABASE %I OWNER %I ENCODING ''UTF8'' TEMPLATE template0', :'base', :'dueno')
 WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = :'base') \gexec
-- Aislamiento: ningún otro negocio puede siquiera conectarse a esta base.
REVOKE ALL ON DATABASE :"base" FROM PUBLIC;
REVOKE ALL ON DATABASE postgres FROM PUBLIC;
REVOKE ALL ON DATABASE template1 FROM PUBLIC;
GRANT CONNECT ON DATABASE :"base" TO :"app";
ALTER DATABASE :"base" SET timezone TO 'America/Managua';
ALTER ROLE :"app" SET statement_timeout TO '60s';
ALTER ROLE :"app" SET idle_in_transaction_session_timeout TO '60s';
SQL

sql -d "$BASE" -v dueno="$DUENO" <<'SQL'
SET client_min_messages TO warning;
CREATE EXTENSION IF NOT EXISTS pgcrypto;
ALTER SCHEMA public OWNER TO :"dueno";
CREATE TABLE IF NOT EXISTS migracion (nombre TEXT PRIMARY KEY, aplicada_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP);
ALTER TABLE migracion OWNER TO :"dueno";
SQL

for archivo in "$DIR"/migraciones/*.sql; do
    nombre=$(basename "$archivo")
    aplicada=$(echo "SELECT count(*) FROM migracion WHERE nombre = :'n';" | sql -d "$BASE" -At -v n="$nombre")
    if [ "$aplicada" = "0" ]; then
        echo "  aplicando $nombre"
        # Migración y registro en la misma transacción: o todo o nada.
        { echo 'SET ROLE :"dueno";'; cat "$archivo"; echo; echo "INSERT INTO migracion (nombre) VALUES (:'n');"; } |
            sql -1 -d "$BASE" -v dueno="$DUENO" -v n="$nombre" -f -
    fi
done
sql -1 -d "$BASE" -v app="$APP" -v dueno="$DUENO" -f "$DIR/permisos.sql"
echo "Base $BASE lista."
