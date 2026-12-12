# Arma las 10 torres y el castillo de Rogue Tower con el pack KayKit Medieval Hexagon (CC0) y piezas
# propias modeladas aquí por script (cañón, arquero, cristales, caldero, brasero...), y lo exporta para Unity.
#
#   pip install bpy                     (Blender 5.x como módulo de Python)
#   git clone https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0 kaykit-hex
#   python arte_torres.py --kaykit kaykit-hex             -> Assets/RogueTower/Art/Torres/Resources/ArteTorres/
#   python arte_torres.py --kaykit kaykit-hex --render D  -> además una imagen de cada modelo en D
#                         [--nivel N] (en la imagen, solo las mejoras hasta el nivel N)  [--solo canon,hielo]
#
# Sale un .bytes por modelo (lo lee ModeloArte.cs) y paleta.png, la única textura que usan todos.
# Nodos con nombre que anima Unity (Torre.cs / ArteTorres.cs):
#   Cabeza  gira hacia el enemigo        Canon   retrocede al disparar     Boca     sale el disparo
#   Giro    gira sin parar               Flota   sube, baja y gira         Bandera  ondea
#   Llama   parpadea                     Burbuja sube y se deshace         Nivel2 / Nivel3  aparecen al mejorar
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import numpy as np  # noqa: E402

import kit  # noqa: E402
from kit import (ATLAS, Nodo, a_escena, caja, cilindro, cono, esfera, exportar,  # noqa: E402
                 importar, mat, prisma, toro, torno, viga)

AQUI = os.path.dirname(os.path.abspath(__file__))
SALIDA = os.path.normpath(os.path.join(AQUI, "..", "Assets", "RogueTower", "Art", "Torres", "Resources", "ArteTorres"))
KK = None  # carpeta Assets/gltf del pack (se fija en main)

# Escala de las torres: el hexágono de KayKit mide 0.93 x 1.11 y la celda del juego 1 x 1
ESC_TORRE = 0.8

# ---------------------------------------------------------------- paleta de las piezas propias
MADERA = mat("madera", (163, 98, 74))
MADERA_C = mat("madera_c", (186, 120, 88))
MADERA_O = mat("madera_o", (122, 68, 52))
HIERRO = mat("hierro", (70, 76, 82), "M")
HIERRO_O = mat("hierro_o", (46, 50, 55), "M")
BRONCE = mat("bronce", (196, 140, 70), "M")
ORO = mat("oro", (250, 200, 80), "M")
PIEDRA = mat("piedra", (120, 130, 136))
TELA_ROJA = mat("tela_roja", (200, 50, 60))
TELA_VERDE = mat("tela_verde", (70, 150, 70))
VERDE_OSC = mat("verde_osc", (46, 100, 50))
PIEL = mat("piel", (240, 196, 160))
CUERDA = mat("cuerda", (222, 200, 160))
NIEVE = mat("nieve", (236, 244, 252))
HIELO = mat("hielo", (150, 214, 255), "S")
HIELO_C = mat("hielo_c", (205, 238, 255), "S")
HIELO_B = mat("hielo_brillo", (150, 225, 255), "E")
VENENO_B = mat("veneno_brillo", (120, 255, 90), "E")
VENENO_C = mat("veneno_claro", (180, 255, 140), "E")
MUSGO = mat("musgo", (88, 140, 64))
LAVA = mat("lava", (255, 120, 30), "E")
LLAMA1 = mat("llama1", (255, 96, 24), "E")
LLAMA2 = mat("llama2", (255, 160, 40), "E")
LLAMA3 = mat("llama3", (255, 236, 150), "E")
BASALTO = mat("basalto", (52, 46, 50), "M")
ARCANO = mat("arcano", (225, 130, 255), "E")
ARCANO_C = mat("arcano_c", (255, 205, 255), "E")
MANA = mat("mana", (120, 210, 255), "E")
MANA_C = mat("mana_c", (200, 240, 255), "E")


# ---------------------------------------------------------------- recoloreado de la paleta KayKit
def _hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = a.max(-1), a.min(-1)
    d = mx - mn
    m = d > 1e-6
    dd = np.where(m, d, 1)
    rc, gc, bc = (mx - r) / dd, (mx - g) / dd, (mx - b) / dd
    h = np.where(r == mx, bc - gc, np.where(g == mx, 2 + rc - bc, 4 + gc - rc))
    h = np.where(m, (h / 6) % 1, 0)
    s = np.where(mx > 1e-6, d / np.where(mx > 1e-6, mx, 1), 0)
    return h, s, mx


def _rgb(h, s, v):
    i = np.floor(h * 6).astype(int) % 6
    f = h * 6 - np.floor(h * 6)
    p, q, t = v * (1 - s), v * (1 - s * f), v * (1 - s * (1 - f))
    sel = [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]
    out = np.zeros(h.shape + (3,), dtype=np.float32)
    for k, (a, b, c) in enumerate(sel):
        mk = i == k
        out[mk, 0], out[mk, 1], out[mk, 2] = a[mk], b[mk], c[mk]
    return out


def a_tono(tono, sat=1.0, val=1.0):
    def fn(a):
        h, s, v = _hsv(a)
        return _rgb(np.full_like(h, tono), np.clip(s * sat, 0, 1), np.clip(v * val, 0, 1))
    return fn


def mezcla(rgb, t, brillo=1.0):
    c = np.array(rgb, dtype=np.float32) / 255

    def fn(a):
        return (a * (1 - t) + c * t) * brillo
    return fn


def AZUL(h, s, v):
    return 0.5 < h < 0.7 and s > 0.4


def PIEDRA_KK(h, s, v):
    return s < 0.25 and 0.25 < v < 0.85


def VENTANA(h, s, v):
    return v < 0.2


RE_MORADO = [(AZUL, "morado", a_tono(0.79, 0.9, 1.0))]
RE_HIELO = [(PIEDRA_KK, "piedra_hielo", mezcla((200, 230, 255), 0.45, 1.12)), (AZUL, "azul_hielo", a_tono(0.55, 0.55, 1.15))]
RE_MUSGO = [(PIEDRA_KK, "piedra_musgo", mezcla((110, 140, 90), 0.3, 0.95))]
RE_BASALTO = [(PIEDRA_KK, "basalto", mezcla((70, 52, 50), 0.55, 0.62))]


def kk(ruta):
    return os.path.join(KK, ruta)


def nueva(nombre):
    return Nodo(nombre)


def bandera_kk(padre, color, pos, giro=0.0, escala=1.0):
    """Bandera de KayKit en un nodo 'Bandera' que ondea."""
    b = padre.hijo("Bandera", pivote=pos)
    importar(b, kk("decoration/props/flag_%s.gltf" % color), loc=pos, giro=giro, escala=escala)
    return b


def unir(destino, origen):
    """Copia la geometría de un nodo suelto (sin hijos) dentro de otro."""
    off = len(destino.verts)
    destino.verts += origen.verts
    destino.caras += [([i + off for i in c[0]], c[1], c[2]) for c in origen.caras]
    destino.tris += origen.tris


# ---------------------------------------------------------------- piezas propias
def canon_giratorio(raiz, z0):
    """Plataforma giratoria con cureña y cañón (el cañón apunta a -Y)."""
    cab = raiz.hijo("Cabeza", pivote=(0, 0, z0))
    dz = z0 - 0.83
    cilindro(cab, 0.3, 0.04, (0, 0, 0.82 + dz), MADERA_O, lados=18, bisel=0.008, suave=False)
    toro(cab, 0.3, 0.012, (0, 0, 0.84 + dz), HIERRO, seg=24, anillo=6)
    for sx in (-1, 1):
        prisma(cab, [(-0.16, 0), (0.12, 0), (0.08, 0.13), (-0.06, 0.2), (-0.16, 0.12)], 0.04,
               (sx * 0.1 - 0.02, 0, 0.86 + dz), MADERA, rot=(90, 0, -90), bisel=0.006)
        x = sx * 0.165
        for y in (-0.08, 0.1):
            cilindro(cab, 0.075, 0.03, (x - 0.015 * sx, y, 0.93 + dz), MADERA_C, lados=14, rot=(0, 90, 0), suave=False)
            toro(cab, 0.075, 0.01, (x, y, 0.93 + dz), HIERRO, rot=(0, 90, 0), seg=18, anillo=5)
            cilindro(cab, 0.022, 0.05, (x - 0.025 * sx, y, 0.93 + dz), HIERRO, lados=8, rot=(0, 90, 0))
    viga(cab, (-0.19, -0.08, 0.93 + dz), (0.19, -0.08, 0.93 + dz), 0.014, HIERRO_O)
    viga(cab, (-0.19, 0.1, 0.93 + dz), (0.19, 0.1, 0.93 + dz), 0.014, HIERRO_O)
    for (x, y) in [(0.15, 0.22), (0.22, 0.16)]:
        esfera(cab, 0.045, (x, y, 0.89 + dz), HIERRO_O, sub=2)
    esfera(cab, 0.045, (0.185, 0.19, 0.96 + dz), HIERRO_O, sub=2)

    piv = (0, 0.01, 1.03 + dz)
    can = cab.hijo("Canon", pivote=piv)
    rot = (78, 0, 0)
    s = 0.85
    perfil = [(0, -0.3), (0.035, -0.3), (0.05, -0.27), (0.03, -0.25), (0.08, -0.24), (0.1, -0.2), (0.1, -0.1), (0.092, -0.08),
              (0.088, 0.1), (0.078, 0.12), (0.07, 0.34), (0.078, 0.36), (0.09, 0.38), (0.09, 0.44), (0.062, 0.44), (0.058, 0.4), (0, 0.4)]
    torno(can, [(r * s, z * s) for r, z in perfil], piv, HIERRO, lados=22, rot=rot)
    sn, cs = math.sin(math.radians(78)), math.cos(math.radians(78))
    for z in (-0.14, 0.11, 0.3):
        toro(can, (0.093 if z < 0 else 0.08) * s, 0.012, (0, piv[1] - sn * z * s, piv[2] + cs * z * s), BRONCE, rot=rot, seg=22, anillo=6)
    cilindro(can, 0.022, 0.22, (-0.11, piv[1], piv[2]), HIERRO, lados=10, rot=(0, 90, 0))
    can.hijo("Boca", pivote=(0, piv[1] - sn * 0.42 * s, piv[2] + cs * 0.42 * s))
    n3 = can.hijo("Nivel3", pivote=piv)
    for z in (-0.2, 0.37):
        toro(n3, (0.104 if z < 0 else 0.094) * s, 0.013, (0, piv[1] - sn * z * s, piv[2] + cs * z * s), ORO, rot=rot, seg=22, anillo=6)
    return cab


def arquero(cab, z0, esc=1.5):
    """Arquero con el arco apuntando a -Y, de pie en z0. Devuelve la punta de la flecha."""
    a = nueva("tmp")
    for sx in (-1, 1):
        viga(a, (0.035 * sx, 0, 0), (0.035 * sx, 0, 0.13), 0.022, MADERA_O, lados=6)
    torno(a, [(0, 0.11), (0.075, 0.11), (0.07, 0.2), (0.06, 0.3), (0, 0.31)], (0, 0, 0), TELA_VERDE, lados=10)
    toro(a, 0.066, 0.012, (0, 0, 0.2), MADERA_O, seg=12, anillo=4)
    esfera(a, 0.055, (0, 0, 0.37), PIEL, sub=2)
    cono(a, 0.07, 0.14, (0, 0.012, 0.37), VERDE_OSC, lados=10, rot=(-15, 0, 0))
    viga(a, (-0.06, 0, 0.27), (-0.03, -0.17, 0.28), 0.018, TELA_VERDE, lados=6)
    viga(a, (0.06, 0, 0.27), (0.02, -0.06, 0.28), 0.018, TELA_VERDE, lados=6)
    toro(a, 0.16, 0.011, (-0.03, -0.07, 0.28), MADERA_O, rot=(0, 90, 0), seg=14, anillo=5, arco=150, esc=(1, 0.65, 1))
    viga(a, (-0.03, -0.07, 0.44), (-0.03, -0.07, 0.12), 0.003, CUERDA, lados=4)
    viga(a, (0.0, -0.02, 0.28), (-0.03, -0.24, 0.28), 0.006, MADERA_C, lados=4)
    cono(a, 0.015, 0.04, (-0.03, -0.24, 0.28), HIERRO, lados=4, rot=(90, 0, 0))
    viga(a, (0.03, 0.07, 0.14), (0.05, 0.09, 0.32), 0.03, MADERA_O, lados=8)
    for k in range(3):
        viga(a, (0.04 + 0.012 * k, 0.085, 0.3), (0.045 + 0.012 * k, 0.095, 0.38), 0.005, TELA_ROJA, lados=4)
    a.escalar(esc, centro=(0, 0, 0))
    a.mover((0, 0, z0))
    unir(cab, a)
    return (-0.03 * esc, -0.24 * esc, z0 + 0.28 * esc)


def cristal(n, base, alto, r, material, inclina=(0, 0), lados=6):
    """Cristal hexagonal: prisma con punta."""
    from mathutils import Euler, Vector
    cilindro(n, r, alto * 0.65, base, material, lados=lados, rot=(inclina[0], inclina[1], 0), suave=False)
    d = Euler((math.radians(inclina[0]), math.radians(inclina[1]), 0)).to_matrix() @ Vector((0, 0, alto * 0.65))
    cono(n, r, alto * 0.35, tuple(Vector(base) + d), material, lados=lados, rot=(inclina[0], inclina[1], 0))


def inclinacion(a, f):
    """Ángulos (x, y) para inclinar una pieza hacia fuera en la dirección a."""
    return (-math.degrees(math.sin(a)) * f, math.degrees(math.cos(a)) * f)


# ---------------------------------------------------------------- torres de combate
SUELO = 1.4   # suelo de la azotea de building_tower_base


def torre_canon():
    raiz = nueva("canon")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/red/building_tower_base_red.gltf"))
    canon_giratorio(raiz, SUELO + 0.01)
    n2 = raiz.hijo("Nivel2")
    for ang in (30, 150, 270):
        a = math.radians(ang)
        cilindro(n2, 0.09, 0.025, (math.cos(a) * 0.43, math.sin(a) * 0.43, 1.05), TELA_ROJA, lados=12, rot=(90, 0, ang + 90), suave=False)
        cilindro(n2, 0.035, 0.03, (math.cos(a) * 0.445, math.sin(a) * 0.445, 1.05), ORO, lados=8, rot=(90, 0, ang + 90))
    n3 = raiz.hijo("Nivel3")
    bandera_kk(n3, "red", (0.3, 0.3, 1.5))
    bandera_kk(n3, "red", (-0.3, 0.3, 1.5))
    return raiz


def torre_arquera():
    raiz = nueva("arquera")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/blue/building_tower_base_blue.gltf"))
    importar(base, kk("decoration/props/bucket_arrows.gltf"), loc=(0.22, 0.2, SUELO), escala=1.2)
    cab = raiz.hijo("Cabeza", pivote=(0, 0, SUELO))
    cilindro(cab, 0.2, 0.03, (0, 0, SUELO), MADERA_O, lados=12, bisel=0.006, suave=False)
    cab.hijo("Boca", pivote=arquero(cab, SUELO + 0.03, esc=1.6))
    n2 = raiz.hijo("Nivel2")
    importar(n2, kk("decoration/props/weaponrack.gltf"), loc=(-0.24, 0.2, SUELO), giro=30, escala=1.2)
    bandera_kk(n2, "blue", (0.3, -0.3, 1.5))
    n3 = raiz.hijo("Nivel3")
    bandera_kk(n3, "blue", (-0.3, 0.3, 1.5))
    bandera_kk(n3, "blue", (0.3, 0.3, 1.5))
    importar(n3, kk("decoration/props/target.gltf"), loc=(0, 0.52, 0.0), escala=1.3)
    return raiz


def torre_hielo():
    raiz = nueva("hielo")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/blue/building_tower_base_blue.gltf"), recolor=RE_HIELO)
    cilindro(base, 0.36, 0.05, (0, 0, SUELO - 0.02), NIEVE, lados=12, bisel=0.02, suave=False)
    for k in range(14):
        a = 2 * math.pi * k / 14
        r = 0.5 if k % 2 else 0.47
        cono(base, 0.025, 0.12 + 0.07 * (k % 3), (math.cos(a) * r, math.sin(a) * r, 1.22), HIELO_C, lados=5, rot=(180, 0, 0))
    for (x, y, rr) in [(0.35, -0.3, 0.1), (-0.38, -0.2, 0.08), (0.1, 0.45, 0.09)]:
        esfera(base, rr, (x, y, 0.03), NIEVE, esc=(1.3, 1, 0.45), sub=1, suave=False)
    giro = raiz.hijo("Giro", pivote=(0, 0, SUELO))
    cristal(giro, (0, 0, SUELO), 0.75, 0.09, HIELO)
    for k in range(5):
        a = 2 * math.pi * k / 5
        cristal(giro, (math.cos(a) * 0.12, math.sin(a) * 0.12, SUELO), 0.4 + 0.08 * (k % 2), 0.055,
                HIELO_C if k % 2 else HIELO, inclinacion(a, 0.45))
    esfera(giro, 0.07, (0, 0, SUELO + 0.32), HIELO_B, sub=1, suave=False)
    raiz.hijo("Boca", pivote=(0, 0, SUELO + 0.6))
    n2 = raiz.hijo("Nivel2")
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        cristal(n2, (math.cos(a) * 0.48, math.sin(a) * 0.48, 0), 0.32, 0.06, HIELO, inclinacion(a, 0.3))
    n3 = raiz.hijo("Nivel3")
    orb = n3.hijo("Flota", pivote=(0, 0, SUELO + 0.95))
    for k in range(3):
        a = 2 * math.pi * k / 3
        cristal(orb, (math.cos(a) * 0.3, math.sin(a) * 0.3, SUELO + 0.85), 0.2, 0.04, HIELO_B)
    return raiz


def torre_veneno():
    raiz = nueva("veneno")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/green/building_tower_base_green.gltf"), recolor=RE_MUSGO)
    for k in range(9):
        a = k * 0.8
        esfera(base, 0.06, (math.cos(a) * 0.43, math.sin(a) * 0.43, 0.3 + (k % 4) * 0.22), MUSGO, esc=(1, 1, 0.6), sub=1, suave=False)
    z = SUELO
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        viga(base, (math.cos(a) * 0.28, math.sin(a) * 0.28, z), (math.cos(a) * 0.2, math.sin(a) * 0.2, z + 0.2), 0.018, HIERRO_O, lados=6)
    for k in range(4):
        a = k * 1.6
        viga(base, (math.cos(a) * 0.12, math.sin(a) * 0.12, z + 0.02), (-math.cos(a) * 0.12, -math.sin(a) * 0.12, z + 0.05), 0.022, MADERA_O, lados=6)
    esfera(base, 0.06, (0, 0, z + 0.05), LAVA, sub=1, esc=(1.4, 1.4, 0.6), suave=False)
    torno(base, [(0, z + 0.1), (0.14, z + 0.11), (0.25, z + 0.2), (0.27, z + 0.3), (0.24, z + 0.4), (0.26, z + 0.42),
                 (0.22, z + 0.43), (0.21, z + 0.38), (0, z + 0.38)], (0, 0, 0), HIERRO_O, lados=18)
    cilindro(base, 0.215, 0.012, (0, 0, z + 0.385), VENENO_B, lados=18)
    for k in range(5):
        a = k * 1.3
        esfera(base, 0.03, (math.cos(a) * 0.25, math.sin(a) * 0.25, z + 0.36 - (k % 2) * 0.05), VENENO_B, esc=(1, 1, 1.6), sub=1)
    for k in range(3):
        b = raiz.hijo("Burbuja", pivote=(math.cos(k * 2.1) * 0.08, math.sin(k * 2.1) * 0.08, z + 0.4))
        esfera(b, 0.045, b.pivote, VENENO_C, sub=1)
    raiz.hijo("Boca", pivote=(0, 0, z + 0.42))
    n2 = raiz.hijo("Nivel2")
    for ang in (60, 180, 300):
        a = math.radians(ang)
        importar(n2, kk("decoration/props/barrel.gltf"), loc=(math.cos(a) * 0.55, math.sin(a) * 0.55, 0), giro=ang, escala=1.3)
    n3 = raiz.hijo("Nivel3")
    for k in range(6):
        a = 2 * math.pi * k / 6
        cono(n3, 0.03, 0.18, (math.cos(a) * 0.28, math.sin(a) * 0.28, z + 0.38), HIERRO_O, lados=5, rot=(*inclinacion(a, 0.4), 0))
    bandera_kk(n3, "green", (0.3, 0.3, 1.5))
    return raiz


def torre_fuego():
    raiz = nueva("fuego")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/red/building_tower_base_red.gltf"), recolor=RE_BASALTO, brillo=VENTANA)
    for k in range(7):
        a = 2 * math.pi * k / 7 + 0.3
        caja(base, (0.03, 0.02, 0.22), (math.cos(a) * 0.45, math.sin(a) * 0.45, 0.35 + (k % 3) * 0.25), LAVA,
             rot=(0, 15 * (1 if k % 2 else -1), math.degrees(a) + 90))
    z = SUELO
    torno(base, [(0, z), (0.12, z), (0.1, z + 0.08), (0.14, z + 0.14), (0.3, z + 0.24), (0.33, z + 0.3), (0.3, z + 0.3),
                 (0.27, z + 0.26), (0, z + 0.26)], (0, 0, 0), BASALTO, lados=16)
    for k in range(5):
        a = 2 * math.pi * k / 5
        cono(base, 0.035, 0.16, (math.cos(a) * 0.31, math.sin(a) * 0.31, z + 0.28), BASALTO, lados=5, rot=(*inclinacion(a, 0.5), 0))
    cilindro(base, 0.27, 0.01, (0, 0, z + 0.265), LAVA, lados=16)
    for (x, y, r, h, m) in [(0, 0, 0.17, 0.5, LLAMA1), (0.1, 0.06, 0.11, 0.34, LLAMA2), (-0.1, -0.04, 0.11, 0.36, LLAMA2),
                            (0.02, -0.08, 0.1, 0.3, LLAMA2), (0, 0.02, 0.07, 0.26, LLAMA3)]:
        ll = raiz.hijo("Llama", pivote=(x, y, z + 0.26))
        cono(ll, r, h, tuple(ll.pivote), m, lados=6)
    raiz.hijo("Boca", pivote=(0, 0, z + 0.55))
    n2 = raiz.hijo("Nivel2")
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.78
        cono(n2, 0.05, 0.3, (math.cos(a) * 0.44, math.sin(a) * 0.44, 1.48), BASALTO, lados=6, rot=(*inclinacion(a, 0.35), 0))
    n3 = raiz.hijo("Nivel3")
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.2
        torno(n3, [(0, 0), (0.07, 0), (0.09, 0.12), (0.1, 0.14), (0, 0.13)], (math.cos(a) * 0.5, math.sin(a) * 0.5, 0), BASALTO, lados=8)
        ll = n3.hijo("Llama", pivote=(math.cos(a) * 0.5, math.sin(a) * 0.5, 0.13))
        cono(ll, 0.06, 0.18, tuple(ll.pivote), LLAMA2, lados=5)
    return raiz


def torre_magia():
    raiz = nueva("magia")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/blue/building_tower_A_blue.gltf"), recolor=RE_MORADO, brillo=VENTANA)
    cima = 2.19
    fl = raiz.hijo("Flota", pivote=(0, 0, cima + 0.35))
    p = tuple(fl.pivote)
    cono(fl, 0.12, 0.25, p, ARCANO, lados=6)
    cono(fl, 0.12, 0.2, p, ARCANO, lados=6, rot=(180, 0, 0))
    anillo = fl.hijo("Giro", pivote=p)
    for k in range(6):
        a = 2 * math.pi * k / 6
        caja(anillo, (0.05, 0.05, 0.05), (p[0] + math.cos(a) * 0.25, p[1] + math.sin(a) * 0.25, p[2]), ARCANO_C, rot=(45, 45, 0))
    raiz.hijo("Boca", pivote=p)
    n2 = raiz.hijo("Nivel2")
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.78
        cristal(n2, (math.cos(a) * 0.5, math.sin(a) * 0.5, 0), 0.3, 0.05, ARCANO)
    n3 = raiz.hijo("Nivel3")
    toro(n3, 0.47, 0.02, (0, 0, 1.3), ORO, seg=24, anillo=6)
    return raiz


# ---------------------------------------------------------------- torres de recursos
def torre_mina():
    raiz = nueva("mina")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/blue/building_mine_blue.gltf"), escala=0.62)
    for (x, y, z) in [(0.2, -0.36, 0.07), (-0.12, -0.42, 0.05), (0.32, -0.1, 0.25), (-0.3, 0.05, 0.3)]:
        esfera(base, 0.045, (x, y, z), ORO, sub=1, suave=False, ruido=0.2, semilla=int(abs(x) * 100))
    raiz.hijo("Boca", pivote=(0, -0.3, 0.6))
    n2 = raiz.hijo("Nivel2")
    importar(n2, kk("decoration/props/crate_open.gltf"), loc=(-0.3, -0.35, 0), giro=20, escala=1.2)
    n3 = raiz.hijo("Nivel3")
    importar(n3, kk("decoration/props/wheelbarrow.gltf"), loc=(0.35, -0.38, 0), giro=-30, escala=1.2)
    bandera_kk(n3, "yellow", (-0.1, 0.2, 0.7))
    return raiz


def torre_pozo():
    raiz = nueva("pozo")
    base = raiz.hijo("Base")

    def agua(h, s, v):
        return 0.5 < h < 0.62 and 0.3 < s < 0.65 and v > 0.6
    importar(base, kk("buildings/blue/building_well_blue.gltf"), escala=1.25,
             recolor=[(agua, "agua_mana", a_tono(0.55, 0.7, 1.2))] + RE_MORADO, brillo=agua)
    fl = raiz.hijo("Flota", pivote=(0, 0, 1.25))
    p = tuple(fl.pivote)
    esfera(fl, 0.1, p, MANA, sub=2)
    for k in range(4):
        a = 2 * math.pi * k / 4
        caja(fl, (0.04, 0.04, 0.04), (p[0] + math.cos(a) * 0.17, p[1] + math.sin(a) * 0.17, p[2]), MANA_C, rot=(45, 0, 45))
    raiz.hijo("Boca", pivote=p)
    n2 = raiz.hijo("Nivel2")
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        cristal(n2, (math.cos(a) * 0.48, math.sin(a) * 0.48, 0), 0.28, 0.05, MANA)
    n3 = raiz.hijo("Nivel3")
    importar(n3, kk("decoration/props/bucket_water.gltf"), loc=(0.38, -0.3, 0), escala=1.3)
    bandera_kk(n3, "blue", (-0.42, 0.25, 0))
    return raiz


def torre_alm_oro():
    raiz = nueva("alm_oro")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/yellow/building_home_B_yellow.gltf"), escala=0.95)
    for (x, y, r, h) in [(0.28, -0.45, 0.08, 0.06), (0.36, -0.36, 0.06, 0.05), (-0.32, -0.45, 0.07, 0.07)]:
        torno(base, [(0, 0), (r, 0), (r * 0.6, h * 0.7), (0, h)], (x, y, 0), ORO, lados=10, suave=False)
    caja(base, (0.18, 0.12, 0.1), (-0.05, -0.47, 0.05), MADERA, bisel=0.01)
    caja(base, (0.19, 0.13, 0.03), (-0.05, -0.47, 0.11), MADERA_O, bisel=0.008)
    caja(base, (0.03, 0.02, 0.04), (-0.05, -0.535, 0.09), ORO)
    raiz.hijo("Boca", pivote=(0, -0.3, 0.9))
    n2 = raiz.hijo("Nivel2")
    for k in range(3):
        importar(n2, kk("decoration/props/sack.gltf"), loc=(0.42, -0.1 + k * 0.12, 0), giro=k * 40, escala=1.4)
    n3 = raiz.hijo("Nivel3")
    bandera_kk(n3, "yellow", (-0.38, 0.35, 0))
    importar(n3, kk("decoration/props/crate_A_small.gltf"), loc=(-0.4, -0.1, 0), escala=1.3)
    return raiz


def torre_alm_mana():
    raiz = nueva("alm_mana")
    base = raiz.hijo("Base")
    importar(base, kk("buildings/blue/building_church_blue.gltf"), escala=0.9, recolor=RE_MORADO, brillo=VENTANA)
    fl = raiz.hijo("Flota", pivote=(0, 0, 1.85))
    p = tuple(fl.pivote)
    cono(fl, 0.09, 0.2, p, MANA, lados=4)
    cono(fl, 0.09, 0.16, p, MANA, lados=4, rot=(180, 0, 0))
    raiz.hijo("Boca", pivote=p)
    n2 = raiz.hijo("Nivel2")
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.78
        cristal(n2, (math.cos(a) * 0.5, math.sin(a) * 0.5, 0), 0.26, 0.045, MANA)
    n3 = raiz.hijo("Nivel3")
    bandera_kk(n3, "blue", (0.4, 0.38, 0))
    return raiz


# ---------------------------------------------------------------- castillo
def castillo():
    """Castillo de KayKit con una muralla hexagonal. Puerta en +X de Blender (= -X, el oeste, en Unity)."""
    raiz = nueva("castillo")
    base = raiz.hijo("Base")
    cilindro(base, 2.95, 0.12, (0, 0, -0.06), PIEDRA, lados=6, rot=(0, 0, 30), bisel=0.04, suave=False)
    importar(base, kk("buildings/blue/building_castle_blue.gltf"), loc=(0, 0, 0.06), giro=90, escala=1.45)
    k = 1.25
    apotema = 2.0 * k * math.sqrt(3) / 2
    for i in range(6):
        th = math.radians(60 * i)
        pos = (math.cos(th) * apotema, math.sin(th) * apotema, 0.06)
        nombre = "wall_straight_gate" if i == 0 else "wall_straight"
        importar(base, kk("buildings/neutral/%s.gltf" % nombre), loc=pos, giro=60 * i + 90, escala=k)
        tv = math.radians(60 * i + 30)
        importar(base, kk("buildings/blue/building_tower_A_blue.gltf"), loc=(math.cos(tv) * 2.0 * k, math.sin(tv) * 2.0 * k, 0.06),
                 giro=60 * i + 120, escala=0.85)
    for s in (-1, 1):
        x, y = apotema + 0.62, s * 0.75
        viga(base, (x, y, 0.06), (x, y, 0.75), 0.025, MADERA_O, lados=6)
        torno(base, [(0, 0.72), (0.05, 0.74), (0.07, 0.82), (0, 0.81)], (x, y, 0), HIERRO_O, lados=8)
        ll = raiz.hijo("Llama", pivote=(x, y, 0.81))
        cono(ll, 0.05, 0.16, tuple(ll.pivote), LLAMA2, lados=6)
    for i in (1, 3, 5):
        tv = math.radians(60 * i + 30)
        bandera_kk(raiz, "blue", (math.cos(tv) * 2.5, math.sin(tv) * 2.5, 0.06 + 2.15 * 0.85), escala=1.6)
    return raiz


MODELOS = {
    "arquera": torre_arquera, "canon": torre_canon, "hielo": torre_hielo, "veneno": torre_veneno,
    "fuego": torre_fuego, "magia": torre_magia, "mina": torre_mina, "pozo": torre_pozo,
    "alm_oro": torre_alm_oro, "alm_mana": torre_alm_mana, "castillo": castillo,
}


# ---------------------------------------------------------------- render de comprobación
def render(objs, nombre, dir_render, alto, ancho):
    from mathutils import Vector
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 32
    sc.render.resolution_x = 560
    sc.render.resolution_y = 640
    if "Sol" not in bpy.data.objects:
        world = bpy.data.worlds.new("W")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.7, 0.9, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
        sc.world = world
        sol = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
        sol.data.energy = 3.5
        sol.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35))
        sc.collection.objects.link(sol)
        me = bpy.data.meshes.new("suelo")
        me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
        mt = bpy.data.materials.new("suelo")
        mt.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.13, 0.3, 0.08, 1)
        me.materials.append(mt)
        sc.collection.objects.link(bpy.data.objects.new("suelo", me))
        cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
        sc.collection.objects.link(cam)
        sc.camera = cam
    cam = sc.camera
    cam.data.lens = 50
    objetivo = Vector((0, 0, alto * 0.45))
    d = Vector((-1.0, -1.6, 1.05)).normalized() * (max(alto, ancho) * 2.0 + 0.6)
    cam.location = objetivo + d
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(dir_render, nombre + ".png")
    bpy.ops.render.render(write_still=True)
    for ob in objs.values():
        bpy.data.objects.remove(ob)


def main():
    global KK
    args = sys.argv[1:]
    dir_render = args[args.index("--render") + 1] if "--render" in args else None
    solo = args[args.index("--solo") + 1].split(",") if "--solo" in args else None
    nivel = int(args[args.index("--nivel") + 1]) if "--nivel" in args else 99
    raiz_kk = args[args.index("--kaykit") + 1] if "--kaykit" in args else os.environ.get("KAYKIT_HEX", "")
    KK = os.path.join(raiz_kk, "addons", "kaykit_medieval_hexagon_pack", "Assets", "gltf")
    if not os.path.isdir(KK):
        sys.exit("No encuentro el pack KayKit Medieval Hexagon: usa --kaykit CARPETA (ver cabecera)")
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    ATLAS.cargar(os.path.normpath(os.path.join(KK, "..", "..", "Textures", "hexagons_medieval.png")))
    os.makedirs(SALIDA, exist_ok=True)
    modelos = {}
    for nombre, fn in MODELOS.items():
        raiz = fn()
        if nombre != "castillo":
            raiz.escalar(ESC_TORRE, centro=(0, 0, 0))
        tris, tam = exportar(raiz, os.path.join(SALIDA, nombre + ".bytes"))
        print(f"{nombre}: {tris} triángulos, {tam / 1024:.0f} KB")
        modelos[nombre] = raiz
    img = ATLAS.guardar(os.path.join(SALIDA, "paleta.png"))
    print("paleta.png:", len(ATLAS.custom), "casillas recoloreadas,", len(ATLAS.lisos), "colores lisos")
    if dir_render:
        os.makedirs(dir_render, exist_ok=True)
        kit.materiales_previa(img)
        for nombre, raiz in modelos.items():
            if solo and nombre not in solo:
                continue
            nodos = list(kit.todos(raiz))
            zs = [p.z for n in nodos for p in n.verts] + [t[0].z for n in nodos for t in n.tris]
            xs = [abs(p.x) for n in nodos for p in n.verts] + [abs(t[0].x) for n in nodos for t in n.tris]
            render(a_escena(raiz, nivel=nivel), nombre, dir_render, max(zs), max(xs) * 2)


if __name__ == "__main__":
    main()
