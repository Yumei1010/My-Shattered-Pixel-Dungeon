#!/usr/bin/env bash
# 用法：bash tools/cloud/android_sdk.sh "$CLOUD_HOME"。外部工具目录只读，下载包按原文件名缓存。
set -euo pipefail

fail() { printf 'Android setup: %s\n' "$*" >&2; exit 1; }
[[ $# == 1 && -n $1 ]] || fail "Usage: bash tools/cloud/android_sdk.sh CLOUD_HOME"
[[ $(uname -s -m) == "Linux x86_64" ]] || fail "Expected Linux x86_64."
home=${1%/}
[[ -n $home ]] || fail "Choose a dedicated tools directory."
cache="$home/downloads"
export JAVA_HOME="${JAVA_HOME:-$home/jdk17}"
export ANDROID_HOME="${ANDROID_HOME:-$home/android-sdk}"
repo=https://dl.google.com/android/repository
work=
trap 'if [[ -n $work ]]; then rm -rf -- "$work"; fi' EXIT

# 只发布通过摘要检查并完整解包的目录。失败时保留已安装的工具及已有缓存。
install_component() {
    local target=$1 url=$2 expected=$3 root=$4
    local file="$cache/${url##*/}" archive checksum
    [[ ! -e $target && ! -L $target ]] || return 0
    [[ ${CLOUD_OFFLINE:-} != 1 ]] || fail "Missing prepared component: $target"
    if [[ $target == "$JAVA_HOME" ]]; then
        [[ $JAVA_HOME == "$home/jdk17" ]] || fail "Missing external JDK: $JAVA_HOME"
    else
        [[ $ANDROID_HOME == "$home/android-sdk" ]] || fail "Missing external SDK component: $target"
        [[ ${ANDROID_SDK_LICENSE_ACCEPTED:-} == 1 ]] ||
            fail "For a new installation, review https://developer.android.com/studio/terms and set ANDROID_SDK_LICENSE_ACCEPTED=1 only if you accept the Android SDK license."
    fi
    mkdir -p -- "$cache" "$(dirname -- "$target")"
    if [[ -z $work ]]; then work=$(mktemp -d "$home/.android.XXXXXXXX"); fi
    archive=$file
    if [[ ! -f $archive ]]; then
        archive="$work/download"
        curl -q --proto '=https' --fail --location --silent --show-error --retry 3 \
            --connect-timeout 30 --max-time 900 --output "$archive" "$url"
    fi
    checksum=$(sha256sum < "$archive")
    [[ ${checksum%% *} == "$expected" ]] || fail "SHA-256 mismatch for $file. Check your download cache."
    if [[ $archive != "$file" ]]; then mv -T -- "$archive" "$file"; fi
    case $file in
        *.tar.gz) tar --no-same-owner -xzf "$file" -C "$work" ;;
        *.zip) unzip -q "$file" -d "$work" ;;
    esac
    mv -T -- "$work/$root" "$target"
}

install_component "$JAVA_HOME" \
    "https://github.com/adoptium/temurin17-binaries/releases/download/jdk-17.0.21.1%2B2/OpenJDK17U-jdk_x64_linux_hotspot_17.0.21.1_2.tar.gz" \
    0b0ac5eab6db6abaec68c9913bcddb31321e5da411c45073d520d9c125e6f7b4 jdk-17.0.21.1+2
for tool in java javac keytool jarsigner; do
    [[ -x $JAVA_HOME/bin/$tool ]] || fail "Missing $JAVA_HOME/bin/$tool"
done
[[ $("$JAVA_HOME/bin/javac" -version) =~ ^javac[[:space:]]17([.]|$) ]] || fail "Expected JDK 17 at $JAVA_HOME."

install_component "$ANDROID_HOME/platforms/android-36" "$repo/platform-36_r02.zip" \
    37607369a28c5b640b3a7998868d45898ebcb777565a0e85f9acf36f29631d2e android-36
install_component "$ANDROID_HOME/build-tools/36.1.0" "$repo/build-tools_r36.1_linux.zip" \
    a7b5889e4a79fcf3b0976bef40d401f4240fb1eed891d9d91169da1111e11d78 android-16
install_component "$ANDROID_HOME/platform-tools" "$repo/platform-tools_r37.0.3-linux.zip" \
    214548146cadb2ca3508143d8a1d4be4c59de5bb837253e3ede89ed74cf450d1 platform-tools
install_component "$ANDROID_HOME/cmdline-tools/latest" "$repo/commandlinetools-linux-17093898_latest.zip" \
    c71a5ad028f8cd0ed744b0876beb0007f93d082a7ba3e215685bb2b6420da9d3 cmdline-tools

platform="$ANDROID_HOME/platforms/android-36"
build="$ANDROID_HOME/build-tools/36.1.0"
[[ -s $platform/android.jar ]] && grep -Fxq 'AndroidVersion.ApiLevel=36' "$platform/source.properties" ||
    fail "Expected SDK Platform 36 at $platform."
grep -Fxq 'Pkg.Revision=36.1.0' "$build/source.properties" || fail "Expected Build-Tools 36.1.0 at $build."
for tool in "$build"/{aapt,aapt2,apksigner,zipalign} "$ANDROID_HOME"/{platform-tools/adb,cmdline-tools/latest/bin/sdkmanager}; do
    [[ -x $tool ]] || fail "Missing $tool"
done
"$build/apksigner" version >/dev/null
printf 'JDK 17, Android SDK Platform 36 and Build-Tools 36.1.0 verified.\n'
