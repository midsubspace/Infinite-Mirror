# Third-party software and source

Infinite Mirror runs UxPlay as a separate native process. It does not bundle Apple's proprietary Bonjour SDK or implement any DRM bypass.

- **UxPlay** — GPL-3.0; upstream https://github.com/FDH2/UxPlay, revision [026f9ba0a59d41002958e32f594c50d4be12c687](https://github.com/FDH2/UxPlay/commit/026f9ba0a59d41002958e32f594c50d4be12c687). Build configuration uses the experimental internal mDNS implementation. The one source change flushes each console log line to the WPF log pipe. The build includes a source tarball containing that exact modified revision, its license, and patch in `third-party/`.
- **GStreamer and plugins** — https://gstreamer.freedesktop.org/ and https://gitlab.freedesktop.org/gstreamer/gstreamer; plugin licenses vary. Built MSYS2 packages include base/good/bad and libav plus related runtime DLLs. FFmpeg/libav source: https://ffmpeg.org/.
- **MSYS2 UCRT64 dependencies** — https://packages.msys2.org/; build recipes and patches at https://github.com/msys2/MINGW-packages. The artifact records exact installed versions, DLL-owning package names, and available license notices under `third-party/`. Each package page links upstream source and MSYS2 build instructions; use the recorded version to identify the corresponding source. MSYS2 package/source archives: https://repo.msys2.org/mingw/.
- **.NET 8 / WPF** — https://github.com/dotnet/runtime and https://github.com/dotnet/wpf. The self-contained .NET runtime retains its license and third-party notices, distributed in the publish output where provided.

All components retain their respective copyrights and licenses. The repository contains build/packaging scripts and the front-end source. This CI artifact is for prototype testing; before publishing a general release, audit the complete runtime dependency license inventory, preserve references to matching source versions and make all legally required corresponding source available alongside the released binaries.

