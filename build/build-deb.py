"""
Builds a Debian package (.deb) of Light Video Downloader for Ubuntu, Linux Mint, Debian and their derivatives.

    python -I build/build-deb.py                 # amd64 (x86-64)
    python -I build/build-deb.py --arch arm64    # 64-bit ARM
    python -I build/build-deb.py --skip-tests

Runs on Windows or Linux: it needs the .NET 10 SDK and Python 3.9+, not dpkg. It publishes a self-contained build
(no .NET install needed on the target) and writes the .deb itself (an `ar` archive holding control.tar.gz and
data.tar.gz), with every file owned by root and Unix permissions set explicitly, so it comes out the same on Windows.

Installed layout:
    /opt/light-video-downloader/                         the app
    /usr/bin/light-video-downloader                      symlink to the app
    /usr/share/applications/light-video-downloader.desktop
    /usr/share/icons/hicolor/<n>x<n>/apps/light-video-downloader.png  (+ scalable SVG)
    /usr/share/doc/light-video-downloader/copyright

Like the GitHub builds, the app fetches yt-dlp and Deno into ~/.local/share/LightVideoDownloader/tools on first run
and keeps yt-dlp current itself (distribution yt-dlp packages are usually too old for the sites). FFmpeg comes from
the system package (Recommends: ffmpeg), which the app prefers on Linux; without it the app downloads one.
Output: artifacts/deb/light-video-downloader_<version>_<arch>.deb
"""
import argparse
import gzip
import hashlib
import io
import os
import re
import shutil
import subprocess
import sys
import tarfile
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.join(ROOT, "src", "LightVideoDownloader", "LightVideoDownloader.csproj")
PKG = "light-video-downloader"
APP_DIR = f"opt/{PKG}"
EXE = "LightVideoDownloader"

ARCHES = {"amd64": "linux-x64", "arm64": "linux-arm64"}

# Self-contained .NET still needs these system libraries; Avalonia needs X11 and fontconfig (it runs under
# XWayland on Wayland desktops). No libicu: the build uses invariant globalization (the UI is English-only and
# all parsing is culture-invariant), because libicu's package name changes with every release (libicu74 in
# Ubuntu 24.04, libicu78 in 26.04) and a fixed list would make the package uninstallable on the next one.
# libssl3t64 is Ubuntu 24.04+ / Debian 13, libssl3 Ubuntu 22.04 / Debian 12 / Mint 21.
DEPENDS = [
    "libc6 (>= 2.27)",
    "libgcc-s1 | libgcc1",
    "libstdc++6",
    "zlib1g",
    "libssl3t64 | libssl3 | libssl1.1",
    "ca-certificates",
    "libfontconfig1",
    "libx11-6",
    "libice6",
    "libsm6",
    "xz-utils",
]
RECOMMENDS = ["ffmpeg"]

DESKTOP = """[Desktop Entry]
Type=Application
Name=Light Video Downloader
GenericName=Video Downloader
Comment=Download videos, audio and playlists in the format you choose
Exec=light-video-downloader
Icon=light-video-downloader
Terminal=false
Categories=AudioVideo;Video;Network;
Keywords=video;audio;download;downloader;mp3;mp4;playlist;yt-dlp;
StartupWMClass=LightVideoDownloader
"""

COPYRIGHT = """Format: https://www.debian.org/doc/packaging-manuals/copyright-format/1.0/
Upstream-Name: Light Video Downloader
Upstream-Contact: https://github.com/lucasriechelmann/LightVideoDownloader/issues
Source: https://github.com/lucasriechelmann/LightVideoDownloader

Files: *
Copyright: 2026 Lucas Riechelmann Ramos
License: MIT

Comment: The package contains the self-contained .NET runtime (MIT), Avalonia (MIT), FluentAvalonia (MIT),
 CommunityToolkit.Mvvm (MIT), SkiaSharp (MIT) and HarfBuzzSharp (MIT). On first run the app downloads
 yt-dlp (Unlicense) and Deno (MIT) from their GitHub releases into the user's data folder.

License: MIT
"""


def run(cmd: list[str]) -> None:
    print("  >", " ".join(cmd))
    subprocess.run(cmd, check=True, cwd=ROOT)


def version() -> str:
    m = re.search(r"<Version>([^<]+)</Version>", open(PROJECT, encoding="utf-8-sig").read())
    if not m:
        sys.exit("No <Version> in the csproj")
    return m.group(1)


def publish(rid: str, out: str) -> None:
    if os.path.isdir(out):
        shutil.rmtree(out)
    run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", rid, "--self-contained", "true",
         "-p:PublishSingleFile=false", "-p:DebugType=none", "-p:GenerateDocumentationFile=false",
         "-p:InvariantGlobalization=true",
         "-o", out])


class Tar:
    """A gzip'd tar whose entries are root-owned with explicit modes, in a stable order."""

    def __init__(self) -> None:
        self.buf = io.BytesIO()
        self.gz = gzip.GzipFile(fileobj=self.buf, mode="wb", mtime=0, compresslevel=9)
        self.tar = tarfile.open(fileobj=self.gz, mode="w", format=tarfile.GNU_FORMAT)
        self.dirs: set[str] = set()
        self.mtime = int(time.time())

    def _info(self, name: str, kind: bytes, mode: int) -> tarfile.TarInfo:
        ti = tarfile.TarInfo("./" + name)
        ti.type, ti.mode, ti.uid, ti.gid, ti.uname, ti.gname, ti.mtime = kind, mode, 0, 0, "root", "root", self.mtime
        return ti

    def dir(self, name: str) -> None:
        name = name.strip("/")
        if not name or name in self.dirs:
            return
        self.dir(os.path.dirname(name))
        self.dirs.add(name)
        self.tar.addfile(self._info(name + "/", tarfile.DIRTYPE, 0o755))

    def file(self, name: str, data: bytes, mode: int = 0o644) -> None:
        self.dir(os.path.dirname(name))
        ti = self._info(name, tarfile.REGTYPE, mode)
        ti.size = len(data)
        self.tar.addfile(ti, io.BytesIO(data))

    def link(self, name: str, target: str) -> None:
        self.dir(os.path.dirname(name))
        ti = self._info(name, tarfile.SYMTYPE, 0o777)
        ti.linkname = target
        self.tar.addfile(ti)

    def close(self) -> bytes:
        self.tar.close()
        self.gz.close()
        return self.buf.getvalue()


def is_elf(data: bytes) -> bool:
    return data[:4] == b"\x7fELF"


def build_data(publish_dir: str) -> tuple[bytes, list[tuple[str, bytes]], int]:
    t = Tar()
    files: list[tuple[str, bytes]] = []

    def add(name: str, data: bytes, mode: int) -> None:
        t.file(name, data, mode)
        files.append((name, data))

    for dirpath, dirnames, filenames in os.walk(publish_dir):
        dirnames.sort()
        for fn in sorted(filenames):
            src = os.path.join(dirpath, fn)
            rel = os.path.relpath(src, publish_dir).replace(os.sep, "/")
            data = open(src, "rb").read()
            # The app itself and native libraries must be executable; .so files need it for some loaders.
            mode = 0o755 if rel == EXE or is_elf(data) else 0o644
            add(f"{APP_DIR}/{rel}", data, mode)

    t.link(f"usr/bin/{PKG}", f"/{APP_DIR}/{EXE}")
    add(f"usr/share/applications/{PKG}.desktop", DESKTOP.encode(), 0o644)
    icons = os.path.join(ROOT, "build", "linux", "icons")
    for fn in sorted(os.listdir(icons), key=lambda f: int(f.split(".")[0])):
        n = fn.split(".")[0]
        add(f"usr/share/icons/hicolor/{n}x{n}/apps/{PKG}.png", open(os.path.join(icons, fn), "rb").read(), 0o644)
    svg = os.path.join(ROOT, "src", "LightVideoDownloader", "Assets", "app-icon.svg")
    add(f"usr/share/icons/hicolor/scalable/apps/{PKG}.svg", open(svg, "rb").read(), 0o644)
    add(f"usr/share/doc/{PKG}/copyright", COPYRIGHT.encode(), 0o644)

    installed_kb = (sum(len(d) for _, d in files) + 1023) // 1024
    return t.close(), files, installed_kb


def build_control(ver: str, arch: str, files: list[tuple[str, bytes]], installed_kb: int) -> bytes:
    control = "\n".join([
        f"Package: {PKG}",
        f"Version: {ver}",
        f"Architecture: {arch}",
        "Maintainer: Lucas Riechelmann Ramos",
        f"Installed-Size: {installed_kb}",
        f"Depends: {', '.join(DEPENDS)}",
        f"Recommends: {', '.join(RECOMMENDS)}",
        "Section: video",
        "Priority: optional",
        "Homepage: https://lucasriechelmann.github.io/LightVideoDownloader/",
        "Description: download videos, audio and playlists in the format you choose",
        " Light Video Downloader saves online videos as MP4, MKV or WEBM up to the best",
        " available quality, or just the audio as MP3, M4A, OPUS, FLAC or WAV. Paste a",
        " playlist link to pick the entries you want. It shows each download's progress,",
        " speed and time left, and works with YouTube, Facebook, Instagram, TikTok, X and",
        " many other sites. No account, no ads, no telemetry.",
        "",
    ])
    md5 = "".join(f"{hashlib.md5(d).hexdigest()}  {n}\n" for n, d in files)
    t = Tar()
    t.file("control", control.encode(), 0o644)
    t.file("md5sums", md5.encode(), 0o644)
    return t.close()


def ar(members: list[tuple[str, bytes]]) -> bytes:
    out = b"!<arch>\n"
    for name, data in members:
        out += f"{name:<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(data):<10}`\n".encode()
        out += data + (b"\n" if len(data) % 2 else b"")
    return out


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", choices=sorted(ARCHES), default="amd64")
    ap.add_argument("--skip-tests", action="store_true")
    args = ap.parse_args()

    ver = version()
    if not args.skip_tests:
        run(["dotnet", "test", os.path.join(ROOT, "LightVideoDownloader.slnx")])
    publish_dir = os.path.join(ROOT, "artifacts", f"deb-publish-{args.arch}")
    publish(ARCHES[args.arch], publish_dir)
    if not os.path.isfile(os.path.join(publish_dir, EXE)):
        sys.exit(f"publish produced no {EXE}")

    data, files, installed_kb = build_data(publish_dir)
    control = build_control(ver, args.arch, files, installed_kb)
    deb = ar([("debian-binary", b"2.0\n"), ("control.tar.gz", control), ("data.tar.gz", data)])

    out_dir = os.path.join(ROOT, "artifacts", "deb")
    os.makedirs(out_dir, exist_ok=True)
    out = os.path.join(out_dir, f"{PKG}_{ver}_{args.arch}.deb")
    open(out, "wb").write(deb)
    print(f"wrote {out} ({len(deb) / 1048576:.1f} MB, installs {installed_kb / 1024:.0f} MB)")
    print(f"install:  sudo apt install ./{os.path.basename(out)}")


if __name__ == "__main__":
    main()
