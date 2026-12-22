#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
RUN_ID="$(date +%s)-$$"
IMAGE_REPO="${IMAGE_REPO:-dp-benchmark}"
CONCURRENCY="${CONCURRENCY:-8}"
REQUESTS="${REQUESTS:-200}"
WARMUP="${WARMUP:-10}"
IDLE_SECONDS="${IDLE_SECONDS:-10}"
READY_TIMEOUT="${READY_TIMEOUT:-180}"
REQUEST_TIMEOUT="${REQUEST_TIMEOUT:-30}"
VIDEO_ID="${VIDEO_ID:-}"
DATA_DIR="${DATA_DIR:-}"
MEDIA_DIR="${MEDIA_DIR:-}"
WORK_DIR="$(mktemp -d)"
CONTAINERS=()
IMAGES=()
VOLUMES=()
ROWS=()
BASE_URL=""
IMAGE_SIZE=""
BUILD_TIME=""
STARTUP=""
IDLE_MEM=""

now_ms() {
  if command -v python3 >/dev/null 2>&1; then
    python3 -c 'import time; print(int(time.time() * 1000))'
  else
    echo $(( $(date +%s) * 1000 ))
  fi
}

pick_port() {
  if [ -n "${PORT:-}" ]; then
    echo "$PORT"
  elif command -v python3 >/dev/null 2>&1; then
    python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()'
  else
    echo 18080
  fi
}

cleanup() {
  local item
  if [ "${#CONTAINERS[@]}" -gt 0 ]; then
    for item in "${CONTAINERS[@]}"; do
      docker rm -f "$item" >/dev/null 2>&1 || true
    done
  fi
  if [ "${#VOLUMES[@]}" -gt 0 ]; then
    for item in "${VOLUMES[@]}"; do
      docker volume rm "$item" >/dev/null 2>&1 || true
    done
  fi
  if [ "${#IMAGES[@]}" -gt 0 ]; then
    for item in "${IMAGES[@]}"; do
      docker image rm "$item" >/dev/null 2>&1 || true
    done
  fi
  rm -rf "$WORK_DIR"
}
trap cleanup EXIT

build_variant() {
  local tag="$1" r2r="$2" log start end
  log="$WORK_DIR/build-${2}.log"
  start="$(now_ms)"
  if ! docker build --build-arg READY_TO_RUN="$r2r" -t "$tag" "$REPO_DIR" >"$log" 2>&1; then
    tail -n 40 "$log" >&2
    return 1
  fi
  end="$(now_ms)"
  echo $(( end - start ))
}

image_mib() {
  docker image inspect --format '{{.Size}}' "$1" | awk '{ printf "%.0f MiB", $1 / 1048576 }'
}

start_container() {
  local tag="$1" name="$2" args
  args=(-d --name "$name" -p "127.0.0.1:${PORT}:8080"
    -e "PublicOrigin=${BASE_URL}"
    -e "Storage__SentinelFile="
    -e "Auth__Authority="
    -e "Auth__ClientId="
    -e "Auth__ClientSecret=")
  if [ -n "$DATA_DIR" ]; then
    args+=(-v "${DATA_DIR}:/app/data")
  else
    args+=(-v "${name}-data:/app/data")
    VOLUMES+=("${name}-data")
  fi
  if [ -n "$MEDIA_DIR" ]; then
    args+=(-v "${MEDIA_DIR}:/app/storage")
  else
    args+=(-v "${name}-media:/app/storage")
    VOLUMES+=("${name}-media")
  fi
  docker run "${args[@]}" "$tag" >/dev/null
  CONTAINERS+=("$name")
}

wait_ready() {
  local name="$1" start="$2" deadline now
  deadline=$(( start + READY_TIMEOUT * 1000 ))
  while :; do
    if curl -fsS -o /dev/null --max-time 5 "${BASE_URL}/health/ready"; then
      now="$(now_ms)"
      echo $(( now - start ))
      return 0
    fi
    if [ "$(docker inspect --format '{{.State.Running}}' "$name" 2>/dev/null || true)" != "true" ]; then
      docker logs --tail 40 "$name" >&2 || true
      return 1
    fi
    now="$(now_ms)"
    if [ "$now" -ge "$deadline" ]; then
      docker logs --tail 40 "$name" >&2 || true
      return 1
    fi
    sleep 1
  done
}

idle_mem() {
  local name="$1" usage
  sleep "$IDLE_SECONDS"
  usage="$(docker stats --no-stream --format '{{.MemUsage}}' "$name" | awk '{ print $1 }')"
  awk -v v="$usage" 'BEGIN {
    unit = v
    sub(/[0-9.]+/, "", unit)
    n = v
    sub(/[A-Za-z]+/, "", n)
    if (unit == "GiB") n *= 1024
    else if (unit == "KiB") n /= 1024
    else if (unit == "B") n /= 1048576
    printf "%.1f MiB", n
  }'
}

repeat() {
  local i=0
  while [ "$i" -lt "$1" ]; do
    i=$(( i + 1 ))
    echo "$i"
  done
}

percentile() {
  local pct="$1"
  sort -n | awk -v p="$pct" '
    { v[NR] = $1 }
    END {
      if (NR == 0) { print "n/a"; exit }
      i = int(p / 100 * NR)
      if (i < 1) i = 1
      if (i > NR) i = NR
      printf "%.0f ms", v[i] * 1000
    }'
}

load_path() {
  local path="$1" label="$2" variant="$3" raw start end wall total errors p50 p95 rps err
  raw="$WORK_DIR/${label}.raw"
  repeat "$WARMUP" | xargs -P "$CONCURRENCY" -I{} curl -s -o /dev/null --max-time "$REQUEST_TIMEOUT" "${BASE_URL}${path}" >/dev/null 2>&1 || true
  start="$(now_ms)"
  repeat "$REQUESTS" | xargs -P "$CONCURRENCY" -I{} curl -s -o /dev/null --max-time "$REQUEST_TIMEOUT" -w '%{http_code} %{time_total}\n' "${BASE_URL}${path}" > "$raw" || true
  end="$(now_ms)"
  wall=$(( end - start ))
  total="$(wc -l < "$raw" | tr -d ' ')"
  errors="$(awk '$1 < 200 || $1 >= 400 { n++ } END { print n + 0 }' "$raw")"
  p50="$(awk '{ print $2 }' "$raw" | percentile 50)"
  p95="$(awk '{ print $2 }' "$raw" | percentile 95)"
  rps="$(awk -v n="$total" -v ms="$wall" 'BEGIN { if (ms <= 0) ms = 1; printf "%.1f req/s", n / (ms / 1000) }')"
  err="$(awk -v e="$errors" -v n="$total" 'BEGIN { if (n == 0) n = 1; printf "%.1f%%", 100 * e / n }')"
  ROWS+=("| ${variant} | ${IMAGE_SIZE} | ${BUILD_TIME} | ${STARTUP} | ${IDLE_MEM} | ${label} (${path}) | ${p50} | ${p95} | ${rps} | ${err} |")
}

run_variant() {
  local variant="$1" r2r="$2" tag name start ready_ms paths labels i
  tag="${IMAGE_REPO}:${RUN_ID}-${variant}"
  name="dp-bench-${RUN_ID}-${variant}"
  echo "== ${variant}: building ${tag}" >&2
  IMAGES+=("$tag")
  BUILD_TIME="$(awk -v ms="$(build_variant "$tag" "$r2r")" 'BEGIN { printf "%.1f s", ms / 1000 }')"
  IMAGE_SIZE="$(image_mib "$tag")"
  echo "== ${variant}: starting ${name}" >&2
  start="$(now_ms)"
  start_container "$tag" "$name"
  ready_ms="$(wait_ready "$name" "$start")"
  STARTUP="$(awk -v ms="$ready_ms" 'BEGIN { printf "%.2f s", ms / 1000 }')"
  IDLE_MEM="$(idle_mem "$name")"
  paths=( "/" "/categories" )
  labels=( "home" "categories" )
  if [ -n "$VIDEO_ID" ]; then
    paths+=( "/watch?v=${VIDEO_ID}" )
    labels+=( "watch" )
  fi
  for i in "${!paths[@]}"; do
    echo "== ${variant}: loading ${labels[$i]} ${paths[$i]}" >&2
    load_path "${paths[$i]}" "${labels[$i]}" "$variant"
  done
  docker rm -f "$name" >/dev/null 2>&1 || true
}

print_table() {
  printf '%s\n' "| Variant | Image size | Build time | Startup to ready | Idle memory | Path | p50 | p95 | Throughput | Error rate |"
  printf '%s\n' "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |"
  if [ "${#ROWS[@]}" -gt 0 ]; then
    printf '%s\n' "${ROWS[@]}"
  fi
}

main() {
  command -v docker >/dev/null 2>&1 || { echo "docker is required" >&2; exit 1; }
  command -v curl >/dev/null 2>&1 || { echo "curl is required" >&2; exit 1; }
  PORT="$(pick_port)"
  BASE_URL="http://127.0.0.1:${PORT}"
  echo "ReadyToRun benchmark for ${REPO_DIR}" >&2
  echo "concurrency=${CONCURRENCY} requests=${REQUESTS} warmup=${WARMUP} port=${PORT}" >&2
  if [ -z "$VIDEO_ID" ]; then
    echo "VIDEO_ID is unset; /watch is not measured" >&2
  fi
  if [ -n "$DATA_DIR" ]; then
    echo "DATA_DIR=${DATA_DIR} must be writable by the container user; use a copy, the app may write to it" >&2
  fi
  run_variant jit false
  run_variant r2r true
  print_table
}

main "$@"
