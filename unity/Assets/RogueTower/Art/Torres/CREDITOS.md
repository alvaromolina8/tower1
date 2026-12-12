# Créditos del arte de torres y castillo

Los modelos de `Resources/ArteTorres/` (`*.bytes` y `paleta.png`) los genera el script
`unity/Blender/arte_torres.py` con Blender. Mezclan dos fuentes:

| Origen | Qué se usa | Licencia |
|--------|-----------|----------|
| **KayKit Medieval Hexagon Pack 1.0**, de Kay Lousberg ([kaylousberg.com](https://www.kaylousberg.com), [GitHub](https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0)) | Castillo, murallas, torres de piedra, mina, pozo, casa, iglesia, banderas, barriles, cajas, sacos y la paleta de colores `hexagons_medieval.png` (recoloreada en parte: piedra helada, basalto, musgo, tejados morados) | CC0 1.0 (dominio público), ver `LICENSE_KayKit.txt` |
| Modelado propio por script (`arte_torres.py` / `kit.py`) | Cañón con cureña, arquero, cristales de hielo y de maná, caldero de veneno, brasero y llamas, orbe arcano, monedas y cofre | Hecho para este proyecto |

El crédito a Kay Lousberg no es obligatorio con CC0, pero se agradece.

## Regenerar los modelos

```
pip install bpy
git clone https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0 kaykit-hex
python unity/Blender/arte_torres.py --kaykit kaykit-hex [--render carpeta_previas]
```
