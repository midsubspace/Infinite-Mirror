# Infinite Mirror

**v0.1.1 • Build 5 — experimental Windows x64 AirPlay receiver**

Mirror your iPhone or iPad screen to a Windows 10/11 computer over your local network, without an iOS app, account, subscription, or cloud service.

Infinite Mirror is an original WPF application that launches the open-source [UxPlay](https://github.com/FDH2/UxPlay) receiver and its GStreamer playback runtime. This early version is a proof of concept: the control window and the native video playback window are separate. iPhone compatibility, discovery, audio, orientation and end-to-end latency require real-device testing.

## Download / run

1. Open [GitHub Releases](https://github.com/midsubspace/Infinite-Mirror/releases/latest).
2. Download **Infinite-Mirror-Setup-x64.exe** and run it. No extraction or separate runtime installation is needed.
3. Follow the installer prompts to install or upgrade Infinite Mirror.
4. Choose a device name (default **Infinite Mirror**) and click **Start receiver**.
5. If Windows Firewall requests access for uxplay.exe, allow it on your trusted Private network only. Do not disable the firewall.
6. On your iPhone, join the same local network, open Control Center > Screen Mirroring and choose your receiver.
7. Enter the four-digit PIN shown in the control window if prompted.
8. Use Stop Mirroring on the iPhone, or Stop in Infinite Mirror, to disconnect. Closing the app also stops its receiver.

The app is unsigned. The runtime is bundled; no separate MSYS2, Bonjour, .NET or GStreamer installation should be required on supported Windows versions. Windows 10 should be on a current supported/serviced build. This is not an Apple product or certified AirPlay receiver.

## Features

- Start / stop the local receiver and set its advertised device name.
- Session-generated PIN for first-time pairing. Previously trusted clients may reconnect without a new PIN.
- Video and optional audio through GStreamer, resizable native playback window and orientation handling delegated to UxPlay.
- Direct3D 11 renderer (default) or automatic fallback; optional software H.264 decoding.
- Receiver process status, bounded live diagnostics, copy / clear logs.
- Settings stored in `%LOCALAPPDATA%\InfiniteMirror\settings.json`. PINs and diagnostic logs are not intentionally written to disk.
- Standalone Windows x64 installer with self-contained .NET 8 and receiver dependencies.
- Branded application and installer icons, dark theme, and in-app changelog.
- Check for updates manually or at launch, with optional release notes and checksum verification before launching an installer. See [CHANGELOG.md](CHANGELOG.md).

## Troubleshooting

- **Not discoverable:** PC and iPhone must share a LAN; wired PC connections are fine on the same LAN. Avoid guest/client-isolated Wi-Fi and VPN separation. Ensure your trusted network's Windows Firewall allows the bundled receiver; mDNS uses UDP 5353. This build uses the experimental internal mDNS implementation from UxPlay 1.74, so discovery also needs real-network testing.
- **Connects, but black screen:** Stop, enable software video decoding, restart, and retry. Try Automatic fallback if Direct3D 11 fails.
- **No audio:** check Play iPhone audio, iPhone volume/media routing and Windows audio output.
- **Fullscreen:** focus the Direct3D playback window and try Alt+Enter (supported by the native sink). Window controls depend on the GStreamer sink.
- **No protected video:** DRM-protected apps may deliberately return a black screen; no DRM bypass is provided.
- **Log:** use Copy log after reviewing it. Device names, connection details, identifiers and PIN messages may be present; redact these before posting publicly.

No administrator privilege is normally required to launch. Firewall changes may require permission. The receiver is intended only for a trusted local network; do not expose it to the internet.

## Build from source

The workflow uses a Windows 2022 x64 runner, .NET 8, and MSYS2 UCRT64. Install the same packages listed in `.github/workflows/windows-build.yml`.

In an MSYS2 UCRT64 shell from the repository root:

```bash
bash scripts/build-receiver.sh
```

In Windows PowerShell from the repository root:

```powershell
dotnet publish src/InfiniteMirror/InfiniteMirror.csproj -c Release -r win-x64 --self-contained true -o dist/InfiniteMirror
Copy-Item README.md,CHANGELOG.md,LICENSE,THIRD_PARTY.md -Destination dist/InfiniteMirror
$env:RUNNER_TEMP = $env:TEMP
./scripts/smoke-test.ps1 -Package dist/InfiniteMirror
```

The workflow uploads the entire `dist/InfiniteMirror` folder. It checks the actual staged receiver and essential codecs/plugins outside the MSYS2 PATH; it cannot certify real iPhone streaming.

## Roadmap

- **0.1:** prototype; reliable connection, video and audio verification.
- **0.2:** embedded video within a single polished Windows window, connection-state refinements.
- **0.3:** fullscreen, always-on-top, aspect ratio and window controls.
- **0.4:** screenshots and screen recording with explicit user controls.
- **0.5:** advanced pairing, device management and connection recovery.
- **0.6:** quality, frame rate, latency and launch settings.
- **1.0:** tested stable release and installer.

Not planned in the first build: remote iPhone input, USB mirroring, DRM bypass or multiple simultaneous devices. See [THIRD_PARTY.md](THIRD_PARTY.md) for engine and dependency details.

GPL-3.0-or-later for Infinite Mirror's original source. Third-party components retain their own licenses.

