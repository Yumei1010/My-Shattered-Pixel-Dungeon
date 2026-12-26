#!/usr/bin/env bash
# 在独立 X11 显示器切换游戏和 xev。仅供 Linux 自动回归。
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${GODOT:?Run via bash tools/cloud/dev.sh run bash tests/godot/p507_x11.sh}"
for tool in Xvfb xvfb-run xauth dbus-run-session xfwm4 xdotool xev timeout; do
    command -v "$tool" >/dev/null || { echo "Missing $tool" >&2; exit 1; }
done
export LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=2
exec xvfb-run -a -s '-screen 0 1600x1000x24 -nolisten tcp' dbus-run-session -- bash -eu <<'X11'
base=artifacts/p5/P5-07-focus
mkdir -p "$base"
out=$(mktemp -d "$base/x11-XXXXXXXX")
echo "X11 evidence: $out"
xfwm4 --compositor=off >"$out/xfwm.log" 2>&1 &
sleep 2
xev -name P507Sink -event keyboard >"$out/xev.log" &
sink=$(timeout 10 xdotool search --sync --onlyvisible --name '^P507Sink$')
python3 -B tests/godot/p507_focus.py --godot "$GODOT" --mode manual >"$out/focus.log" &
runner=$!
trap 'kill "$runner" 2>/dev/null || true' EXIT
for scenario in keys hold drag combo; do
    if [[ $scenario == hold ]]; then
        game=$(timeout 45 xdotool search --sync --onlyvisible --name '^P507: hold D')
        xdotool windowactivate --sync "$game" keydown d
    fi
    count=1
    if [[ $scenario == keys ]]; then count=5; fi
    for ((i=1; i<=count; i++)); do
        game=$(timeout 45 xdotool search --sync --onlyvisible --name "^P507 #$i: switch away")
        timeout 5 xdotool windowactivate --sync "$sink"
        sleep .3
        if [[ $scenario == hold ]]; then xdotool keyup d; fi
        sleep .25
        timeout 5 xdotool windowactivate --sync "$game"
        sleep .35
    done
done
wait "$runner"
trap - EXIT
cat "$out/focus.log"
# 只认另一窗口收到的一次 D 松键，防止焦点日志单独通过。
awk '/^KeyRelease / {release=1; next}
     /^KeyPress / {release=0}
     release && /keysym 0x64, d\)/ {count++; release=0}
     END {exit count != 1}' "$out/xev.log"
echo 'P507 X11 PASS'
X11
