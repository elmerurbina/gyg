#!/bin/sh
# Respaldo automático.
#   respaldar.sh        respalda ahora todas las bases de Negocio+.
#   respaldar.sh ciclo  revisa cada 10 minutos y respalda las bases cuyo último respaldo tenga más de
#                       RESPALDO_CADA_HORAS. Así también funciona en equipos que se apagan de noche.
set -eu
DESTINO=/respaldos
HORAS="${RESPALDO_CADA_HORAS:-12}"
DIAS="${RESPALDO_DIAS:-14}"          # días que se conservan los respaldos frecuentes
MESES="${RESPALDO_MESES:-12}"        # cantidad de respaldos mensuales que se conservan

bases() {
    psql -X -At -d postgres -c "SELECT datname FROM pg_database d WHERE NOT datistemplate
        AND EXISTS (SELECT 1 FROM pg_roles WHERE rolname = d.datname || '_app') ORDER BY 1"
}

respaldar() {
    base="$1"; dir="$DESTINO/$base"; mkdir -p "$dir/mensual" || return 1
    archivo="$base-$(date +%Y%m%d-%H%M%S).dump"
    tmp="$dir/.$archivo.parcial"
    if ! pg_dump -Fc -Z 6 -d "$base" -f "$tmp" || ! pg_restore --list "$tmp" > /dev/null; then
        rm -f "$tmp"; echo "ERROR: falló el respaldo de $base" >&2; return 1
    fi
    # El nombre definitivo solo aparece cuando el archivo está completo y legible.
    mv "$tmp" "$dir/$archivo" && (cd "$dir" && sha256sum "$archivo" > "$archivo.sha256") &&
        cp "$dir/$archivo" "$dir/mensual/$base-$(date +%Y%m).dump" || return 1
    echo "INSERT INTO respaldo (archivo, bytes) VALUES (:'a', :b);" |
        psql -X -q -v ON_ERROR_STOP=1 -d "$base" -v a="$archivo" -v b="$(stat -c %s "$dir/$archivo")" || return 1
    # La limpieza solo corre después de un respaldo exitoso.
    find "$dir" -maxdepth 1 -name "$base-*.dump*" -mtime +"$DIAS" -delete
    ls -1t "$dir/mensual"/*.dump | tail -n +"$((MESES + 1))" | xargs -r rm -f
    echo "$(date '+%F %T') respaldo correcto: $base/$archivo"
}

# ¿Existe un respaldo más reciente que HORAS?
reciente() { [ -n "$(find "$DESTINO/$1" -maxdepth 1 -name "$1-*.dump" -mmin -"$((HORAS * 60))" 2>/dev/null | head -1)" ]; }

if [ "${1:-}" = "ciclo" ]; then
    trap 'exit 0' TERM INT
    while true; do
        if pg_isready -q; then
            for b in $(bases || true); do reciente "$b" || respaldar "$b" || true; done
        fi
        sleep 600 & wait $!
    done
fi
fallos=0
for b in $(bases); do respaldar "$b" || fallos=1; done
exit $fallos
