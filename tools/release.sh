#!/usr/bin/env bash
# Build a Release and publish it to GitHub with the full Quartz packages, the
# standalone Key Viewer packages, and the addon SDK DLL.
# Pre-release channels (alpha/beta/rc) are flagged as pre-releases.
#
# Release identity (Version + Channel) comes from Quartz/Core/Info.cs — set those
# there first. The per-(version, channel) build number is auto-incremented and
# tracked in build.json (repo root, source-only — never shipped). build.json is
# the only source of truth: the csproj's GenerateBuildInfo target reads it at
# compile time and bakes BuildInfo.Number into the DLL. This never edits Info.cs.
#
# A "full" release also carries a NAME (codename) and a CHANGELOG body:
#
#   -n, --name TEXT        one-line codename, appended to the title after an em
#                          dash:  "v2.0.0-alpha-29 — Editor Readout & BGA"
#   -m, --notes TEXT       changelog body (markdown). Overrides auto-generation.
#   -F, --notes-file PATH  read the changelog body from a file ("-" = stdin).
#       --no-auto          don't fall back to a git-log changelog when no notes
#                          are given (publish with just the build footer).
#       --dry-run          print tag / title / range / body and exit. No build
#                          number bump, no build, no publish — safe to preview.
#   -h, --help             this help.
#
# With no notes flag the script auto-drafts a changelog from the Conventional
# Commit subjects since the previous build's tag, so a bare `./tools/release.sh`
# still ships real notes. NOTE: tags in this repo can sit on older commits and
# builds are sometimes re-cut from one commit, so that range OVER-counts (it can
# include already-released work). For curated, de-duplicated notes use the agent
# flow in agents/release.md — it cross-checks prior release bodies.
#
# Every publish also rolls a "latest-<channel>" tag + pre-release (latest-alpha
# today) onto the build just published, so download links in docs and chat never
# go stale. That tag is intentionally not SemVer-parseable — which is what keeps
# the in-game updater from ever seeing the pointer as a version to offer.
#
# The mod links the game's managed DLLs, so it can't build in CI — run locally.
# Requires `gh` (authenticated), `jq`, and `git`.
set -euo pipefail

cd "$(dirname "$0")/.."

command -v gh  >/dev/null || { echo "gh required: brew install gh (then 'gh auth login')" >&2; exit 1; }
command -v jq  >/dev/null || { echo "jq required: brew install jq" >&2; exit 1; }
command -v git >/dev/null || { echo "git required" >&2; exit 1; }

usage() { sed -n '2,36p' "$0" | sed 's/^# \{0,1\}//'; }

# --- Parse flags ---------------------------------------------------------
name="" ; notes="" ; notes_file="" ; auto=1 ; dry_run=0
while [ $# -gt 0 ]; do
  case "$1" in
    -n|--name)       name="${2:?--name needs a value}"; shift 2 ;;
    -m|--notes)      notes="${2:?--notes needs a value}"; shift 2 ;;
    -F|--notes-file) notes_file="${2:?--notes-file needs a value}"; shift 2 ;;
    --no-auto)       auto=0; shift ;;
    --dry-run)       dry_run=1; shift ;;
    -h|--help)       usage; exit 0 ;;
    *) echo "unknown arg: $1 (try --help)" >&2; exit 2 ;;
  esac
done

INFO="Quartz/Core/Info.cs"
BUILDS="build.json"
[ -f "$BUILDS" ] || echo '{}' > "$BUILDS"

ver=$(grep -E 'const string Version' "$INFO" | sed -E 's/.*"([^"]+)".*/\1/')
chan=$(grep -E 'const string Channel' "$INFO" | sed -E 's/.*"([^"]+)".*/\1/')
owner=$(grep -E 'const string RepoOwner' "$INFO" | sed -E 's/.*"([^"]+)".*/\1/')
repo=$(grep -E 'const string RepoName' "$INFO" | sed -E 's/.*"([^"]+)".*/\1/')

# --- Compute tag, release flags, and the previous tag (changelog base) ----
if [ "$chan" = "stable" ]; then
  tag="v${ver}"
  blurb="Stable release ${ver}."
  flags="--latest"
  bumped=0
  # Best-effort previous release (newest published), used only as a diff base.
  prev_tag=$(gh release list --limit 1 --json tagName -q '.[0].tagName' 2>/dev/null || true)
else
  cur=$(jq -r --arg v "$ver" --arg c "$chan" '.[$v][$c] // 0' "$BUILDS")
  next=$((cur + 1))
  tag="v${ver}-${chan}-${next}"
  blurb="${chan} build ${next} of ${ver}."
  flags="--prerelease --latest=false"
  bumped=1
  # Previous build of THIS lineage is deterministic from the counter.
  if [ "$cur" -gt 0 ]; then prev_tag="v${ver}-${chan}-${cur}"; else
    prev_tag=$(gh release list --limit 1 --json tagName -q '.[0].tagName' 2>/dev/null || true)
  fi
fi

# Only diff from a base we actually have locally.
if [ -n "${prev_tag:-}" ] && git rev-parse -q --verify "refs/tags/${prev_tag}" >/dev/null 2>&1; then
  range="${prev_tag}..HEAD"
else
  prev_tag="" ; range="HEAD"
fi

# --- Auto-draft a changelog from Conventional Commit subjects -------------
gen_changelog() {
  local subj type desc
  local -a feats=() fixes=() perfs=() others=()
  while IFS= read -r subj; do
    [ -n "$subj" ] || continue
    type=$(printf '%s' "$subj" | sed -E 's/^([a-z]+)(\([^)]*\))?!?:.*/\1/')
    desc=$(printf '%s' "$subj" | sed -E 's/^[a-z]+(\([^)]*\))?!?:[[:space:]]*//')
    case "$type" in
      feat) feats+=("$desc") ;;
      fix)  fixes+=("$desc") ;;
      perf) perfs+=("$desc") ;;
      build|chore|ci|docs|style|test|refactor) : ;;  # housekeeping — omit
      *)    others+=("$desc") ;;
    esac
  done < <(git log --no-merges --pretty=%s "$range")

  [ ${#feats[@]}  -gt 0 ] && { printf '### New\n';         printf -- '- %s\n' "${feats[@]}";  printf '\n'; }
  [ ${#fixes[@]}  -gt 0 ] && { printf '### Fixed\n';       printf -- '- %s\n' "${fixes[@]}";  printf '\n'; }
  [ ${#perfs[@]}  -gt 0 ] && { printf '### Performance\n'; printf -- '- %s\n' "${perfs[@]}";  printf '\n'; }
  [ ${#others[@]} -gt 0 ] && { printf '### Other\n';       printf -- '- %s\n' "${others[@]}"; printf '\n'; }
  return 0
}

# --- Assemble the release body -------------------------------------------
if   [ -n "$notes_file" ]; then
  if [ "$notes_file" = "-" ]; then changelog=$(cat); else changelog=$(cat "$notes_file"); fi
elif [ -n "$notes" ]; then
  changelog="$notes"
elif [ "$auto" -eq 1 ]; then
  changelog=$(gen_changelog)
  [ -n "$changelog" ] || changelog="_No notable changes._"
else
  changelog=""
fi

footer="$blurb"
if [ -n "$prev_tag" ]; then footer="${footer}  ·  ${prev_tag}…${tag}"; fi

# Lead with the two files a human is here for. GitHub lists assets alphabetically
# with no hint which is the mod, so without this the answer to "what do I click"
# is buried.
dl="https://github.com/${owner}/${repo}/releases/download/${tag}"
# A function, not $(cat <<EOF …): macOS's bash 3.2 reads the apostrophe in "don't" below as an
# open quote inside $( ) and cannot parse the script at all.
downloads_md() {
cat <<EOF
## Download

| | |
|---|---|
| **[Quartz.zip]($dl/Quartz.zip)** | MelonLoader — start here |
| **[QuartzUmm.zip]($dl/QuartzUmm.zip)** | UnityModManager |
| **[QuartzKeyViewer.zip]($dl/QuartzKeyViewer.zip)** | Standalone Key Viewer — MelonLoader |
| **[QuartzKeyViewerUmm.zip]($dl/QuartzKeyViewerUmm.zip)** | Standalone Key Viewer — UnityModManager |

Every feature is included; you pick what to turn on from **Features** inside the game. Step-by-step instructions are in the [install guide](https://quartzz.xyz/docs/install/).

The other files below are for the mod itself — you don't need to download them.
EOF
}
downloads=$(downloads_md)

if [ -n "$changelog" ]; then
  body=$(printf '%s\n\n---\n\n%s\n\n---\n%s\n' "$downloads" "$changelog" "$footer")
else
  body=$(printf '%s\n\n---\n%s\n' "$downloads" "$footer")
fi

title="$tag"
if [ -n "$name" ]; then title="${tag} — ${name}"; fi

# --- Dry run: show everything, mutate nothing ----------------------------
if [ "$dry_run" -eq 1 ]; then
  printf '== DRY RUN (no bump, no build, no publish) ==\n'
  printf 'tag:    %s\ntitle:  %s\nrange:  %s\nflags:  %s\n\n----- body -----\n%s\n' \
    "$tag" "$title" "$range" "$flags" "$body"
  exit 0
fi

# A release tag must describe exactly the tree that produced its binaries.
# Refuse staged, unstaged, and untracked source changes before bumping the build
# number; otherwise the uploaded assets can contain code absent from the tag.
dirty=$(git status --porcelain --untracked-files=normal)
if [ -n "$dirty" ]; then
  echo "working tree is not clean — commit or set aside every change before releasing:" >&2
  printf '%s\n' "$dirty" >&2
  exit 1
fi
# gh creates a missing tag on the remote default branch, not on local HEAD, so the
# assets must come from a commit that is already pushed; the tag is pinned to it below.
git fetch --quiet origin
release_commit=$(git rev-parse HEAD)
if [ "$release_commit" != "$(git rev-parse -q --verify '@{u}' 2>/dev/null)" ]; then
  echo "HEAD is not the pushed upstream commit — push (or pull) before releasing" >&2
  exit 1
fi

# Every build below ships lib/Facet.0.2.dll: make it a fresh build of a committed Facet,
# not whatever lib/ happens to hold. Stops on a Facet tree with uncommitted changes.
tools/update-facet.sh

# Quartz also ships PrismLib (PrismLib.bundle, PrismLib.UI.dll): the published release, plus the
# feed's Facet when it lists one. A build that needs an unreleased PrismLib API fails here.
tools/update-prismlib.sh

# --- Commit the build-number bump (prerelease only) ----------------------
if [ "$bumped" -eq 1 ]; then
  tmp=$(mktemp)
  jq --arg v "$ver" --arg c "$chan" --argjson n "$next" '.[$v][$c] = $n' "$BUILDS" > "$tmp" && mv "$tmp" "$BUILDS"
  echo "Build number: ${cur} -> ${next}  (${ver} ${chan})"
fi

# --- Fast preflight before compiling all 4 release targets ----------------
python3 scripts/check_conventions.py || exit 1
scripts/test.sh || exit 1

echo "Building ${tag} (ML, UMM, KeyViewer ML, KeyViewer UMM in parallel) ..."
dotnet restore Quartz/Quartz.csproj -v quiet --nologo
build_pids=()
dotnet build Quartz/Quartz.csproj --no-restore -c Release &
build_pids+=($!)
dotnet build Quartz/Quartz.csproj --no-restore -c Release -p:LoaderTarget=UMM &
build_pids+=($!)
dotnet build Quartz/Quartz.csproj --no-restore -c Release -p:Flavor=KeyViewer &
build_pids+=($!)
dotnet build Quartz/Quartz.csproj --no-restore -c Release -p:Flavor=KeyViewer -p:LoaderTarget=UMM &
build_pids+=($!)
build_rc=0
for pid in "${build_pids[@]}"; do
  wait "$pid" || build_rc=$?
done
[ "$build_rc" -eq 0 ] || exit "$build_rc"

# --- Drift gate: committed stubs must still describe the installed game ---
# stubs/ is what CI compiles the whole tree against, and stubs/PATCH-TARGETS.json is
# what proves every Harmony patch still has a target. Reuses the ML/UMM Release DLLs
# just built above (--no-build) so a release still never ships past stale stubs.
echo "Verifying stubs against the installed game ..."
tools/gen-stubs.sh --check --no-build || {
  echo "stubs are stale — run tools/gen-stubs.sh and commit the result" >&2
  exit 1
}

# Quartz.zip is the full MelonLoader install (bootstrap + versioned runtime +
# lang/fonts), built by the csproj PostBuild target. It doubles as the
# auto-update package: the launch-time bootstrap's update engine downloads this
# same asset and extracts the versioned runtime out of it. The bare Quartz.dll
# asset is gone — the payload is no longer a MelonMod, so dropping it into
# Mods/ would silently load nothing.
# QuartzUmm.zip is the self-contained UnityModManager mod folder — the UMM
# build's updaters (in-game and launch-time) download THIS asset, so it must
# ship every release.
quartz_zip="dist/Quartz.zip"
quartz_umm_zip="dist/QuartzUmm.zip"
keyviewer_zip="dist/QuartzKeyViewer.zip"
keyviewer_umm_zip="dist/QuartzKeyViewerUmm.zip"
[ -f "$quartz_zip" ] || { echo "dist/Quartz.zip missing — aborting" >&2; exit 1; }
[ -f "$quartz_umm_zip" ] || { echo "dist/QuartzUmm.zip missing — aborting" >&2; exit 1; }
[ -f "$keyviewer_zip" ] || { echo "dist/QuartzKeyViewer.zip missing — aborting" >&2; exit 1; }
[ -f "$keyviewer_umm_zip" ] || { echo "dist/QuartzKeyViewerUmm.zip missing — aborting" >&2; exit 1; }

# The addon SDK reference assembly, regenerated by the build's PublishAddonSdk
# target. It is NOT committed: it is emitted fresh on every build with a new
# MVID, so tracking it left the working tree dirty after any build. Releases are
# how modders get it — the latest-alpha roll below gives them a stable URL:
#   .../releases/download/latest-alpha/QuartzAddon.dll
# Keep it attached to every release; sdk/QuartzAddon.props errors out without a
# QuartzAddon.dll beside it, so a missing asset means nobody can build a .qaddon.
sdk_dll="sdk/QuartzAddon.dll"
[ -f "$sdk_dll" ] || { echo "sdk/QuartzAddon.dll missing — aborting" >&2; exit 1; }

# gh wants the body from a file (preserves markdown + newlines).
notes_tmp=$(mktemp)
printf '%s\n' "$body" > "$notes_tmp"
trap 'rm -f "$notes_tmp"' EXIT

echo "Publishing ${title} ..."
if gh release view "$tag" >/dev/null 2>&1; then
  # Re-publish: refresh title + notes, then replace the assets.
  gh release edit "$tag" --title "$title" --notes-file "$notes_tmp"
  gh release upload "$tag" "$quartz_zip" "$quartz_umm_zip" "$keyviewer_zip" "$keyviewer_umm_zip" "$sdk_dll" --clobber
else
  # shellcheck disable=SC2086
  gh release create "$tag" "$quartz_zip" "$quartz_umm_zip" "$keyviewer_zip" "$keyviewer_umm_zip" "$sdk_dll" --title "$title" --notes-file "$notes_tmp" --target "$release_commit" $flags
fi

# --- Roll this channel's "latest" pointer --------------------------------
# A tag + pre-release that always names the newest build of this channel, so
# links in docs and chat never go stale:
#   .../releases/download/latest-alpha/Quartz.zip
#
# The tag is deliberately NOT SemVer-parseable, and that is load-bearing: the
# in-game updater walks the whole releases feed and skips every tag that
# SemVer.TryParse rejects (UpdateService.FetchLatest), so this pointer can never
# be offered as an upgrade or re-nag anyone. Keep it that way — a name like
# "v2.0.0-latest" WOULD parse, and would break exactly that.
#
# Never --latest: GitHub's "Latest" badge belongs on the real release, not on a
# pointer to it.
roll_tag="latest-${chan}"
roll_flags="--latest=false"
[ "$chan" = "stable" ] || roll_flags="--prerelease --latest=false"

roll_pointer() {
  # Point the tag at the commit the real release was cut from rather than at the
  # local HEAD: gh created "$tag" server-side, and a local bump commit or a
  # concurrent session can leave HEAD somewhere else entirely.
  git fetch --tags --force --quiet origin "refs/tags/${tag}:refs/tags/${tag}" || return 1
  git tag -f "$roll_tag" "${tag}^{commit}" >/dev/null || return 1
  # Scoped to this one ref on purpose — a rolling pointer is the only thing in
  # this repo that is ever meant to move.
  git push --force --quiet origin "refs/tags/${roll_tag}" || return 1

  local roll_title roll_notes
  roll_title="Latest ${chan}: ${title}"
  roll_notes=$(mktemp)
  {
    printf 'Rolling pointer to the newest **%s** build — right now that is [%s](https://github.com/%s/%s/releases/tag/%s).\n\n' \
      "$chan" "$title" "$owner" "$repo" "$tag"
    printf 'These links always serve the newest %s build:\n\n' "$chan"
    printf -- '- [Quartz.zip](https://github.com/%s/%s/releases/download/%s/Quartz.zip) — MelonLoader\n' "$owner" "$repo" "$roll_tag"
    printf -- '- [QuartzUmm.zip](https://github.com/%s/%s/releases/download/%s/QuartzUmm.zip) — UnityModManager\n' "$owner" "$repo" "$roll_tag"
    printf -- '- [QuartzKeyViewer.zip](https://github.com/%s/%s/releases/download/%s/QuartzKeyViewer.zip) — standalone Key Viewer for MelonLoader\n' "$owner" "$repo" "$roll_tag"
    printf -- '- [QuartzKeyViewerUmm.zip](https://github.com/%s/%s/releases/download/%s/QuartzKeyViewerUmm.zip) — standalone Key Viewer for UnityModManager\n' "$owner" "$repo" "$roll_tag"
    printf -- '- [QuartzAddon.dll](https://github.com/%s/%s/releases/download/%s/QuartzAddon.dll) — addon SDK reference assembly\n\n' "$owner" "$repo" "$roll_tag"
    printf -- '---\n\n%s\n' "$body"
  } > "$roll_notes"

  if gh release view "$roll_tag" >/dev/null 2>&1; then
    gh release edit "$roll_tag" --title "$roll_title" --notes-file "$roll_notes" \
      && gh release upload "$roll_tag" "$quartz_zip" "$quartz_umm_zip" "$keyviewer_zip" "$keyviewer_umm_zip" "$sdk_dll" --clobber
  else
    # shellcheck disable=SC2086
    gh release create "$roll_tag" "$quartz_zip" "$quartz_umm_zip" "$keyviewer_zip" "$keyviewer_umm_zip" "$sdk_dll" \
      --title "$roll_title" --notes-file "$roll_notes" $roll_flags
  fi
  local rc=$?
  rm -f "$roll_notes"
  return $rc
}

echo "Rolling ${roll_tag} -> ${tag} ..."
if roll_pointer; then
  echo "Rolled: ${roll_tag}"
else
  # The real release is already public by now; a stale pointer is a nuisance,
  # not a reason to report the release itself as failed.
  echo "WARNING: could not update ${roll_tag} — ${tag} itself published fine. Re-run to retry." >&2
fi

echo "Done: ${title}"
if [ "$bumped" -eq 1 ]; then
  echo "Commit the bump:  git add ${BUILDS} && git commit -m \"build: bump ${chan} to ${next}\""
fi
