#!/bin/sh
# Genera la CA (una vez) y el certificado TLS del servidor para DOMINIO (nombre DNS o IP).
set -eu
umask 077
if [ ! -s /ca/ca.crt ]; then
    openssl req -x509 -newkey rsa:3072 -nodes -days 7300 -subj "/O=CodeTree/CN=Negocio Plus CA" -keyout /ca/ca.key -out /ca/ca.crt
fi
case "$DOMINIO" in *[!0-9.]*) SAN="DNS:$DOMINIO";; *) SAN="IP:$DOMINIO";; esac
# Se emite de nuevo si cambió el dominio o si vence en menos de 60 días.
if [ "$(cat /certs/dominio 2>/dev/null)" != "$DOMINIO" ] || ! openssl x509 -checkend 5184000 -noout -in /certs/servidor.crt > /dev/null 2>&1; then
    openssl req -newkey rsa:3072 -nodes -subj "/CN=$DOMINIO" -keyout /certs/servidor.key -out /tmp/s.csr
    printf 'subjectAltName=%s\nextendedKeyUsage=serverAuth\n' "$SAN" > /tmp/ext
    openssl x509 -req -in /tmp/s.csr -CA /ca/ca.crt -CAkey /ca/ca.key -CAcreateserial -days 825 -extfile /tmp/ext -out /certs/servidor.crt
    echo "$DOMINIO" > /certs/dominio
    echo "Certificado emitido para $DOMINIO"
fi
cp /ca/ca.crt /certs/ca.crt
chown -R postgres:postgres /certs
chmod 755 /certs
chmod 644 /certs/ca.crt /certs/servidor.crt
chmod 600 /certs/servidor.key
