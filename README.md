# Rogue Tower 3D: Master Edition

Tower defense en 3D hecho en Python con [Ursina](https://www.ursinaengine.org/) (Panda3D).
Funciona en PC (Windows, Linux y macOS).

## Jugar

```bash
pip install -r requirements.txt
python juego3d.py
```

Controles: WASD mueve la cámara, clic derecho la rota e inclina, la rueda hace zoom
(Q/E también rotan, R/F zoom), ESPACIO pausa y ESC vuelve al menú.

Modos: campaña de 5 niveles, modo infinito y árbol de habilidades con el oro ganado.
El progreso se guarda solo (en Windows, en `%APPDATA%\RogueTower`).

## Versión Unity

En la carpeta [`unity/`](unity/) está el mismo juego rehecho en Unity (C#). Cómo abrirlo y qué
cambia: [unity/README.md](unity/README.md).

## Crear el .exe

```bash
python compilar.py
```

O doble clic en `compilar.bat`. Sale `dist/RogueTower3D.exe`, un solo archivo que se puede
pasar a otros PCs sin instalar Python. La receta está en `juego3d.spec`.

## Archivos

| Archivo | Qué es |
|---------|--------|
| `juego3d.py` | El juego (pantallas, partida, cámara, torres, enemigos) |
| `nucleo.py` | Datos y reglas: torres, enemigos, mejoras, sonidos, caminos |
| `niveles.py` | Mapas, paletas y oleadas de los niveles 1 a 4 |
| `visual3d.py` | Iluminación y shader propios |
| `guardado.py` | Guardado del progreso en JSON |
| `menu.png` | Fondo del menú principal |
| `compilar.py`, `compilar.bat`, `juego3d.spec` | Creación del .exe con PyInstaller |

## Prueba automática

`python juego3d.py --smoke` arranca una partida sola, coloca torres, saca dos capturas
(`smoke_1.png`, `smoke_2.png`) y se cierra.
