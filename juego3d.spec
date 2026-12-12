# -*- mode: python ; coding: utf-8 -*-
# Receta de PyInstaller para el .exe de Rogue Tower 3D (juego3d.py).
# Uso:  python compilar.py   (o:  pyinstaller juego3d.spec --noconfirm)
#
# Ursina y Panda3D cargan modelos, fuentes, shaders y el motor gráfico
# (libpandagl) en tiempo de ejecución, así que hay que meter sus datos enteros.
from PyInstaller.utils.hooks import collect_all

datas = [('menu.png', '.')]
binaries = []
hiddenimports = ['pygame']
for paquete in ('ursina', 'panda3d', 'direct', 'panda3d_gltf', 'panda3d_simplepbr'):
    try:
        d, b, h = collect_all(paquete)
    except Exception:
        continue
    datas += d
    binaries += b
    hiddenimports += h

a = Analysis(
    ['juego3d.py'],
    pathex=[],
    binaries=binaries,
    datas=datas,
    hiddenimports=hiddenimports,
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[],
    noarchive=False,
    optimize=0,
)
pyz = PYZ(a.pure)

exe = EXE(
    pyz,
    a.scripts,
    a.binaries,
    a.datas,
    [],
    name='RogueTower3D',
    debug=False,
    bootloader_ignore_signals=False,
    strip=False,
    upx=False,
    upx_exclude=[],
    runtime_tmpdir=None,
    console=False,
    disable_windowed_traceback=False,
    argv_emulation=False,
    target_arch=None,
    codesign_identity=None,
    entitlements_file=None,
)
