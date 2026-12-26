#!/usr/bin/env bash
# Keep real input off the developer's desktop.
set -euo pipefail
for tool in Xvfb xvfb-run xauth dbus-run-session xfwm4 xdotool xwininfo; do
    command -v "$tool" >/dev/null || { echo "Missing $tool" >&2; exit 1; }
done
export LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=2 ALSOFT_DRIVERS=none
exec xvfb-run -a -s '-screen 0 1600x1000x24 -nolisten tcp' dbus-run-session -- bash -eu -c '
    export P508_DISPLAY="$DISPLAY"
    config=$(mktemp -d)
    export XDG_CONFIG_HOME="$config"
    xfwm4 --compositor=off >"$config/wm.log" 2>&1 &
    wm=$!
    function cleanup_p508() {
        kill "$wm" 2>/dev/null || true
        wait "$wm" 2>/dev/null || true
        rm -rf -- "$config"
    }
    trap cleanup_p508 EXIT
    python3 -B tests/godot/p508_x11.py --godot "$GODOT" "$@"
' bash "$@"
