#!/usr/bin/env bash
# Regenerate stubs/ — the compile-only stand-ins CI builds the mod against.
#
# Usage: tools/gen-stubs.sh [--check] [--no-build]
#   --check     compare against the committed stubs and exit 1 on any difference,
#               writing nothing. This is the drift gate: the stubs are what CI
#               compiles against, so if they disagree with the installed game then
#               CI is proving something about an API that no longer exists.
#   --no-build  skip building ML/UMM Release DLLs and read the already-built outputs.
#
# Needs a real game install (located exactly like build.sh does) plus a local
# build of the mod, since the generator derives the stub set
# from the compiled IL's reference tables rather than from the sources.
set -euo pipefail

cd "$(dirname "$0")/.."

MODE=""
NO_BUILD=0
for arg in "$@"; do
    case "$arg" in
        --check)    MODE="--check" ;;
        --no-build) NO_BUILD=1 ;;
        *) echo "ERROR: unknown arg '$arg' (usage: tools/gen-stubs.sh [--check] [--no-build])" >&2; exit 2 ;;
    esac
done

# --- Locate the game (same probe order as build.sh) ---
detect_gamepath() {
    if [[ -n "${GAMEPATH:-}" ]]; then echo "$GAMEPATH"; return; fi
    if [[ -f Directory.Build.props ]]; then
        local fromprops
        fromprops="$(grep -oE '<GamePath>[^<]+' Directory.Build.props | sed 's/<GamePath>//' || true)"
        [[ -n "$fromprops" && -d "$fromprops" ]] && { echo "$fromprops"; return; }
    fi
    local candidates=(
        "$HOME/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice"
        "$HOME/.local/share/Steam/steamapps/common/A Dance of Fire and Ice"
        "/c/Program Files (x86)/Steam/steamapps/common/A Dance of Fire and Ice"
        "C:/Program Files (x86)/Steam/steamapps/common/A Dance of Fire and Ice"
    )
    for c in "${candidates[@]}"; do [[ -d "$c" ]] && { echo "$c"; return; }; done
    return 1
}

resolve_managed() {
    local gp="$1"
    if [[ -f Directory.Build.props ]]; then
        local fromprops
        fromprops="$(grep -oE '<GameData>[^<]+' Directory.Build.props | sed 's/<GameData>//' || true)"
        [[ -n "$fromprops" && -f "$gp/$fromprops/Managed/Assembly-CSharp.dll" ]] && { echo "$gp/$fromprops/Managed"; return; }
    fi
    for d in "ADanceOfFireAndIce.app/Contents/Resources/Data" "A Dance of Fire and Ice_Data" "ADanceOfFireAndIce_Data"; do
        [[ -f "$gp/$d/Managed/Assembly-CSharp.dll" ]] && { echo "$gp/$d/Managed"; return; }
    done
    return 1
}

GP="$(detect_gamepath)" || { echo "ERROR: game install not found. Set GAMEPATH."; exit 1; }
MANAGED="$(resolve_managed "$GP")" || { echo "ERROR: Managed/ not found under $GP"; exit 1; }

# --- Build everything so there is IL to read ---
# BOTH loader targets: LoaderUmm.cs only compiles under QUARTZ_UMM, so a stub set
# derived from the MelonLoader build alone has no UnityModManager surface in it and
# the UMM build then fails against the stubs.
if [[ "$NO_BUILD" -eq 0 ]]; then
    echo ">> building mod (ML + UMM) (Release) to derive the stub set from..."
    dotnet restore Quartz/Quartz.csproj -v quiet --nologo >/dev/null
    dotnet build Quartz/Quartz.csproj --no-restore -c Release -p:QuartzSkipPackaging=true -v quiet --nologo >/dev/null &
    pid_ml=$!
    dotnet build Quartz/Quartz.csproj --no-restore -c Release -p:LoaderTarget=UMM -p:QuartzSkipPackaging=true -v quiet --nologo >/dev/null &
    pid_umm=$!
    rc=0
    wait "$pid_ml"  || rc=$?
    wait "$pid_umm" || rc=$?
    (( rc == 0 )) || exit "$rc"
    # The Key Viewer flavour alone keeps the classic uGUI menu (QUARTZ_CLASSIC_UI), whose UnityEngine.UI and TMP surface
    # the full builds no longer reference.
    dotnet build Quartz/Quartz.csproj -c Release -p:Flavor=KeyViewer -p:AutoInstall=false -p:QuartzSkipPackaging=true -v quiet --nologo >/dev/null
else
    for req in "Quartz/bin/Release/netstandard2.1/Quartz.dll" "Quartz/bin/umm/Release/netstandard2.1/QuartzUmm.dll"; do
        [[ -f "$req" ]] || { echo "ERROR: --no-build requires $req to exist" >&2; exit 1; }
    done
fi

INPUTS=(--input "Quartz/bin/Release/netstandard2.1/Quartz.dll")
[[ -f Quartz/bin/umm/Release/netstandard2.1/QuartzUmm.dll ]] \
    && INPUTS+=(--input "Quartz/bin/umm/Release/netstandard2.1/QuartzUmm.dll")
[[ -f Quartz/bin/kv/Release/netstandard2.1/QuartzKeyViewer.dll ]] \
    && INPUTS+=(--input "Quartz/bin/kv/Release/netstandard2.1/QuartzKeyViewer.dll")
# The bootstrap talks to the loaders directly (MelonMod, ModEntry.Info) and the
# engine leans on Newtonsoft surface the payload never touched, so both loader
# variants of each join the stub-deriving set.
for dll in \
    "Quartz.Bootstrap/bin/ml/Release/netstandard2.1/Quartz.Bootstrap.dll" \
    "Quartz.Bootstrap/bin/umm/Release/netstandard2.1/QuartzUmm.Bootstrap.dll" \
    "Quartz.UpdateEngine/bin/ml/Release/netstandard2.1/Quartz.UpdateEngine.dll" \
    "Quartz.UpdateEngine/bin/umm/Release/netstandard2.1/QuartzUmm.UpdateEngine.dll"; do
    [[ -f "$dll" ]] && INPUTS+=(--input "$dll")
done
echo ">> reading $(( ${#INPUTS[@]} / 2 )) assemblies"

# Search order mirrors the HintPath order in Quartz/Quartz.csproj, because the
# resolver takes the FIRST directory holding a matching assembly name and both
# loaders ship a 0Harmony at a different version. UMM's 2.4.2 has to win: the mod
# compiles against it, and MelonLoader's 2.10.2 also keeps an obsolete 5-argument
# Harmony.Patch overload whose parameters are NOT optional, so a stub derived from
# 2.10.2 drops the defaults that the named-argument call sites need.
LIBS=()
[[ -d "$MANAGED/UnityModManager" ]] && LIBS+=(--lib "$MANAGED/UnityModManager")
[[ -d "$GP/MelonLoader/net35" ]] && LIBS+=(--lib "$GP/MelonLoader/net35")
LIBS+=(--lib lib)

# --source feeds the nameof/Harmony-string scan: those names are compile-time only
# and leave no trace in the IL, so they cannot be recovered from --input alone.
dotnet run --project tools/StubGen/StubGen.csproj -c Release -v quiet --nologo -- \
    --game "$MANAGED" \
    "${LIBS[@]}" \
    --source Quartz --source Quartz.Bootstrap --source Quartz.UpdateEngine --source sdk \
    "${INPUTS[@]}" \
    --out stubs \
    ${MODE:+"$MODE"}
