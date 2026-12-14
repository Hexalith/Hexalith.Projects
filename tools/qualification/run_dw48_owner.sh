#!/usr/bin/env bash
set -euo pipefail
umask 077
# Run from the Projects root under run-with-temp, with a new evidence path
# and a source-mode Debug Server.Tests assembly. This is a prerequisite probe.
: "${TMPDIR:?Use run-with-temp}"
: "${1:?Supply a new evidence directory}"
: "${2:?Supply the path to the Debug Server.Tests assembly}"
test -f "$2"
unset DW48_MATRIX_ROOT
cases=(partial historical-pending-folderless complete descriptive-audit no-domain-writes cursor-scope-continuation-expiry)
suite=Hexalith.Projects.Server.Tests.Queries.SupportedProjectGatewayHttpTests
if [[ ${3:-} = six ]]; then
    mkdir "$1"
    result=0
    for scenario in "${cases[@]}"; do
        bash "$0" "$1/$scenario" "$2" "$scenario" || result=1
    done
    exit "$result"
elif [[ -n ${3:-} ]]; then
    [[ " ${cases[*]} " == *" $3 "* ]] || exit 2
    filters=(-preEnumerateTheories -method "$suite.CutoverComparison" -trait "DW48=$3")
else
    filters=(-method "$suite.NativeFirstSetupOwner")
fi
mkdir "$1"
export DW48_EVIDENCE
DW48_EVIDENCE=$(realpath "$1")
job=$(mktemp -d "$TMPDIR/dw48-host.XXXXXXXX")
export DW48_BACKUP DW48_SNAPSHOT DW48_RUN
DW48_RUN=$(openssl rand -hex 16)
DW48_BACKUP=$(realpath "$(dirname "$0")/dw48_store_check.sh")
DW48_SNAPSHOT="$job/snapshot"
ln -s "$DW48_BACKUP" "$DW48_SNAPSHOT"
git rev-parse HEAD > "$1/projects-revision.txt"
git -C references/Hexalith.EventStore rev-parse HEAD > "$1/eventstore-revision.txt"
sha256sum "$2" "$(dirname "$2")"/Hexalith.EventStore.{Server,DomainService,Client,Contracts}.dll |
    sed 's|  .*/|  |' > "$1/assemblies.sha256"
containers=()
sidecar=
cleanup_host() {
    if [[ -n "$sidecar" ]]; then
        kill -TERM "$sidecar" 2>/dev/null || true
        wait "$sidecar" 2>/dev/null || true
    fi
    for id in "${containers[@]}"; do docker rm -fv "$id" >/dev/null || true; done
}
trap cleanup_host EXIT
read -r http grpc internal app scheduler < <(python3 - <<'PY'
import random, socket
listeners = [socket.socket() for _ in range(5)]
for listener in listeners[:-1]: listener.bind(("127.0.0.1",0))
# Keep the advertised scheduler port outside the Windows dynamic port range on Docker Desktop.
for port in random.sample(range(16000, 30000), 100):
    try:
        listeners[-1].bind(("127.0.0.1", port))
        break
    except OSError:
        continue
else: raise RuntimeError("no loopback scheduler port")
print(*(listener.getsockname()[1] for listener in listeners))
PY
)
image=daprio/daprd:1.19.2
container=$(docker create "$image" /daprd)
containers+=("$container")
docker cp "$container:/daprd" "$job/daprd"
test "$("$job/daprd" --version)" = 1.19.2
sha256sum "$job/daprd" | cut -d' ' -f1 > "$1/daprd.sha256"
redis=$(docker create --label "dw48.run=$DW48_RUN" -p 127.0.0.1::6379 redis:7.4-alpine redis-server --save '' --appendonly no)
containers+=("$redis")
docker start "$redis" >/dev/null
export DW48_REDIS="$redis"
redis_endpoint=$(docker port "$redis" 6379/tcp)
# A separate challenge in each owned database must be readable over both Dapr
# protocols before the first fixture write. The challenge is never persisted in evidence.
export DW48_STORE_NONCE
DW48_STORE_NONCE=$(openssl rand -hex 32)
for attempt in {1..60}; do
    if [[ "$(docker exec "$redis" redis-cli PING 2>/dev/null)" = PONG ]]; then break; fi
    sleep .1
done
for db in 0 1; do
    name=statestore
    if [[ "$db" = 1 ]]; then name=projects-conversation-start-setup; fi
    docker exec "$redis" redis-cli -n "$db" HSET "eventstore||dw48-owner-$DW48_RUN" \
        data "\"$DW48_STORE_NONCE$name\"" version 1 >/dev/null
done
placement=$(docker create -p 127.0.0.1::50005 daprio/dapr:1.19.2 ./placement --log-level warn)
containers+=("$placement")
docker start "$placement" >/dev/null
placement_endpoint=$(docker port "$placement" 50005/tcp)
schedule=$(docker create --tmpfs /tmpdata:rw,mode=0700,uid=65532,gid=65532 -p 127.0.0.1::8080 -p "127.0.0.1:$scheduler:50006" daprio/dapr:1.19.2 ./scheduler --override-broadcast-host-port "127.0.0.1:$scheduler" --etcd-data-dir /tmpdata --log-level warn)
containers+=("$schedule")
docker start "$schedule" >/dev/null
scheduler_health="http://$(docker port "$schedule" 8080/tcp)/healthz"
curl --noproxy "*" -fsS --retry 8 --retry-delay 1 --retry-all-errors "$scheduler_health" >/dev/null
mkdir "$job/components"
for store in statestore projects-conversation-start-setup; do
    if [[ "$store" = statestore ]]; then db=0; actor=true; else db=1; actor=false; fi
    cat > "$job/components/$store.yaml" <<YAML
apiVersion: dapr.io/v1alpha1
kind: Component
metadata:
  name: $store
spec:
  type: state.redis
  version: v1
  metadata:
  - name: redisHost
    value: "$redis_endpoint"
  - name: redisDB
    value: "$db"
  - name: actorStateStore
    value: "$actor"
YAML
done
cat > "$job/components/pubsub.yaml" <<'YAML'
apiVersion: dapr.io/v1alpha1
kind: Component
metadata:
  name: pubsub
spec:
  type: pubsub.in-memory
  version: v1
  metadata: []
YAML
unset DAPR_API_TOKEN
export HOST_ADDRESS=127.0.0.1 DW48_APP_PORT="$app" DAPR_HTTP_PORT="$http" DAPR_GRPC_PORT="$grpc"
export DW48_CHANNEL APP_API_TOKEN
DW48_CHANNEL=$(openssl rand -hex 32)
APP_API_TOKEN="$DW48_CHANNEL"
export STORY61_DAPR_HTTP_ENDPOINT="http://127.0.0.1:$http" STORY61_DAPR_GRPC_ENDPOINT="http://127.0.0.1:$grpc"
export DAPR_HTTP_ENDPOINT="$STORY61_DAPR_HTTP_ENDPOINT" DAPR_GRPC_ENDPOINT="$STORY61_DAPR_GRPC_ENDPOINT"
"$job/daprd" --app-id eventstore --app-port "$app" --resources-path "$job/components" \
    --dapr-listen-addresses 127.0.0.1 --dapr-internal-grpc-listen-address 127.0.0.1 \
    --dapr-http-port "$http" --dapr-grpc-port "$grpc" --dapr-internal-grpc-port "$internal" --enable-metrics=false \
    --placement-host-address "$placement_endpoint" --scheduler-host-address "127.0.0.1:$scheduler" --log-level warn >"$job/daprd.log" 2>&1 &
sidecar=$!
for attempt in {1..180}; do
    if curl --noproxy '*' -fsS "$DAPR_HTTP_ENDPOINT/v1.0/healthz/outbound" >/dev/null 2>&1; then break; fi
    kill -0 "$sidecar" || { tail -12 "$job/daprd.log"; exit 1; }
    sleep .1
done
for id in "$redis" "$schedule" "$placement"; do
    if [[ "$(docker inspect --format '{{.State.Running}}' "$id")" != true ]]; then docker logs "$id" 2>&1 | tail -10; exit 1; fi
done
curl --noproxy '*' -fsS "$DAPR_HTTP_ENDPOINT/v1.0/healthz/outbound" >/dev/null
export PROJECTS_CUTOVER_OBSERVATIONS="$1/observations"
mkdir -p "$PROJECTS_CUTOVER_OBSERVATIONS"
status=0
timeout 240 dotnet "$2" -noColor -result-xml "$job/test.xml" "${filters[@]}" >"$job/test.log" 2>&1 || status=$?
if [[ -f "$job/test.xml" ]]; then
    sha256sum "$job/test.xml" | cut -d' ' -f1 > "$1/test.xml.sha256"
    python3 - "$job/test.xml" "$1/result.json" <<'PY'
import json,sys,xml.etree.ElementTree as ET
tests=[dict(name=t.get('name'),result=t.get('result')) for t in ET.parse(sys.argv[1]).iter('test')]
json.dump(tests,open(sys.argv[2],'w'),indent=2)
if len(tests) != 1 or tests[0]['result'] != 'Pass':
    for failure in ET.parse(sys.argv[1]).iter('failure'):
        print(failure.get('exception-type'), file=sys.stderr)
        for line in (failure.findtext('stack-trace') or '').splitlines():
            if 'SupportedProjectGatewayHttpTests' in line:
                print(line.split("/")[-1], file=sys.stderr)
    sys.exit('Native first owner proof failed or did not run')
PY
else
    exit 1
fi
test "$status" = 0
python3 - "$1" <<'PYTHON'
import json, pathlib, sys
root = pathlib.Path(sys.argv[1])
proof = json.loads((root / "owner.json").read_text())
if proof["writer"] != (root / "eventstore-revision.txt").read_text().strip():
    sys.exit("Rebuild Server.Tests from the selected EventStore revision")
if proof["binary"] + "  Hexalith.EventStore.Server.dll" not in (root / "assemblies.sha256").read_text().splitlines():
    sys.exit("The writer binary does not match the recorded assembly")
print(root.name, proof["activated"], proof["headSequence"], proof["receipt"])
PYTHON
