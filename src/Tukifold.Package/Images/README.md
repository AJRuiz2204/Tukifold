# Logos provisionales

**Estos logos son provisionales.** Son un cuadrado redondeado gris azulado con una cuadrícula 2×2 de celdas claras, generados con código; no son arte final y no deben publicarse en la Store como identidad de marca definitiva.

Se generan con `tools/assets/generate_provisional_assets.py` (Python + Pillow), que también escribe `src/Tukifold.App/Assets/Tukifold.ico`:

```
pip install pillow
python3 tools/assets/generate_provisional_assets.py
```

Archivos y qué usa cada uno (el manifest declara el nombre base, p. ej. `Images\Square44x44Logo.png`; Windows elige la variante por escala o tamaño):

| Archivo | Uso | Tamaños |
| --- | --- | --- |
| `Square44x44Logo.scale-{100,125,150,200,400}.png` | Lista de apps, barra de tareas | 44, 55, 66, 88, 176 |
| `Square44x44Logo.targetsize-{16,24,32,48,256}.png` y `_altform-unplated` | Barra de tareas, Alt+Tab, resultados de búsqueda | 16–256 |
| `Square150x150Logo.scale-*.png` | Mosaico mediano | 150–600 |
| `Wide310x150Logo.scale-*.png` | Mosaico ancho | 310×150–1240×600 |
| `StoreLogo.scale-*.png` | Logo de las propiedades del paquete | 50–200 |

No hay `SplashScreen`: las apps de escritorio empaquetadas (`runFullTrust`) no lo usan.

Para sustituirlos por arte final, reemplaza los PNG manteniendo nombres y tamaños (o actualiza el script) y vuelve a generar `Tukifold.ico` desde el mismo diseño. Conviene también un ícono de 1080×1080 para la ficha de la Store (se sube en Partner Center, no va en el paquete).
