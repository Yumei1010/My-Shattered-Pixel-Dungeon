#!/usr/bin/env bash
# 从仓库根目录运行 bash tools/cloud/dev.sh help。所有工具、导出模板和 NuGet 缓存均在仓库外。
set -euo pipefail
# 首次调用外部命令之前取消导出。只按名称操作，避免 bash -x 打印凭据。
export -n DUNGEON_TEST_SIGNING_ZIP_B64 DUNGEON_TEST_SIGNING_PASSWORD
umask 077
root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd -P)
cd "$root"
fail() { printf '%s\n' "$*" >&2; exit 1; }
usage() {
    cat <<'EOF'
bash tools/cloud/dev.sh setup [--android] [--desktop] [--reference]
                                                         Install tools and restore packages
bash tools/cloud/dev.sh reference                        Launch the reference on DISPLAY
bash tools/cloud/dev.sh reference-smoke                  Verify welcome and hero screens in Xvfb
bash tools/cloud/dev.sh run COMMAND [ARG ...]            Run with the pinned tools on PATH
bash tools/cloud/dev.sh test [Debug|Release]             Run managed tests
bash tools/cloud/dev.sh smoke                            Build, import and run Godot checks
bash tools/cloud/dev.sh android                          Verify export with a disposable key
bash tools/cloud/dev.sh android --vault                  Sign using this task's personal vault
bash tools/cloud/dev.sh android BACKUP.zip PASSWORD_FILE Export with the test signing identity
EOF
}
command_name=${1:-help}
case "$command_name" in
    help|-h|--help) usage; exit 0 ;;
    setup|run|test|smoke|android|reference|reference-smoke) shift ;;
    *) usage >&2; exit 2 ;;
esac

CLOUD_HOME=$(realpath -m -- "${CLOUD_HOME:-$HOME/.local/share/dungeon-dev}")
[[ $CLOUD_HOME != / && $CLOUD_HOME != "$root" && $CLOUD_HOME != "$root/"* ]] ||
    fail "Set CLOUD_HOME to a private tools directory outside the checkout."
export CLOUD_HOME DOTNET_ROOT="$CLOUD_HOME/dotnet" DOTNET_CLI_HOME="$CLOUD_HOME/cli"
export NUGET_PACKAGES="$CLOUD_HOME/nuget" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1
export MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false DOTNET_PROCESSOR_COUNT="${DOTNET_PROCESSOR_COUNT:-4}"
export XDG_DATA_HOME="$CLOUD_HOME/data" XDG_CONFIG_HOME="$CLOUD_HOME/config" XDG_CACHE_HOME="$CLOUD_HOME/cache"
export GODOT="$CLOUD_HOME/godot/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64"
export JAVA_HOME="${JAVA_HOME:-$CLOUD_HOME/jdk17}" ANDROID_HOME="${ANDROID_HOME:-$CLOUD_HOME/android-sdk}"
export ANDROID_SDK_ROOT="$ANDROID_HOME"
export PATH="$DOTNET_ROOT:$JAVA_HOME/bin:$ANDROID_HOME/build-tools/36.1.0:$ANDROID_HOME/platform-tools:$PATH"
# 不将外部签名凭据传给下载、构建或测试进程。
unset GODOT_ANDROID_KEYSTORE_RELEASE_{PATH,USER,PASSWORD} GODOT_ANDROID_KEYSTORE_DEBUG_{PATH,USER,PASSWORD}
project=My-Shattered-Pixel-Dungeon

if [[ $command_name == setup ]]; then
    python3 -B tools/cloud/runtime.py "$CLOUD_HOME" "$@"
    for option in "$@"; do
        if [[ $option == --android ]]; then
            bash tools/cloud/android_sdk.sh "$CLOUD_HOME"
        fi
    done
fi
[[ -x $GODOT && -x $DOTNET_ROOT/dotnet ]] || fail "Run bash tools/cloud/dev.sh setup first."

godot_check() {
    local name=$1 marker=$2 log status=0
    shift 2
    mkdir -p artifacts/cloud
    log="artifacts/cloud/$name.log"
    timeout 240 "$GODOT" --headless --path . "$@" > "$log" 2>&1 || status=$?
    # Godot 可能在报错后仍打印 PASS 并返回 0，退出阶段也可能报告泄漏。
    if ! awk -v marker="$marker" -v status="$status" '
        index($0, marker) == 1 && substr($0, length(marker) + 1) ~ /^([.:[:space:]]|$)/ {
            success = $0
            matches++
        }
        /ERROR:|FATAL:|Unhandled exception|[[:alnum:]_]Exception:|Handle is not initialized|!rc_owner/ ||
        /Leaked unsafe reference|leaked at exit|RID allocations.*leaked|still in use at exit/ {
            if (++errors <= 8) print NR ": " $0 > "/dev/stderr"
        }
        END {
            if (status || errors || matches != 1) {
                printf "Exit %d, marker [%s] found %d time(s), errors %d.\n", status, marker, matches, errors > "/dev/stderr"
                exit 1
            }
            print success
        }
    ' "$log"; then
        printf 'Godot check failed. See %s\n' "$log" >&2
        tail -n 6 "$log" >&2
        exit 1
    fi
    printf '%s OK\n' "$name"
}
build_and_import() {
    dotnet build "$project.csproj" -m:1
    godot_check import 'Godot Engine v4.8.stable.mono' --editor --import --quit
}
case "$command_name" in
    setup)
        [[ $(dotnet --version) == 10.0.100 ]] || fail "Unexpected .NET SDK."
        "$GODOT" --version | grep -F '4.8.stable.mono'
        # 预取导出包的原生运行库，最后还原常规开发配置。
        platforms=()
        for option in "$@"; do
            case $option in
                --android) platforms+=(android-arm64) ;;
                --desktop) platforms+=(linux-x64 win-x64) ;;
            esac
        done
        for rid in "${platforms[@]}"; do
            # 与 Godot 导出保持一致，防止额外下载 Android CoreCLR 运行库。
            properties=()
            if [[ $rid == android-arm64 ]]; then
                properties+=(-p:GodotTargetPlatform=android -p:UseMonoRuntime=true)
            fi
            dotnet restore "$project.csproj" -m:1 -p:RuntimeIdentifier="$rid" \
                -p:SelfContained=true -p:Configuration=ExportRelease "${properties[@]}"
        done
        dotnet restore "$project.sln" -m:1
        dotnet restore tests/random_kernel_compile/RandomKernelCompile.csproj -m:1
        ;;
    run)
        (( $# > 0 )) || fail "Supply a command."
        exec "$@"
        ;;
    test)
        [[ $# -le 1 && ${1:-Debug} =~ ^(Debug|Release)$ ]] || fail "Choose Debug or Release."
        # 直接通过 ProjectReference 传播配置，避免 .sln 的 Release -> Debug 游戏程序集映射。
        dotnet test "tests/managed/$project.Tests.csproj" -m:1 -c "${1:-Debug}" --verbosity minimal
        ;;
    smoke)
        (( $# == 0 )) || fail "Unexpected argument."
        build_and_import
        while IFS='|' read -r name marker; do
            godot_check "$name" "$marker" --script "res://tests/godot/$name.gd"
        done <<'EOF'
application_cqrs_smoke|SMOKE PASS:
desktop_ui_smoke|DESKTOP UI SMOKE PASS
android_touch_smoke|PASS android touch:
dungeon_view_session_smoke|DUNGEON VIEW SESSION SMOKE PASS
asset_preview_smoke|ASSET PREVIEW SMOKE PASS
title_background_preview_smoke|TITLE BACKGROUND PREVIEW SMOKE PASS
menu_layers_smoke|MENU LAYERS SMOKE PASS
EOF
        ;;
    reference|reference-smoke)
        (( $# == 0 )) || fail "Unexpected argument."
        command -v java >/dev/null || fail "Install a Java runtime or configure JAVA_HOME."
        runner=(python3 -B tools/cloud/reference_window.py)
        if [[ $command_name == reference-smoke ]]; then
            for tool in xdotool import; do
                command -v "$tool" >/dev/null || fail "Install xdotool and ImageMagick for the reference check."
            done
            runner+=(--smoke)
            # 自动点击只允许在独立测试显示器上运行。
            if [[ -z ${REFERENCE_TEST_DISPLAY:-} ]]; then
                command -v xvfb-run >/dev/null && command -v xauth >/dev/null ||
                    fail "Install xvfb and xauth for the private test display."
                exec xvfb-run -a -s '-screen 0 1600x1000x24 -nolisten tcp' \
                    bash -c 'export REFERENCE_TEST_DISPLAY="$DISPLAY"; exec "$@"' bash "${runner[@]}"
            fi
            export DISPLAY="$REFERENCE_TEST_DISPLAY"
        fi
        [[ -n ${DISPLAY:-} ]] || fail "Set DISPLAY for interactive use or run reference-smoke."
        exec "${runner[@]}"
        ;;
    android)
        if [[ ${1:-} == --vault ]]; then
            (( $# == 1 )) || fail "Use --vault without signing files."
            [[ -v DUNGEON_TEST_SIGNING_ZIP_B64 && -v DUNGEON_TEST_SIGNING_PASSWORD ]] ||
                fail "Request both personal signing variables for this task."
        else
            (( $# == 0 || $# == 2 )) || fail "Supply --vault, both signing files, or neither."
        fi
        [[ -s "$XDG_DATA_HOME/godot/export_templates/4.8.stable.mono/android_release.apk" ]] ||
            fail "Run setup --android first."
        bash tools/cloud/android_sdk.sh "$CLOUD_HOME"
        build_and_import
        if [[ ${1:-} == --vault ]]; then
            export DUNGEON_TEST_SIGNING_ZIP_B64 DUNGEON_TEST_SIGNING_PASSWORD
        fi
        exec python3 -I -B tools/cloud/android_export.py "$@"
        ;;
esac
