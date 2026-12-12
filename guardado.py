# -*- coding: utf-8 -*-
"""
Guardado del progreso del jugador (oro global, niveles y árbol de habilidades).

El progreso se guarda en un JSON en la carpeta de datos del usuario:
  - Android:  carpeta privada de la app (ANDROID_PRIVATE)
  - Windows:  %APPDATA%/RogueTower
  - Linux:    ~/.local/share/RogueTower  (o $XDG_DATA_HOME/RogueTower)
  - macOS:    ~/Library/Application Support/RogueTower
"""
import json
import os
import sys


def _carpeta_datos():
    if os.environ.get("ANDROID_PRIVATE"):
        return os.environ["ANDROID_PRIVATE"]
    if sys.platform.startswith("win"):
        base = os.environ.get("APPDATA") or os.path.expanduser("~")
    elif sys.platform == "darwin":
        base = os.path.expanduser("~/Library/Application Support")
    else:
        base = os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share")
    return os.path.join(base, "RogueTower")


def _ruta(nombre):
    return os.path.join(_carpeta_datos(), f"{nombre}.json")


def _mezclar(destino, origen):
    """Copia en `destino` solo las claves conocidas con valores enteros válidos.
    Así un guardado antiguo o corrupto nunca rompe el juego."""
    for clave, valor in destino.items():
        if clave not in origen:
            continue
        if isinstance(valor, dict) and isinstance(origen[clave], dict):
            _mezclar(valor, origen[clave])
        elif isinstance(valor, int) and isinstance(origen[clave], int) and origen[clave] >= 0:
            destino[clave] = origen[clave]


def cargar(perfil, nombre):
    """Rellena `perfil` (dict) con lo guardado en `nombre`.json, si existe."""
    try:
        with open(_ruta(nombre), encoding="utf-8") as f:
            datos = json.load(f)
        if isinstance(datos, dict):
            _mezclar(perfil, datos)
    except (OSError, ValueError):
        pass  # sin guardado (primera partida) o archivo dañado: se empieza de cero


def guardar(perfil, nombre):
    """Escribe `perfil` en `nombre`.json de forma atómica (no se corrompe si se cierra a medias)."""
    ruta = _ruta(nombre)
    try:
        os.makedirs(os.path.dirname(ruta), exist_ok=True)
        tmp = ruta + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(perfil, f, ensure_ascii=False, indent=2)
        os.replace(tmp, ruta)
    except OSError as e:
        print(f"[guardado] No se pudo guardar el progreso: {e}", file=sys.stderr)
