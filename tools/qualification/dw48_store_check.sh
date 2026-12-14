#!/usr/bin/env bash
set -euo pipefail
umask 077
# Only read and restore the throwaway Redis instance created by this invocation.
test -n "$DW48_RUN"
test "$(docker inspect --format '{{index .Config.Labels "dw48.run"}}' "$DW48_REDIS")" = "$DW48_RUN"
restore=
cleanup_backup() {
    if [[ -n "$restore" ]]; then docker rm -fv "$restore" >/dev/null; fi
}
trap cleanup_backup EXIT
redis() { docker exec "$1" redis-cli --raw "${@:2}"; }
snapshot() {
    for db in 0 1; do
        # Keep key names, payloads and ETags inside the disposable instance.
        digest=$(redis "$1" -n "$db" EVAL '
            local keys=redis.call("KEYS","*")
            table.sort(keys)
            local v={}
            for _,k in ipairs(keys) do
                -- Redis hash field iteration order may change on RDB restore.
                local fields=redis.call("HKEYS",k)
                table.sort(fields)
                local values={}
                for _,field in ipairs(fields) do
                    values[#values+1]=redis.sha1hex(field)..redis.sha1hex(redis.call("HGET",k,field))
                end
                v[#v+1]=redis.sha1hex(k)..redis.sha1hex(table.concat(values))..
                    redis.sha1hex(tostring(redis.call("PEXPIRETIME",k)))
            end
            return redis.sha1hex(table.concat(v))' 0)
        [[ "$digest" =~ ^[0-9a-f]{40}$ ]]
        echo "$db $digest"
    done
}
if [[ ${0##*/} == snapshot ]]; then
    snapshot "$DW48_REDIS" | sha256sum | cut -d" " -f1
    exit
fi
backup=$(mktemp -d "$TMPDIR/dw48-backup.XXXXXXXX")
snapshot "$DW48_REDIS" >"$backup/before"
test "$(redis "$DW48_REDIS" SAVE)" = OK
docker cp "$DW48_REDIS:/data/dump.rdb" "$backup/dump.rdb"
restore=$(docker create --network none redis:7.4-alpine redis-server --save '' --appendonly no)
docker cp "$backup/dump.rdb" "$restore:/data/dump.rdb"
docker start "$restore" >/dev/null
for attempt in {1..60}; do
    if [[ "$(redis "$restore" PING 2>/dev/null)" = PONG ]]; then break; fi
    sleep .1
done
snapshot "$restore" >"$backup/restored"
cmp -s "$backup/before" "$backup/restored"
snapshot "$DW48_REDIS" >"$backup/after"
cmp -s "$backup/before" "$backup/after"
reference="sha256:$(sha256sum "$backup/dump.rdb" | cut -d' ' -f1)"
echo "$reference" >> "$DW48_EVIDENCE/restore-verified.txt"
echo "$reference"
