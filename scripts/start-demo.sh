#!/usr/bin/env bash
# ── start-demo.sh ────────────────────────────────────────────────────────────
# Starts the local dashboard backend so the Demo tab shows live pipeline flow.
#
# The dashboard polls telemetry.AdapterEvents (SQL) every 1 s and broadcasts
# new rows to the browser via SignalR. No tunnels or third-party tools needed —
# it works whether the adaptor runs locally or in k8s.
#
# Usage:
#   bash scripts/start-demo.sh
#   bash scripts/start-demo.sh --no-logs   # don't tail adaptor k8s logs
#
# Requirements: dotnet  kubectl (only needed for --logs)
# ─────────────────────────────────────────────────────────────────────────────
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
DASHBOARD_DIR="$REPO_ROOT/trustage-observability-dashboard/backend"

K8S_NAMESPACE="trustage"
K8S_DEPLOYMENT="trustage-adaptor"
DASHBOARD_PORT=5000
TAIL_LOGS=true

# ── Argument parsing ─────────────────────────────────────────────────────────
for arg in "$@"; do
  case $arg in
    --no-logs) TAIL_LOGS=false ;;
    *) echo "Unknown argument: $arg"; exit 1 ;;
  esac
done

# ── Colours ──────────────────────────────────────────────────────────────────
GREEN='\033[0;32m'; YELLOW='\033[1;33m'; RED='\033[0;31m'; CYAN='\033[0;36m'; NC='\033[0m'
info()    { echo -e "${CYAN}[demo]${NC} $*"; }
success() { echo -e "${GREEN}[demo]${NC} $*"; }
warn()    { echo -e "${YELLOW}[demo]${NC} $*"; }
error()   { echo -e "${RED}[demo]${NC} $*" >&2; }

# ── Cleanup on exit ──────────────────────────────────────────────────────────
DASHBOARD_PID=""

cleanup() {
  echo ""
  info "Shutting down..."
  if [[ -n "$DASHBOARD_PID" ]] && kill -0 "$DASHBOARD_PID" 2>/dev/null; then
    info "Stopping dashboard (pid $DASHBOARD_PID)"
    kill "$DASHBOARD_PID" 2>/dev/null || true
  fi
  success "Done."
}
trap cleanup EXIT INT TERM

# ── Prerequisite check ───────────────────────────────────────────────────────
info "Checking prerequisites..."
MISSING=()
command -v dotnet &>/dev/null || MISSING+=("dotnet")
command -v curl   &>/dev/null || MISSING+=("curl")

if [[ ${#MISSING[@]} -gt 0 ]]; then
  error "Missing required tools: ${MISSING[*]}"
  exit 1
fi
success "Prerequisites OK."

if [[ ! -d "$DASHBOARD_DIR" ]]; then
  error "Dashboard directory not found: $DASHBOARD_DIR"
  exit 1
fi

# ── Free port if already in use ──────────────────────────────────────────────
EXISTING_PID=$(netstat -ano 2>/dev/null \
  | grep "LISTENING" \
  | grep ":${DASHBOARD_PORT} " \
  | awk '{print $NF}' \
  | head -1 || true)

if [[ -n "$EXISTING_PID" && "$EXISTING_PID" != "0" ]]; then
  warn "Port $DASHBOARD_PORT is in use by PID $EXISTING_PID — killing it..."
  taskkill //PID "$EXISTING_PID" //F 2>/dev/null \
    || kill -9 "$EXISTING_PID" 2>/dev/null \
    || true
  sleep 2
  success "Port $DASHBOARD_PORT freed."
fi

# ── Start dashboard backend ───────────────────────────────────────────────────
info "Starting dashboard backend on port $DASHBOARD_PORT..."

(
  cd "$DASHBOARD_DIR"
  ASPNETCORE_URLS="http://localhost:$DASHBOARD_PORT" dotnet run \
    --no-launch-profile 2>&1 | sed 's/^/  [dashboard] /'
) &
DASHBOARD_PID=$!

# Wait for the dashboard to become healthy
info "Waiting for dashboard to start..."
MAX_WAIT=60
WAITED=0
until curl -sf "http://localhost:$DASHBOARD_PORT/healthz" &>/dev/null; do
  if (( WAITED >= MAX_WAIT )); then
    error "Dashboard did not start within ${MAX_WAIT}s."
    exit 1
  fi
  sleep 2
  (( WAITED += 2 ))
  echo -n "."
done
echo ""
success "Dashboard is ready at http://localhost:$DASHBOARD_PORT"

# ── Ready ─────────────────────────────────────────────────────────────────────
echo ""
echo -e "${GREEN}══════════════════════════════════════════════════════════${NC}"
echo -e "${GREEN} Demo tab pipeline flow is LIVE${NC}"
echo -e "${GREEN}══════════════════════════════════════════════════════════${NC}"
echo -e "  Dashboard API : http://localhost:$DASHBOARD_PORT"
echo -e "  Polling       : telemetry.AdapterEvents every 1 s"
echo -e ""
echo -e "  Drop a file in Azure Blob Storage and watch the Demo tab."
echo -e "  Press ${YELLOW}Ctrl-C${NC} to stop the dashboard."
echo -e "${GREEN}══════════════════════════════════════════════════════════${NC}"
echo ""

# ── Optionally tail adaptor k8s logs ─────────────────────────────────────────
if [[ "$TAIL_LOGS" == true ]] && command -v kubectl &>/dev/null; then
  info "Tailing adaptor logs (Ctrl-C to stop)..."
  kubectl logs -f "deployment/$K8S_DEPLOYMENT" -n "$K8S_NAMESPACE" \
    2>/dev/null | sed 's/^/  [adaptor] /' || true
else
  wait "$DASHBOARD_PID" 2>/dev/null || true
fi
