#!/usr/bin/env bash
# Downloads Valve's steam_api library (from the Steamworks.NET 2024.8.0 release, matching the NuGet package)
# into steam/. Without it the game runs fine but without Steam: hosting and joining go by IP.
# By using it you accept the Steamworks SDK Access Agreement: https://partner.steamgames.com/documentation/sdk_access_agreement
set -eu
cd "$(dirname "$0")/.."
VERSION=2024.8.0
ZIP=$(mktemp -d)/steamworks.zip
curl -sSfL -o "$ZIP" "https://github.com/rlabrecque/Steamworks.NET/releases/download/$VERSION/Steamworks.NET-Standalone_$VERSION.zip"
mkdir -p steam
for f in Windows-x64/steam_api64.dll OSX-Linux-x64/libsteam_api.so OSX-Linux-x64/steam_api.bundle/Contents/MacOS/libsteam_api.dylib; do
  if command -v unzip >/dev/null; then unzip -o -j -q "$ZIP" "$f" -d steam
  else python3 -c "import sys,zipfile,os; z=zipfile.ZipFile(sys.argv[1]); open(os.path.join('steam',os.path.basename(sys.argv[2])),'wb').write(z.read(sys.argv[2]))" "$ZIP" "$f"; fi
done
ls steam
echo "Done. Rebuild (dotnet build) so the library is copied next to the game."
