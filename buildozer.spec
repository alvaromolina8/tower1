[app]
title = Rogue Tower
package.name = roguetowr
package.domain = org.roguetowr

# Buildozer arranca main.py, que lanza la versión 2D (juego.py).
# La versión 3D (Ursina/Panda3D) no funciona en Android y se excluye del APK.
source.dir = .
source.include_exts = py,png
source.exclude_dirs = .venv,venv,build,dist,bin,__pycache__,.buildozer,.git
source.exclude_patterns = juego3d.py,juego_backup.py,compilar.py,smoke_*.png

version = 1.0

# pygame funciona en Android con el bootstrap sdl2 (no hace falta kivy)
requirements = python3,pygame
p4a.bootstrap = sdl2

# El juego está diseñado en horizontal (1280x720)
orientation = landscape
fullscreen = 1

android.api = 33
android.minapi = 21
android.archs = arm64-v8a, armeabi-v7a
android.accept_sdk_license = True

[buildozer]
log_level = 2
warn_on_root = 1
