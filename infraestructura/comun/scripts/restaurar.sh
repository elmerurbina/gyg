#!/bin/sh
# Restaura un respaldo sobre la base de un negocio.
# Uso: restaurar.sh <base> <archivo.dump>
# La base actual NO se borra: queda renombrada como <base>_previa_<fecha>.
set -eu
BASE="$1"; ARCHIVO="$2"; DUENO="${BASE}_dueno"
case "$BASE" in ''|*[!a-z0-9_]*) echo "Nombre de base inválido" >&2; exit 1;; esac
[ -f "$ARCHIVO" ] || { echo "No existe $ARCHIVO" >&2; exit 1; }
if [ -f "$ARCHIVO.sha256" ]; then
    (cd "$(dirname "$ARCHIVO")" && sha256sum -c "$(basename "$ARCHIVO").sha256" > /dev/null) ||
        { echo "El archivo está dañado (no coincide su sha256)." >&2; exit 1; }
fi
MARCA=$(date +%Y%m%d%H%M%S); NUEVA="${BASE}_nueva_$MARCA"; PREVIA="${BASE}_previa_$MARCA"
LISTA=$(mktemp); trap 'rm -f "$LISTA"' EXIT
# La extensión y el esquema los crea el superusuario; todo lo demás, el dueño.
pg_restore --list "$ARCHIVO" | grep -vE ' (EXTENSION|SCHEMA) ' > "$LISTA"

psql -X -q -v ON_ERROR_STOP=1 -d postgres -v n="$NUEVA" -v d="$DUENO" <<'SQL'
CREATE DATABASE :"n" OWNER :"d" ENCODING 'UTF8' TEMPLATE template0;
REVOKE ALL ON DATABASE :"n" FROM PUBLIC;
SQL
if ! psql -X -q -v ON_ERROR_STOP=1 -d "$NUEVA" -c 'CREATE EXTENSION IF NOT EXISTS pgcrypto' -c "ALTER SCHEMA public OWNER TO \"$DUENO\"" ||
   ! pg_restore -d "$NUEVA" --no-owner --role="$DUENO" --no-privileges --exit-on-error -L "$LISTA" "$ARCHIVO"; then
    psql -X -q -d postgres -c "DROP DATABASE \"$NUEVA\""
    echo "La restauración falló; la base actual no fue modificada." >&2; exit 1
fi
# Intercambio: se cierran las conexiones y se renombran las bases.
psql -X -q -v ON_ERROR_STOP=1 -d postgres -v b="$BASE" -v n="$NUEVA" -v p="$PREVIA" <<'SQL'
ALTER DATABASE :"b" ALLOW_CONNECTIONS false;
SELECT count(pg_terminate_backend(pid, 5000)) AS conexiones_cerradas FROM pg_stat_activity WHERE datname = :'b';
BEGIN;
ALTER DATABASE :"b" RENAME TO :"p";
ALTER DATABASE :"n" RENAME TO :"b";
COMMIT;
SQL
# Migraciones pendientes y privilegios.
CLAVE_APP='' sh "${DIR_COMUN:-/negocioplus}/scripts/provisionar.sh" "$BASE"
echo "Restaurado. La base anterior quedó como $PREVIA"
