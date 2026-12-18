#!/usr/bin/env bash
# Exports Bytebloom for one runtime with Godot and builds its installer and update packages with Velopack.
#   usage: package.sh <rid> <version> <out-dir>
#   rids:  win-x64 | linux-x64
#   needs: $GODOT (Godot 4.8 mono, with its export templates installed) and vpk on PATH
#
# Output per platform (in <out-dir>), named after the runtime so all platforms share one release:
#   Windows  ByteRPG-win-x64-Setup.exe     installer (per-user, Start menu + desktop shortcut)
#            ByteRPG-win-x64-Portable.zip  no-install copy
#   Linux    ByteRPG-linux-x64.AppImage    single-file app (needs squashfs-tools to build)
#            Bytebloom-<version>-linux-x64.tar.gz  plain export for the [devstarbyte] pacman repo (packaging/arch-repo/)
#   all      ByteRPG-<version>-<rid>-full.nupkg, releases.<rid>.json, assets.<rid>.json (what the in-game updater downloads)
#
# Both are built on Linux: Godot exports Windows builds from there too.
set -euo pipefail

rid="$1"
version="$2"
out="$(mkdir -p "$3" && cd "$3" && pwd)"
root="$(cd "$(dirname "$0")/../.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

case "$rid" in
  win-x64) preset="Windows Desktop"; exe=ByteRPG.exe ;;
  linux-x64) preset="Linux"; exe=ByteRPG ;;
  *) echo "unknown runtime: $rid" >&2; exit 1 ;;
esac

# Steam support: Valve's library goes next to the game (without it the game still runs, joining by IP).
[ -d "$root/steam" ] || bash "$root/tools/get_steam_api.sh"

# Godot builds the C# assemblies itself (self-contained: players don't need .NET installed).
mkdir -p "$work/app"
"$GODOT" --headless --path "$root" --import
"$GODOT" --headless --path "$root" --export-release "$preset" "$work/app/$exe"
[ -f "$work/app/$exe" ] || { echo "export failed: no $exe" >&2; exit 1; }
cp "$root/README.md" "$root/LICENSE" "$work/app/"

# Linux also gets a plain tarball (the game plus its desktop entry and icons) for the pacman packages.
if [[ "$rid" == linux-* ]]; then
  name="Bytebloom-$version-$rid"
  mkdir -p "$work/tar/$name/linux"
  cp -R "$work/app/." "$work/tar/$name/"
  cp -R "$root/packaging/linux/." "$work/tar/$name/linux/"
  tar -C "$work/tar" -czf "$out/$name.tar.gz" "$name"
fi

common=(
  --packId ByteRPG  # kept from before the rename to Bytebloom: installed copies update only within one packId
  --packVersion "$version"
  --packDir "$work/app"
  --packTitle Bytebloom
  --packAuthors DevStarByte
  --outputDir "$out"
  --runtime "$rid"
  --channel "$rid"
  --delta None
)

case "$rid" in
  win-*)
    # the game is Godot's own executable: vpk can't find Velopack's startup hook in it (Updater.Startup runs it)
    vpk "[win]" pack "${common[@]}" --mainExe "$exe" --icon "$root/packaging/icon.ico" --skipVeloAppCheck
    ;;
  linux-*)
    vpk pack "${common[@]}" --mainExe "$exe" --icon "$root/packaging/icon.png" --categories Game
    ;;
esac

echo "packed $rid $version"
