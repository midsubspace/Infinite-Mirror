#!/usr/bin/env bash
set -euo pipefail

# Called from an MSYS2 UCRT64 shell after installing the workflow's dependencies.
[[ "${MSYSTEM:-}" == UCRT64 ]] || { echo "Use the UCRT64 environment."; exit 1; }
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"
revision=026f9ba0a59d41002958e32f594c50d4be12c687
work="$root/.build/uxplay"
package="$root/dist/InfiniteMirror"
runtime="$package/receiver"
mkdir -p "$root/.build" "$runtime/bin" "$runtime/lib/gstreamer-1.0" "$runtime/libexec/gstreamer-1.0" "$runtime/share" "$package/third-party"
if [[ ! -d "$work/.git" ]]; then
  git init "$work"
  git -C "$work" remote add origin https://github.com/FDH2/UxPlay.git
fi
git -C "$work" fetch --depth=1 origin "$revision"
git -C "$work" checkout --force --detach FETCH_HEAD
[[ "$(git -C "$work" rev-parse HEAD)" == "$revision" ]]
# UxPlay's stdout is piped to the WPF control window. Flush each log entry
# immediately so the PIN and diagnostics are visible without a physical console.
grep -q '^    va_end(vargs);' "$work/uxplay.cpp"
sed -i '/^    va_end(vargs);/i\    fflush(stdout);' "$work/uxplay.cpp"

cmake -S "$work" -B "$root/.build/receiver" -G Ninja \
  -DCMAKE_BUILD_TYPE=Release -DNO_MARCH_NATIVE=ON -DUSE_DNS_SD=OFF -DUSE_MDNS=ON
cmake --build "$root/.build/receiver" --parallel 4
cp "$root/.build/receiver/uxplay.exe" "$runtime/bin/"

# Keep the UCRT GStreamer runtime together; codec/sink plugins load libraries
# dynamically, so shipping only uxplay.exe and its direct imports is insufficient.
cp /ucrt64/bin/*.dll "$runtime/bin/"
cp /ucrt64/bin/gst-inspect-1.0.exe /ucrt64/bin/gst-launch-1.0.exe "$runtime/bin/"
cp /ucrt64/lib/gstreamer-1.0/*.dll "$runtime/lib/gstreamer-1.0/"
scanner="$(find /ucrt64 -type f -name gst-plugin-scanner.exe -print -quit)"
[[ -n "$scanner" ]] || { echo "GStreamer plugin scanner not found"; exit 1; }
cp "$scanner" "$runtime/libexec/gstreamer-1.0/"
for folder in gstreamer-1.0 glib-2.0 fontconfig; do
  if [[ -d "/ucrt64/share/$folder" ]]; then
    cp -r "/ucrt64/share/$folder" "$runtime/share/"
  fi
done
if [[ -d /ucrt64/etc/fonts ]]; then
  mkdir -p "$runtime/etc"
  cp -r /ucrt64/etc/fonts "$runtime/etc/"
fi

# Record the exact upstream revision and dependencies and provide the actual
# modified, corresponding UxPlay source (including the small log-flush change).
printf '%s\n' "$revision" > "$package/third-party/uxplay-revision.txt"
cp "$work/LICENSE" "$package/third-party/UxPlay-LICENSE.txt"
git -C "$work" diff > "$package/third-party/uxplay-log-flush.patch"
tar --exclude=.git -czf "$package/third-party/uxplay-source.tar.gz" -C "$work" .
pacman -Q > "$package/third-party/msys2-package-versions.txt"
if [[ -d /ucrt64/share/licenses ]]; then
  cp -r /ucrt64/share/licenses "$package/third-party/msys2-licenses"
fi
# Identify the packages providing the actual DLLs.
{
  for file in /ucrt64/bin/*.dll /ucrt64/lib/gstreamer-1.0/*.dll \
    /ucrt64/bin/gst-inspect-1.0.exe /ucrt64/bin/gst-launch-1.0.exe "$scanner"; do
    pacman -Qqo "$file" || true
  done
} | sort -u > "$package/third-party/runtime-packages.txt"

