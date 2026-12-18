"""Genera los recursos gráficos de Negocio+ (requiere Pillow).  Uso: python generar_logo.py"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

AZUL, AZUL_OSC, VERDE, AMARILLO, BLANCO = "#1257A8", "#0B3D78", "#1E9E5A", "#F9C22E", "#FFFFFF"
DIR = Path(__file__).parent
E = 4  # supermuestreo

# Coordenadas sobre un lienzo de 256: (x0, y0, x1, y1, radio, color)
FIGURAS = [
    (0, 0, 256, 256, 56, AZUL),
    (48, 146, 84, 208, 8, BLANCO),      # barras: el negocio que crece
    (98, 112, 134, 208, 8, BLANCO),
    (148, 130, 184, 208, 8, VERDE),
    (148, 64, 216, 88, 8, AMARILLO),    # signo +
    (170, 42, 194, 110, 8, AMARILLO),
]


def icono(lado):
    k = lado * E / 256
    img = Image.new("RGBA", (lado * E, lado * E), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for x0, y0, x1, y1, r, c in FIGURAS:
        d.rounded_rectangle((x0 * k, y0 * k, x1 * k - 1, y1 * k - 1), r * k, fill=c)
    return img.resize((lado, lado), Image.LANCZOS)


def logo(color_texto):
    alto = 256
    fuente = ImageFont.truetype("seguisb.ttf", 150 * E)
    mas = ImageFont.truetype("segoeuib.ttf", 165 * E)
    medir = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    ancho = medir.textlength("Negocio", fuente) / E
    total = int(alto + 44 + ancho + medir.textlength("+", mas) / E + 12)
    texto = Image.new("RGBA", (total * E, alto * E), (0, 0, 0, 0))
    d = ImageDraw.Draw(texto)
    x = (alto + 44) * E
    d.text((x, alto * E * 0.71), "Negocio", font=fuente, fill=color_texto, anchor="ls")
    d.text((x + ancho * E + 2 * E, alto * E * 0.71), "+", font=mas, fill=VERDE if color_texto == AZUL else AMARILLO, anchor="ls")
    img = texto.resize((total, alto), Image.LANCZOS)
    img.alpha_composite(icono(alto), (0, 0))
    return img


logo(AZUL).save(DIR / "logo.png")
logo(BLANCO).save(DIR / "logo_claro.png")
icono(256).save(DIR / "icono.png")
icono(256).save(DIR / "negocioplus.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
rects = "\n".join(f'  <rect x="{a}" y="{b}" width="{c - a}" height="{e - b}" rx="{r}" fill="{f}"/>' for a, b, c, e, r, f in FIGURAS)
(DIR / "icono.svg").write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" role="img" aria-label="Negocio+">\n{rects}\n</svg>\n', encoding="utf-8")
