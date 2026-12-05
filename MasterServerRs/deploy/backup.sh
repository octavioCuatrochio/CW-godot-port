#!/bin/sh
# Daily backup of the master server's data dir (HARDENING.md, item 11): one dated, compressed archive, the newest 14
# kept. Copy them off the machine too. Run as root or the server's user, e.g. from cron:
#   15 4 * * *  /opt/cw-master/backup.sh /var/lib/cw-master /var/backups/cw-master
# A backup taken while the server writes can catch a file mid-change; profile writes are atomic (a rename), so each
# file in it is whole.
set -eu
DATA=${1:?data dir}
DEST=${2:?backup dir}
KEEP=${KEEP:-14}
umask 077
mkdir -p "$DEST"
STAMP=$(date -u +%Y%m%d-%H%M%S)
tar -C "$(dirname "$DATA")" --exclude="$(basename "$DATA")/logs" -czf "$DEST/cw-master-$STAMP.tar.gz.part" "$(basename "$DATA")"
mv "$DEST/cw-master-$STAMP.tar.gz.part" "$DEST/cw-master-$STAMP.tar.gz"
ls -1t "$DEST"/cw-master-*.tar.gz | tail -n +"$((KEEP + 1))" | while read -r old; do rm -f -- "$old"; done
