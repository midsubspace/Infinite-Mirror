param([Parameter(Mandatory=$true)][string]$Package)
$ErrorActionPreference = 'Stop'
$Package = (Resolve-Path $Package).Path
$receiver = Join-Path $Package 'receiver'
$bin = Join-Path $receiver 'bin'
$plugins = Join-Path $receiver 'lib\gstreamer-1.0'
$scanner = Join-Path $receiver 'libexec\gstreamer-1.0\gst-plugin-scanner.exe'
foreach ($file in @('InfiniteMirror.exe', 'receiver\bin\uxplay.exe', 'receiver\bin\gst-inspect-1.0.exe', 'third-party\uxplay-source.tar.gz')) {
    if (!(Test-Path (Join-Path $Package $file))) { throw "Missing packaged file: $file" }
}
if (!(Test-Path $scanner)) { throw 'Missing GStreamer plugin scanner' }

# Restrict PATH to the actual portable package and Windows, not the build toolchain.
$env:PATH = "$bin;$env:WINDIR\System32;$env:WINDIR"
$env:GST_PLUGIN_SYSTEM_PATH_1_0 = $plugins
$env:GST_PLUGIN_PATH_1_0 = ''
$env:GST_PLUGIN_SYSTEM_PATH = $plugins
$env:GST_PLUGIN_PATH = ''
$env:GST_PLUGIN_SCANNER = $scanner
$env:GST_REGISTRY = Join-Path $env:RUNNER_TEMP 'infinite-mirror-test-registry.bin'
$env:GST_DEBUG_NO_COLOR = '1'
$rc = Join-Path $env:RUNNER_TEMP 'infinite-mirror-smoke.rc'
Set-Content -Encoding ascii -Path $rc -Value '# empty test config'
& (Join-Path $bin 'uxplay.exe') -rc $rc -v
if ($LASTEXITCODE -ne 0) { throw "UxPlay version smoke test failed: $LASTEXITCODE" }
$inspect = Join-Path $bin 'gst-inspect-1.0.exe'
foreach ($element in @('appsrc', 'h264parse', 'avdec_h264', 'avdec_aac', 'avdec_alac', 'videoconvert', 'decodebin', 'audioconvert', 'audioresample', 'd3d11videosink', 'autoaudiosink')) {
    Write-Host "Checking GStreamer element $element"
    & $inspect $element | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Missing or unloadable GStreamer element: $element" }
}
& (Join-Path $bin 'gst-launch-1.0.exe') -q videotestsrc num-buffers=3 '!' videoconvert '!' fakesink
if ($LASTEXITCODE -ne 0) { throw 'GStreamer video pipeline smoke test failed' }
Write-Host 'Portable engine and plugin smoke tests passed. A real iPhone is required to test AirPlay.'

