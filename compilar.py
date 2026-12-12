#!/usr/bin/env python3
"""
Crea el ejecutable de Rogue Tower 3D (juego3d.py) con PyInstaller.

Uso:  python compilar.py
Resultado: dist/RogueTower3D.exe en Windows (dist/RogueTower3D en Linux/macOS).
Un solo archivo que se puede pasar a otros PCs sin instalar Python.
"""
import subprocess
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parent


def asegurar(modulo, paquete):
    """Instala el paquete con pip si no se puede importar el módulo."""
    try:
        __import__(modulo)
    except ImportError:
        print(f"Instalando {paquete}...")
        subprocess.check_call([sys.executable, "-m", "pip", "install", paquete])


def main():
    asegurar("ursina", "ursina")
    asegurar("pygame", "pygame")
    asegurar("PyInstaller", "pyinstaller")

    print("\nCompilando Rogue Tower 3D (tarda 1-3 minutos)...")
    try:
        subprocess.run([sys.executable, "-m", "PyInstaller", "juego3d.spec",
                        "--noconfirm", "--clean"], cwd=RAIZ, check=True)
    except subprocess.CalledProcessError as e:
        print(f"Error en la compilación: {e}")
        return 1

    nombre = "RogueTower3D.exe" if sys.platform.startswith("win") else "RogueTower3D"
    exe = RAIZ / "dist" / nombre
    if not exe.exists():
        print("El ejecutable no se generó correctamente.")
        return 1
    print(f"\nListo: {exe}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
