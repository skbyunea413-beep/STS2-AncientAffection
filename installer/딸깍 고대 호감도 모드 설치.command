#!/bin/zsh
set -u

SCRIPT_DIR="${0:A:h}"
SCRIPT="$SCRIPT_DIR/install_ancient_affection_latest.py"

echo "============================================================"
echo "AncientAffection Local Installer"
echo "Runs the installer script bundled next to this command file."
echo "============================================================"
echo

if [[ ! -f "$SCRIPT" ]]; then
  echo "[ERROR] install_ancient_affection_latest.py was not found next to this command file."
  echo
  read -r "?Press Enter to close..."
  exit 1
fi

export PYTHONUTF8=1
export PATH="$HOME/.local/bin:/opt/homebrew/bin:/usr/local/bin:$PATH"

run_with_python() {
  local python_bin="$1"
  shift
  "$python_bin" "$SCRIPT" "$@"
}

echo "[CHECK] uv"
if command -v uv >/dev/null 2>&1; then
  echo "[OK]    uv found"
  echo "[RUN]   local installer script"
  echo
  uv run --python 3.13 python "$SCRIPT" "$@"
  RESULT=$?
  echo
  read -r "?Press Enter to close..."
  exit "$RESULT"
fi

echo "[MISS]  uv is not installed."
echo "[CHECK] existing Python 3.10+"
for candidate in python3.13 python3.12 python3.11 python3.10 python3 python; do
  if command -v "$candidate" >/dev/null 2>&1 && "$candidate" -c 'import sys; raise SystemExit(0 if sys.version_info >= (3, 10) else 1)' >/dev/null 2>&1; then
    echo "[OK]    Python found: $candidate"
    echo "[RUN]   local installer script"
    echo
    run_with_python "$candidate" "$@"
    RESULT=$?
    echo
    read -r "?Press Enter to close..."
    exit "$RESULT"
  fi
done

echo "[MISS]  Python 3.10+ was not found."
echo "[RUN]   installing uv"
if command -v curl >/dev/null 2>&1; then
  curl -LsSf https://astral.sh/uv/install.sh | sh
  export PATH="$HOME/.local/bin:$PATH"
else
  echo "[ERROR] curl is not available on this Mac."
  echo "Install uv or Python 3.10+, then run this command again:"
  echo "https://docs.astral.sh/uv/getting-started/installation/"
  echo "https://www.python.org/downloads/"
  echo
  read -r "?Press Enter to close..."
  exit 1
fi

if ! command -v uv >/dev/null 2>&1; then
  echo "[ERROR] uv was installed, but this shell cannot find it yet."
  echo "Close this window and run this installer again."
  echo
  read -r "?Press Enter to close..."
  exit 1
fi

echo "[OK]    uv found"
echo "[RUN]   local installer script"
echo
uv run --python 3.13 python "$SCRIPT" "$@"
RESULT=$?
echo
read -r "?Press Enter to close..."
exit "$RESULT"
