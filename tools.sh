#!/usr/bin/env bash
# Linux counterpart of tools.cmd: build / install / run the launcher.
#
#   ./tools.sh dev                 build Dev + install + launch
#   ./tools.sh release             build Release + install + launch
#   ./tools.sh build <dev|release>
#   ./tools.sh install <dev|release>
#   ./tools.sh run                 launch the installed app
#   ./tools.sh setup-runtime       install the custom libmonosgen-2.0.so into the SDK pack
#   ./tools.sh doctor              show detected tools
#
# Extra arguments after build|dev|release are passed to dotnet build.
#
# Overrides: DOTNET (dotnet binary), ANDROID_HOME / ANDROID_SDK_ROOT, JAVA_HOME, ANDROID_SERIAL.
# Release signing (optional; without it Release uses the repo debug.keystore):
#   RELEASE_KEYSTORE=path RELEASE_KEY_ALIAS=alias RELEASE_KEYSTORE_PASSWORD_FILE=path
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$ROOT/Launcher/Launcher.csproj"
PACKAGE="abc.smapi.gameloader.birdy"
CUSTOM_RUNTIME="$ROOT/SharedLibs/native/arm64-v8a/libmonosgen-2.0.so"

log() { echo "[tools] $*"; }
die() { echo "[tools] error: $*" >&2; exit 1; }

find_dotnet() {
    if [[ -n "${DOTNET:-}" ]]; then echo "$DOTNET"; return; fi
    for candidate in "$HOME/.dotnet9/dotnet" "$HOME/.dotnet/dotnet"; do
        [[ -x "$candidate" ]] && { echo "$candidate"; return; }
    done
    command -v dotnet || die "dotnet not found (set DOTNET=/path/to/dotnet)"
}

find_android_sdk() {
    for candidate in "${ANDROID_HOME:-}" "${ANDROID_SDK_ROOT:-}" "$HOME/.android-sdk" "$HOME/Android/Sdk"; do
        [[ -n "$candidate" && -d "$candidate/platforms" ]] && { echo "$candidate"; return; }
    done
    die "Android SDK not found (set ANDROID_HOME)"
}

find_java_home() {
    if [[ -n "${JAVA_HOME:-}" ]]; then echo "$JAVA_HOME"; return; fi
    local java
    java="$(command -v java)" || die "java not found (set JAVA_HOME, e.g. via 'nix shell nixpkgs#jdk17')"
    dirname "$(dirname "$(readlink -f "$java")")"
}

find_adb() {
    command -v adb && return
    local sdk; sdk="$(find_android_sdk)"
    [[ -x "$sdk/platform-tools/adb" ]] && { echo "$sdk/platform-tools/adb"; return; }
    die "adb not found"
}

config_name() {
    case "${1:-}" in
        dev) echo "Dev" ;;
        release) echo "Release" ;;
        *) die "expected dev or release, got '${1:-}'" ;;
    esac
}

apk_path() { echo "$ROOT/Launcher/bin/$(config_name "$1")/net9.0-android/$PACKAGE-Signed.apk"; }

# The stock Mono runtime blocks reflection into private/protected game members, which SMAPI's Harmony
# patches need (fails with FieldAccessException). See Launcher/docs/building.md.
runtime_pack_lib() {
    local dotnet_root; dotnet_root="$(dirname "$(readlink -f "$(find_dotnet)")")"
    ls -d "$dotnet_root"/packs/Microsoft.NETCore.App.Runtime.Mono.android-arm64/*/runtimes/android-arm64/native/libmonosgen-2.0.so 2>/dev/null | sort -V | tail -1
}

check_runtime() {
    local lib; lib="$(runtime_pack_lib)"
    [[ -n "$lib" ]] || die "Mono android-arm64 runtime pack not found; run 'dotnet workload install android'"
    if ! cmp -s "$lib" "$CUSTOM_RUNTIME"; then
        die "SDK pack has the stock libmonosgen-2.0.so ($lib). Run './tools.sh setup-runtime' first."
    fi
}

cmd_setup_runtime() {
    local lib; lib="$(runtime_pack_lib)"
    [[ -n "$lib" ]] || die "Mono android-arm64 runtime pack not found"
    [[ -f "$lib.stock.bak" ]] || cp "$lib" "$lib.stock.bak"
    cp "$CUSTOM_RUNTIME" "$lib"
    log "custom runtime installed into $lib (stock backup: $lib.stock.bak)"
}

cmd_build() {
    local config; config="$(config_name "$1")"
    shift
    check_runtime
    local dotnet sdk java
    dotnet="$(find_dotnet)"; sdk="$(find_android_sdk)"; java="$(find_java_home)"
    local signing=()
    if [[ $config == Release && -n "${RELEASE_KEYSTORE:-}" ]]; then
        [[ -f "$RELEASE_KEYSTORE" ]] || die "RELEASE_KEYSTORE not found: $RELEASE_KEYSTORE"
        [[ -f "${RELEASE_KEYSTORE_PASSWORD_FILE:-}" ]] || die "set RELEASE_KEYSTORE_PASSWORD_FILE"
        log "signing with $RELEASE_KEYSTORE"
        # env: instead of file: because apksigner reads one line per password from a shared file
        SMAPI_SIGNING_PASSWORD="$(head -n1 "$RELEASE_KEYSTORE_PASSWORD_FILE")"
        export SMAPI_SIGNING_PASSWORD
        signing=(
            -p:AndroidKeyStore=True
            -p:AndroidSigningKeyStore="$RELEASE_KEYSTORE"
            -p:AndroidSigningKeyAlias="${RELEASE_KEY_ALIAS:?set RELEASE_KEY_ALIAS}"
            -p:AndroidSigningStorePass=env:SMAPI_SIGNING_PASSWORD
            -p:AndroidSigningKeyPass=env:SMAPI_SIGNING_PASSWORD
        )
    fi
    log "build $config"
    local dotnet_root; dotnet_root="$(dirname "$(readlink -f "$dotnet")")"
    # Release runs "dotnet tool restore" from the csproj, so dotnet must be on PATH
    PATH="$(dirname "$dotnet"):$PATH" DOTNET_ROOT="$dotnet_root" DOTNET_CLI_TELEMETRY_OPTOUT=1 \
        "$dotnet" build "$PROJECT" -c "$config" \
        -p:AndroidSdkDirectory="$sdk" -p:JavaSdkDirectory="$java" \
        "${signing[@]}" "$@"
    log "apk: $(apk_path "${config,,}")"
}

cmd_install() {
    local apk; apk="$(apk_path "$1")"
    [[ -f "$apk" ]] || die "no APK at $apk; build first"
    log "install $apk"
    "$(find_adb)" install -r "$apk"
}

cmd_run() {
    local adb; adb="$(find_adb)"
    log "launch $PACKAGE"
    "$adb" shell am force-stop "$PACKAGE"
    "$adb" shell monkey -p "$PACKAGE" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
}

cmd_doctor() {
    echo "dotnet:      $(find_dotnet)"
    echo "android sdk: $(find_android_sdk)"
    echo "java home:   $(find_java_home)"
    echo "adb:         $(find_adb)"
    local lib; lib="$(runtime_pack_lib)"
    if [[ -n "$lib" ]] && cmp -s "$lib" "$CUSTOM_RUNTIME"; then
        echo "runtime:     custom libmonosgen installed ($lib)"
    else
        echo "runtime:     STOCK libmonosgen. Run './tools.sh setup-runtime'"
    fi
}

case "${1:-help}" in
    dev)            shift; cmd_build dev "$@" && cmd_install dev && cmd_run ;;
    release)        shift; cmd_build release "$@" && cmd_install release && cmd_run ;;
    build)          shift; cmd_build "${1:-dev}" "${@:2}" ;;
    install)        cmd_install "${2:-dev}" ;;
    run)            cmd_run ;;
    setup-runtime)  cmd_setup_runtime ;;
    doctor)         cmd_doctor ;;
    *)              sed -n '2,17p' "$0" | sed 's/^# \{0,1\}//' ;;
esac
