"""
Renders every icon from one master drawing, so the app and the Store never disagree:
  src/LightVideoDownloader/Assets/app-icon.svg  (master)
    -> Assets/app-icon.png (256 px) and Assets/app-icon.ico (16-256 px PNG frames)
    -> build/store/Assets/*.png (Store logos at scale-100/200 and targetsize-16..256, plated and unplated)
    -> build/linux/icons/<size>.png (hicolor theme icons for the .deb, 16-512 px)

Needs Inkscape (renders the SVG). Run from the repo root:  python -I build/make-icons.py
"""
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MASTER = os.path.join(ROOT, "src", "LightVideoDownloader", "Assets", "app-icon.svg")
APP_ASSETS = os.path.join(ROOT, "src", "LightVideoDownloader", "Assets")
STORE_ASSETS = os.path.join(ROOT, "build", "store", "Assets")
LINUX_ICONS = os.path.join(ROOT, "build", "linux", "icons")

INKSCAPE_CANDIDATES = [
    shutil.which("inkscape"),
    r"C:\Program Files\Inkscape\bin\inkscape.exe",
]


def inkscape() -> str:
    for c in INKSCAPE_CANDIDATES:
        if c and os.path.exists(c):
            return c
    sys.exit("Inkscape not found. Install it (winget install Inkscape.Inkscape) or put it on PATH.")


def master_body() -> str:
    """The master's content without the outer <svg> element, to nest inside other canvases."""
    svg = open(MASTER, encoding="utf-8").read()
    return re.sub(r"^.*?<svg[^>]*>|</svg>\s*$", "", svg, flags=re.S)


def canvas(width: int, height: int, icon_size: float) -> str:
    """An SVG of width x height with the master icon (256 grid) centred at icon_size px."""
    x = (width - icon_size) / 2
    y = (height - icon_size) / 2
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" '
            f'viewBox="0 0 {width} {height}">'
            f'<svg x="{x}" y="{y}" width="{icon_size}" height="{icon_size}" viewBox="0 0 256 256">'
            f'{master_body()}</svg></svg>')


def render(svg_text: str, out: str, width: int, height: int) -> None:
    with tempfile.NamedTemporaryFile("w", suffix=".svg", delete=False, encoding="utf-8") as f:
        f.write(svg_text)
        tmp = f.name
    try:
        subprocess.run([inkscape(), tmp, "--export-type=png", f"--export-width={width}",
                        f"--export-height={height}", f"--export-filename={out}"],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    finally:
        os.remove(tmp)


def write_ico(pngs: list[tuple[int, bytes]], out: str) -> None:
    """ICO with PNG frames (supported since Windows Vista)."""
    header = struct.pack("<HHH", 0, 1, len(pngs))
    offset = 6 + 16 * len(pngs)
    entries, data = b"", b""
    for size, png in pngs:
        dim = 0 if size >= 256 else size  # 0 means 256
        entries += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(png), offset + len(data))
        data += png
    with open(out, "wb") as f:
        f.write(header + entries + data)


def main() -> None:
    os.makedirs(STORE_ASSETS, exist_ok=True)
    full = lambda n: canvas(n, n, n)  # the tile fills the square

    # App icon (.ico frames + a 256 px PNG for the README).
    frames = []
    with tempfile.TemporaryDirectory() as tmp:
        for n in (16, 20, 24, 32, 40, 48, 64, 128, 256):
            p = os.path.join(tmp, f"{n}.png")
            render(full(n), p, n, n)
            frames.append((n, open(p, "rb").read()))
    write_ico(frames, os.path.join(APP_ASSETS, "app-icon.ico"))
    open(os.path.join(APP_ASSETS, "app-icon.png"), "wb").write(dict(frames)[256])

    # Store logos. Tiles keep some breathing room; small taskbar/list sizes use the full square.
    store = os.path.join(STORE_ASSETS, "{}.png")
    for scale in (100, 200):
        k = scale / 100
        render(full(int(50 * k)), store.format(f"StoreLogo.scale-{scale}"), int(50 * k), int(50 * k))
        render(full(int(44 * k)), store.format(f"Square44x44Logo.scale-{scale}"), int(44 * k), int(44 * k))
        render(canvas(int(150 * k), int(150 * k), 100 * k), store.format(f"Square150x150Logo.scale-{scale}"),
               int(150 * k), int(150 * k))
        render(canvas(int(310 * k), int(150 * k), 100 * k), store.format(f"Wide310x150Logo.scale-{scale}"),
               int(310 * k), int(150 * k))
    for n in (16, 24, 32, 48, 256):
        for suffix in ("", "_altform-unplated"):
            render(full(n), store.format(f"Square44x44Logo.targetsize-{n}{suffix}"), n, n)

    # Linux hicolor icons for the .deb.
    os.makedirs(LINUX_ICONS, exist_ok=True)
    for n in (16, 24, 32, 48, 64, 128, 256, 512):
        render(full(n), os.path.join(LINUX_ICONS, f"{n}.png"), n, n)

    print(f"wrote {APP_ASSETS}\\app-icon.ico, app-icon.png and {len(os.listdir(STORE_ASSETS))} Store logos")


if __name__ == "__main__":
    main()
