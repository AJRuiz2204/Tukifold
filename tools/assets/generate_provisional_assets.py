"""Genera los logos PROVISIONALES de Tukifold (Store/MSIX) y Tukifold.ico.

Diseno: cuadrado redondeado gris azulado con una cuadricula 2x2 de celdas claras. Se dibuja a 4x y se reduce
con LANCZOS para bordes limpios. Reemplazar por arte final antes de publicar (ver src/Tukifold.Package/Images/README.md).

Uso (desde la raiz del repo):  python3 tools/assets/generate_provisional_assets.py
Requiere: pip install pillow
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
IMAGES = ROOT / "src" / "Tukifold.Package" / "Images"
APP_ASSETS = ROOT / "src" / "Tukifold.App" / "Assets"

PLATE = (0x44, 0x54, 0x6A, 255)   # gris azulado neutro
CELL = (0xE8, 0xED, 0xF3, 255)    # celdas claras
SS = 4                            # factor de supermuestreo

SCALES = {100: 1.0, 125: 1.25, 150: 1.5, 200: 2.0, 400: 4.0}


def draw_mark(size: int, *, full_bleed: bool = False) -> Image.Image:
    """Cuadrado redondeado con cuadricula 2x2 en un lienzo cuadrado transparente."""
    s = size * SS
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    margin = 0 if full_bleed else round(s * 0.04)
    plate = (margin, margin, s - margin - 1, s - margin - 1)
    plate_w = plate[2] - plate[0]
    d.rounded_rectangle(plate, radius=round(plate_w * 0.22), fill=PLATE)
    pad = plate_w * 0.20
    gap = plate_w * 0.08
    cell = (plate_w - 2 * pad - gap) / 2
    for row in range(2):
        for col in range(2):
            x0 = plate[0] + pad + col * (cell + gap)
            y0 = plate[1] + pad + row * (cell + gap)
            d.rounded_rectangle((x0, y0, x0 + cell, y0 + cell), radius=cell * 0.22, fill=CELL)
    return img.resize((size, size), Image.LANCZOS)


def draw_wide(width: int, height: int) -> Image.Image:
    """Mosaico ancho: fondo liso del color de la placa con la marca centrada."""
    img = Image.new("RGBA", (width, height), PLATE)
    mark = draw_mark(round(height * 0.62), full_bleed=True)
    # Sobre fondo de placa, la marca se ve solo por sus celdas claras; se compone centrada.
    img.alpha_composite(mark, ((width - mark.width) // 2, (height - mark.height) // 2))
    return img


def save(img: Image.Image, name: str) -> None:
    IMAGES.mkdir(parents=True, exist_ok=True)
    img.save(IMAGES / name, optimize=True)


def px(size: float) -> int:
    # Half up, as the packaging tools check (StoreLogo at 125 % is 62.5 -> 63); Python's round() gives 62.
    return int(size + 0.5)


def main() -> None:
    for pct, k in SCALES.items():
        save(draw_mark(px(44 * k)), f"Square44x44Logo.scale-{pct}.png")
        save(draw_mark(px(150 * k)), f"Square150x150Logo.scale-{pct}.png")
        save(draw_wide(px(310 * k), px(150 * k)), f"Wide310x150Logo.scale-{pct}.png")
        save(draw_mark(px(50 * k)), f"StoreLogo.scale-{pct}.png")

    for size in (16, 24, 32, 48, 256):
        save(draw_mark(size), f"Square44x44Logo.targetsize-{size}.png")
        # Sin placa del sistema detras: la marca ocupa todo el lienzo.
        save(draw_mark(size, full_bleed=True), f"Square44x44Logo.targetsize-{size}_altform-unplated.png")

    APP_ASSETS.mkdir(parents=True, exist_ok=True)
    sizes = [16, 24, 32, 48, 64, 128, 256]
    base = draw_mark(256, full_bleed=True)
    base.save(APP_ASSETS / "Tukifold.ico", format="ICO", sizes=[(n, n) for n in sizes])


if __name__ == "__main__":
    main()
