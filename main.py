# -*- coding: utf-8 -*-
"""Punto de entrada para Android (Buildozer siempre arranca main.py).

En el móvil se usa la versión 2D (juego.py, pygame): Ursina/Panda3D (juego3d.py)
no funciona en Android. En PC puedes ejecutar cualquiera de las dos:
    python juego.py      -> versión 2D
    python juego3d.py    -> versión 3D
"""
from juego import main

main()
