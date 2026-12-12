# Herramientas para modelar por script en Blender (bpy) y exportar al formato .bytes que lee
# ModeloArte.cs en Unity. Se usa desde arte_torres.py; no hace falta abrir Blender:
#   pip install bpy   (Blender como módulo de Python)
#
# Convenciones del modelado (espacio de Blender):
#   - Z es arriba, 1 unidad = 1 celda del mapa de Unity.
#   - El "frente" del modelo (hacia donde apunta el cañón, la puerta...) es -Y.
# Al exportar se pasa a Unity con (x, y, z) -> (-x, z, -y): el frente queda en +Z (forward de Unity).
import math
import random
import struct

import bpy  # noqa: F401 (debe ir antes que bmesh)
import bmesh
from mathutils import Euler, Matrix, Vector

# ---------------------------------------------------------------- materiales
# flags: "E" = brilla (sin luz, sin sombra), "M" = metal, "S" = liso/pulido (cristal, agua)
MATERIALES = {}


def mat(nombre, rgb, flags=""):
    MATERIALES[nombre] = (tuple(rgb), flags)
    return nombre


def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def tinte(rgb, t):
    return tuple(max(0, min(255, int(c + t * 255))) for c in rgb)


# ---------------------------------------------------------------- nodos
class Nodo:
    """Un nodo del modelo: una posición (pivote) y una malla con varias piezas.
    Los nodos con nombre son los que Unity anima (Cabeza, Canon, Bandera, Nivel2...)."""

    def __init__(self, nombre, padre=None, pivote=(0, 0, 0)):
        self.nombre = nombre
        self.padre = padre
        self.pivote = Vector(pivote)  # en coordenadas del modelo (absolutas)
        self.verts = []   # Vector absolutos
        self.caras = []   # (indices, material, suave)
        self.hijos = []
        self.tris = []    # triángulos importados: (p0, p1, p2, n0, n1, n2, (uv0, uv1, uv2), tipo, color de brillo)
        if padre:
            padre.hijos.append(self)

    def escalar(self, f, centro=None):
        """Escala la geometría de este nodo y de sus hijos alrededor de su pivote."""
        c = self.pivote.copy() if centro is None else Vector(centro)
        for n in todos(self):
            n.verts = [c + (v - c) * f for v in n.verts]
            n.tris = [(*(c + (p - c) * f for p in t[:3]), *t[3:]) for t in n.tris]
            if n is not self or centro is not None:
                n.pivote = c + (n.pivote - c) * f

    def mover(self, d):
        """Desplaza este nodo y sus hijos."""
        d = Vector(d)
        for n in todos(self):
            n.verts = [v + d for v in n.verts]
            n.tris = [(*(p + d for p in t[:3]), *t[3:]) for t in n.tris]
            n.pivote = n.pivote + d

    def hijo(self, nombre, pivote=None):
        return Nodo(nombre, self, pivote if pivote is not None else self.pivote)

    # --- añadir geometría desde un bmesh temporal
    def _volcar(self, bm, matriz, material, suave):
        base = len(self.verts)
        idx = {}
        for v in bm.verts:
            idx[v] = len(self.verts) - base
            self.verts.append(matriz @ v.co)
        for f in bm.faces:
            self.caras.append(([base + idx[v] for v in f.verts], material, suave))
        bm.free()


def _matriz(loc, rot, esc=(1, 1, 1)):
    r = Euler(tuple(math.radians(a) for a in rot), "XYZ").to_matrix().to_4x4()
    s = Matrix.Diagonal((*esc, 1))
    return Matrix.Translation(loc) @ r @ s


def _bisel(bm, ancho, seg=1, angulo=30):
    if ancho <= 0:
        return
    aristas = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(angulo)]
    if aristas:
        bmesh.ops.bevel(bm, geom=aristas, offset=ancho, segments=seg, profile=0.5, affect="EDGES",
                        clamp_overlap=True)


def caja(n, tam, loc, material, rot=(0, 0, 0), bisel=0.0, seg=1):
    """Caja de tamaño tam=(x,y,z) centrada en loc."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(tam), verts=bm.verts)
    _bisel(bm, min(bisel, min(tam) * 0.45), seg)
    n._volcar(bm, _matriz(loc, rot), material, False)


def cilindro(n, r, h, loc, material, r2=None, lados=16, rot=(0, 0, 0), bisel=0.0, suave=True, tapa=True, esc=(1, 1, 1)):
    """Cilindro (o tronco de cono si r2) con la base en loc, a lo largo de +Z local."""
    r2 = r if r2 is None else r2
    bm = bmesh.new()
    res = bmesh.ops.create_cone(bm, cap_ends=tapa, cap_tris=False, segments=lados, radius1=r, radius2=max(r2, 0.0001), depth=h)
    bmesh.ops.translate(bm, vec=(0, 0, h / 2), verts=bm.verts)
    if r2 <= 0.0001:
        # Punta: juntar los vértices de arriba en uno
        arriba = [v for v in bm.verts if v.co.z > h - 1e-4]
        bmesh.ops.pointmerge(bm, verts=arriba, merge_co=Vector((0, 0, h)))
    if bisel > 0:
        anillos = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(50)]
        bmesh.ops.bevel(bm, geom=anillos, offset=bisel, segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
    n._volcar(bm, _matriz(loc, rot, esc), material, suave)


def cono(n, r, h, loc, material, lados=12, rot=(0, 0, 0), suave=False, esc=(1, 1, 1)):
    cilindro(n, r, h, loc, material, r2=0, lados=lados, rot=rot, suave=suave, esc=esc)


def esfera(n, r, loc, material, esc=(1, 1, 1), sub=2, rot=(0, 0, 0), suave=True, ruido=0.0, semilla=0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    if ruido:
        rnd = random.Random(semilla)
        for v in bm.verts:
            v.co *= 1 + rnd.uniform(-ruido, ruido)
    n._volcar(bm, _matriz(loc, rot, esc), material, suave)


def roca(n, r, loc, material, esc=(1, 1, 1), semilla=0, rot=(0, 0, 0)):
    esfera(n, r, loc, material, esc=esc, sub=1, rot=rot, suave=False, ruido=0.22, semilla=semilla)


def torno(n, perfil, loc, material, lados=20, rot=(0, 0, 0), suave=True, esc=(1, 1, 1)):
    """Superficie de revolución: perfil = [(radio, z), ...] de abajo arriba, alrededor de Z local.
    Un radio 0 en un extremo cierra el sólido."""
    bm = bmesh.new()
    anillos = []
    for (r, z) in perfil:
        anillo = []
        for i in range(lados if r > 1e-5 else 1):
            a = 2 * math.pi * i / lados
            anillo.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        anillos.append(anillo)
    for a0, a1 in zip(anillos, anillos[1:]):
        if len(a0) == 1 and len(a1) == 1:
            continue
        for i in range(lados):
            j = (i + 1) % lados
            if len(a0) == 1:
                bm.faces.new((a0[0], a1[i], a1[j]))
            elif len(a1) == 1:
                bm.faces.new((a0[i], a0[j], a1[0]))
            else:
                bm.faces.new((a0[i], a0[j], a1[j], a1[i]))
    if len(anillos[0]) > 1:
        bm.faces.new(list(reversed(anillos[0])))
    if len(anillos[-1]) > 1:
        bm.faces.new(anillos[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    n._volcar(bm, _matriz(loc, rot, esc), material, suave)


def toro(n, R, r, loc, material, rot=(0, 0, 0), seg=20, anillo=8, arco=360.0, suave=True, esc=(1, 1, 1)):
    bm = bmesh.new()
    completo = arco >= 359.9
    nseg = seg if completo else seg + 1
    filas = []
    for i in range(nseg):
        a = math.radians(arco) * i / seg
        c = Vector((R * math.cos(a), R * math.sin(a), 0))
        d = Vector((math.cos(a), math.sin(a), 0))
        fila = []
        for k in range(anillo):
            b = 2 * math.pi * k / anillo
            fila.append(bm.verts.new(c + d * (r * math.cos(b)) + Vector((0, 0, r * math.sin(b)))))
        filas.append(fila)
    for i in range(seg if completo else seg):
        f0, f1 = filas[i], filas[(i + 1) % nseg]
        for k in range(anillo):
            q = (k + 1) % anillo
            bm.faces.new((f0[k], f1[k], f1[q], f0[q]))
    if not completo:
        bm.faces.new(list(reversed(filas[0])))
        bm.faces.new(filas[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    n._volcar(bm, _matriz(loc, rot, esc), material, suave)


def prisma(n, puntos2d, alto, loc, material, rot=(0, 0, 0), bisel=0.0):
    """Extruye un polígono (x, y) en Z desde loc."""
    bm = bmesh.new()
    abajo = [bm.verts.new((x, y, 0)) for x, y in puntos2d]
    cara = bm.faces.new(abajo)
    ext = bmesh.ops.extrude_face_region(bm, geom=[cara])
    arriba = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(0, 0, alto), verts=arriba)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    _bisel(bm, bisel)
    n._volcar(bm, _matriz(loc, rot), material, False)


# ---------------------------------------------------------------- piezas compuestas
def anillo_piedras(n, r, z0, filas, alto_fila, por_fila, mats, grosor=0.08, semilla=1, hueco=None, r2=None, bisel=0.012):
    """Muro circular de sillares: filas de bloques biselados alternando la junta.
    hueco = (angulo_centro_grados, ancho_grados) deja una abertura (puerta)."""
    rnd = random.Random(semilla)
    r2 = r if r2 is None else r2
    for f in range(filas):
        rf = r + (r2 - r) * (f / max(1, filas - 1))
        z = z0 + f * alto_fila
        paso = 2 * math.pi / por_fila
        off = (paso / 2) * (f % 2)
        for k in range(por_fila):
            a = k * paso + off
            if hueco and abs(((math.degrees(a) - hueco[0] + 180) % 360) - 180) < hueco[1] / 2:
                continue
            largo = 2 * rf * math.sin(paso / 2) * rnd.uniform(0.9, 0.97)
            caja(n, (largo, grosor * rnd.uniform(0.9, 1.15), alto_fila * rnd.uniform(0.86, 0.94)),
                 (math.cos(a) * rf, math.sin(a) * rf, z + alto_fila / 2), rnd.choice(mats),
                 rot=(0, 0, math.degrees(a) + 90), bisel=bisel)


def almenas(n, r, z, num, tam, material, bisel=0.012, alto=None):
    for k in range(num):
        a = 2 * math.pi * k / num
        caja(n, (tam, tam * 0.8, alto or tam * 1.1), (math.cos(a) * r, math.sin(a) * r, z + (alto or tam * 1.1) / 2), material,
             rot=(0, 0, math.degrees(a) + 90), bisel=bisel)


def tejado_conico(n, r, h, z, mats, filas=5, lados=16, semilla=3, sobresale=0.06):
    """Tejado cónico de tejas: anillos escalonados que se solapan."""
    rnd = random.Random(semilla)
    for f in range(filas):
        t0, t1 = f / filas, (f + 1) / filas
        ra, rb = r * (1 - t0) + sobresale * (1 - t0), r * (1 - t1)
        za, zb = z + h * t0, z + h * t1
        cilindro(n, ra, (zb - za) * 1.25, (0, 0, za - 0.01), rnd.choice(mats), r2=max(rb, 0.0), lados=lados, suave=False)
    cono(n, r * 0.18, h * 0.25, (0, 0, z + h * 0.85), mats[0], lados=lados)


def bandera(n, ancho, alto, material, grosor=0.012, pliegues=4):
    """Tela ondulada que sale del pivote del nodo hacia -X... (aquí hacia +X en Blender = -X en Unity)."""
    p = n.pivote
    bm = bmesh.new()
    filas = []
    for i in range(pliegues + 1):
        x = ancho * i / pliegues
        y = math.sin(i * 1.7) * 0.025 * (i / pliegues)
        filas.append((bm.verts.new((x, y - grosor, 0)), bm.verts.new((x, y - grosor, -alto)),
                      bm.verts.new((x, y + grosor, 0)), bm.verts.new((x, y + grosor, -alto))))
    for a, b in zip(filas, filas[1:]):
        bm.faces.new((a[0], b[0], b[1], a[1]))
        bm.faces.new((a[3], b[3], b[2], a[2]))
        bm.faces.new((a[2], b[2], b[0], a[0]))
        bm.faces.new((a[1], b[1], b[3], a[3]))
    bm.faces.new((filas[0][0], filas[0][1], filas[0][3], filas[0][2]))
    bm.faces.new((filas[-1][2], filas[-1][3], filas[-1][1], filas[-1][0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    n._volcar(bm, Matrix.Translation(p), material, False)


# ---------------------------------------------------------------- exportar
def viga(n, p0, p1, r, material, lados=8, suave=True, r2=None, bisel=0.0):
    """Cilindro entre dos puntos (troncos, postes, palos, brazos)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    m = Matrix.Translation(p0) @ q.to_matrix().to_4x4()
    bm = bmesh.new()
    r2 = r if r2 is None else r2
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=lados, radius1=r, radius2=max(r2, 1e-4), depth=d.length)
    bmesh.ops.translate(bm, vec=(0, 0, d.length / 2), verts=bm.verts)
    if bisel > 0:
        anillos = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(50)]
        bmesh.ops.bevel(bm, geom=anillos, offset=bisel, segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
    n._volcar(bm, m, material, suave)


def tabla(n, p0, p1, ancho, grosor, material, bisel=0.006, arriba=(0, 0, 1)):
    """Tablón (caja alargada) entre dos puntos."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    eje_y = d.normalized()
    z = Vector(arriba)
    eje_x = eje_y.cross(z)
    if eje_x.length < 1e-4:
        eje_x = Vector((1, 0, 0))
    eje_x.normalize()
    eje_z = eje_x.cross(eje_y)
    rot = Matrix((eje_x, eje_y, eje_z)).transposed().to_4x4()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(ancho, d.length, grosor), verts=bm.verts)
    _bisel(bm, min(bisel, grosor * 0.4))
    n._volcar(bm, Matrix.Translation((p0 + p1) / 2) @ rot, material, False)


# ---------------------------------------------------------------- atlas de color
# Todo el arte usa UNA textura (paleta.png, 1024x512):
#   mitad izquierda  = la paleta de degradados de KayKit (8x4 casillas)
#   mitad derecha    = casillas recoloreadas (piedra helada, tejado morado...) y, en las 4 últimas,
#                      bloques de color liso para las piezas modeladas aquí.
# Así cada modelo es una malla con un solo material (más uno brillante y uno metálico).
import colorsys  # noqa: E402

import numpy as np  # noqa: E402

TIPO_NORMAL, TIPO_BRILLO, TIPO_METAL = 0, 1, 2
_CELDAS_X, _CELDAS_Y = 8, 4
_LISO_PX = 8                          # lado de cada bloque liso en píxeles
_CELDA_W, _CELDA_H = 64, 128          # tamaño de casilla en el atlas (mitad derecha)


class Atlas:
    def __init__(self):
        self.orig = None      # np (512, 512, 4) abajo-arriba
        self.custom = {}      # (celda, clave) -> indice de casilla derecha
        self.custom_px = []
        self.lisos = {}       # rgb -> indice
        self.medias = []

    def cargar(self, ruta_png):
        if self.orig is not None:
            return
        img = bpy.data.images.load(ruta_png)
        w, h = img.size
        a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        bpy.data.images.remove(img)
        f = w // 512
        self.orig = a.reshape(512, f, 512, f, 4).mean(axis=(1, 3))
        for cy in range(_CELDAS_Y):
            for cx in range(_CELDAS_X):
                self.medias.append(self.celda(cx + cy * _CELDAS_X)[..., :3].reshape(-1, 3).mean(axis=0))

    def celda(self, i):
        cx, cy = i % _CELDAS_X, i // _CELDAS_X
        return self.orig[cy * 128:(cy + 1) * 128, cx * 64:(cx + 1) * 64]

    def hsv_celda(self, i):
        return colorsys.rgb_to_hsv(*self.medias[i])

    def recolor(self, celda, clave, fn):
        k = (celda, clave)
        if k not in self.custom:
            if len(self.custom) >= 28:
                raise RuntimeError("Demasiadas casillas recoloreadas")
            px = self.celda(celda).copy()
            px[..., :3] = np.clip(fn(px[..., :3]), 0, 1)
            self.custom[k] = len(self.custom_px)
            self.custom_px.append(px)
        return self.custom[k]

    def uv_liso(self, rgb):
        if rgb not in self.lisos:
            self.lisos[rgb] = len(self.lisos)
        i = self.lisos[rgb]
        por_celda = (_CELDA_W // _LISO_PX) * (_CELDA_H // _LISO_PX)
        celda, j = 28 + i // por_celda, i % por_celda
        if celda >= 32:
            raise RuntimeError("Demasiados colores lisos")
        cx, cy = celda % 8, celda // 8
        bx, by = j % (_CELDA_W // _LISO_PX), j // (_CELDA_W // _LISO_PX)
        x = 512 + cx * _CELDA_W + bx * _LISO_PX + _LISO_PX / 2
        y = cy * _CELDA_H + by * _LISO_PX + _LISO_PX / 2
        return (x / 1024, y / 512)

    def uv(self, u, v, casilla=None):
        """UV original de KayKit -> UV del atlas (en la casilla recoloreada si se da)."""
        u, v = u % 1.0, v % 1.0
        if casilla is None:
            return (u * 0.5, v)
        fu, fv = (u * 8) % 1.0, (v * 4) % 1.0
        cx, cy = casilla % 8, casilla // 8
        return ((512 + (cx + fu) * _CELDA_W) / 1024, ((cy + fv) * _CELDA_H) / 512)

    def muestra(self, celda, casilla, u, v):
        """Color (0-255) de la paleta en la UV original (u, v), en la casilla recoloreada si se da."""
        px = self.custom_px[casilla] if casilla is not None else self.celda(celda)
        fx = min(63, max(0, int(((u * 8) % 1.0) * 64)))
        fy = min(127, max(0, int(((v * 4) % 1.0) * 128)))
        c = px[fy, fx, :3]
        return tuple(int(min(255, round(x * 255 / 16) * 16)) for x in c)

    def guardar(self, ruta):
        a = np.zeros((512, 1024, 4), dtype=np.float32)
        a[..., 3] = 1
        a[:, :512] = self.orig
        for i, px in enumerate(self.custom_px):
            cx, cy = i % 8, i // 8
            a[cy * 128:(cy + 1) * 128, 512 + cx * 64:512 + (cx + 1) * 64] = px
        por_fila = _CELDA_W // _LISO_PX
        por_celda = por_fila * (_CELDA_H // _LISO_PX)
        for rgb, i in self.lisos.items():
            celda, j = 28 + i // por_celda, i % por_celda
            cx, cy = celda % 8, celda // 8
            x = 512 + cx * _CELDA_W + (j % por_fila) * _LISO_PX
            y = cy * _CELDA_H + (j // por_fila) * _LISO_PX
            a[y:y + _LISO_PX, x:x + _LISO_PX, :3] = np.array(rgb, dtype=np.float32) / 255.0
        img = bpy.data.images.new("paleta", 1024, 512, alpha=False)
        img.pixels[:] = a.ravel()
        img.filepath_raw = ruta
        img.file_format = "PNG"
        img.save()
        return img


ATLAS = Atlas()


def _tipo(flags):
    return TIPO_BRILLO if "E" in flags else (TIPO_METAL if ("M" in flags or "S" in flags) else TIPO_NORMAL)


# ---------------------------------------------------------------- modelos importados (glTF, p. ej. KayKit)
def importar(n, ruta, loc=(0, 0, 0), giro=0.0, escala=1.0, recolor=(), solo=None, excluir=(), destino=None, brillo=None):
    """Importa un .gltf (KayKit) y añade sus triángulos al nodo n con sus UV de la paleta.
    recolor = [(condicion(h, s, v) -> bool, clave, fn(rgb_array) -> rgb_array), ...] cambia casillas de la paleta.
    brillo  = condicion(h, s, v) para que esas caras brillen (ventanas, agua...).
    destino = {"prefijo_objeto": nodo} manda piezas sueltas (brazos, puertas...) a otros nodos."""
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=ruta)
    nuevos = [o for o in bpy.data.objects if o not in antes]
    m_global = Matrix.Translation(loc) @ Matrix.Rotation(math.radians(giro), 4, "Z") @ Matrix.Scale(escala, 4)
    for ob in nuevos:
        if ob.type != "MESH":
            continue
        if solo and not any(ob.name.startswith(x) for x in solo):
            continue
        if any(ob.name.startswith(x) for x in excluir):
            continue
        nodo = n
        for clave, nd in (destino or {}).items():
            if ob.name.startswith(clave):
                nodo = nd
        me = ob.data
        if ATLAS.orig is None:
            for ms in me.materials:
                for nd_ in (ms.node_tree.nodes if ms and ms.node_tree else []):
                    if nd_.type == "TEX_IMAGE" and nd_.image:
                        ATLAS.cargar(bpy.path.abspath(nd_.image.filepath))
        mw = m_global @ ob.matrix_world
        rot_n = mw.to_3x3().inverted().transposed()
        me.calc_loop_triangles()
        uvs = me.uv_layers.active.data
        normales = me.corner_normals
        for tri in me.loop_triangles:
            uv3 = [tuple(uvs[li].uv) for li in tri.loops]
            u = (sum(x[0] for x in uv3) / 3) % 1.0
            v = (sum(x[1] for x in uv3) / 3) % 1.0
            celda = min(7, int(u * 8)) + min(3, int(v * 4)) * 8
            hsv = ATLAS.hsv_celda(celda)
            casilla, tipo = None, TIPO_NORMAL
            for cond, clave, fn in recolor:
                if cond(*hsv):
                    casilla = ATLAS.recolor(celda, clave, fn)
                    break
            if brillo and brillo(*hsv):
                tipo = TIPO_BRILLO
            # Todas las esquinas en la misma casilla que el centro (evita saltos entre casillas)
            uva = []
            for (a, b) in uv3:
                a = min(max(a % 1.0 if a != 1.0 else 1.0, (celda % 8) / 8 + 1e-4), (celda % 8 + 1) / 8 - 1e-4)
                b = min(max(b % 1.0 if b != 1.0 else 1.0, (celda // 8) / 4 + 1e-4), (celda // 8 + 1) / 4 - 1e-4)
                uva.append(ATLAS.uv(a, b, casilla))
            ps = [mw @ me.vertices[me.loops[li].vertex_index].co for li in tri.loops]
            ns = [(rot_n @ normales[li].vector).normalized() for li in tri.loops]
            color = ATLAS.muestra(celda, casilla, u, v) if tipo == TIPO_BRILLO else None
            nodo.tris.append((*ps, *ns, tuple(uva), tipo, color))
    for ob in nuevos:
        bpy.data.objects.remove(ob)


# ---------------------------------------------------------------- exportar
MAGIA = b"RTM2"


def _a_unity(v):
    return (-v.x, v.z, -v.y)


def _malla_blender(nodo):
    me = bpy.data.meshes.new(nodo.nombre)
    me.from_pydata([v - nodo.pivote for v in nodo.verts], [], [c[0] for c in nodo.caras])
    mats = []
    for (_, m, suave) in nodo.caras:
        if m not in mats:
            mats.append(m)
    for i, p in enumerate(me.polygons):
        p.material_index = mats.index(nodo.caras[i][1])
        p.use_smooth = nodo.caras[i][2]
    me.validate()
    me.set_sharp_from_angle(angle=math.radians(38))
    me.update()
    return me, mats


def todos(raiz):
    pila = [raiz]
    while pila:
        n = pila.pop(0)
        yield n
        pila.extend(n.hijos)


def triangulos(n):
    """Todos los triángulos del nodo (relativos a su pivote): (pos[3], normal[3], uv[3], tipo, color de brillo)."""
    out = []
    for t in n.tris:
        out.append(([p - n.pivote for p in t[:3]], list(t[3:6]), list(t[6]), t[7], t[8]))
    if n.caras:
        me, mats = _malla_blender(n)
        me.calc_loop_triangles()
        normales = me.corner_normals
        for tri in me.loop_triangles:
            rgb, flags = MATERIALES[mats[tri.material_index]]
            uv = ATLAS.uv_liso(rgb)
            out.append(([me.vertices[me.loops[li].vertex_index].co.copy() for li in tri.loops],
                        [normales[li].vector.copy() for li in tri.loops], [uv, uv, uv], _tipo(flags),
                        tuple(rgb) if _tipo(flags) == TIPO_BRILLO else None))
        bpy.data.meshes.remove(me)
    return out


def exportar(raiz, ruta):
    """Formato RTM2 (little-endian), lo lee ModeloArte.cs:
    'RTM2', nNodos, por nodo: nombre, padre, pivote(3f), nVerts, [min(3f) tam(3f), verts(pos 3xu16, normal 3xs8, uv 2xu16)],
    nSub, por submalla: tipo (0 normal, 1 brillo, 2 metal), color rgb (3 bytes, para el brillo), nIndices, indices
    (u16 si hay menos de 65536 vértices, si no i32)."""
    nodos = list(todos(raiz))
    indice = {id(n): i for i, n in enumerate(nodos)}
    out = bytearray(MAGIA)
    out += struct.pack("<i", len(nodos))
    total = 0
    for n in nodos:
        nb = n.nombre.encode("utf-8")
        out += struct.pack("<i", len(nb)) + nb
        padre = indice[id(n.padre)] if n.padre else -1
        rel = n.pivote - (n.padre.pivote if n.padre else Vector((0, 0, 0)))
        out += struct.pack("<i3f", padre, *_a_unity(rel))
        tris = triangulos(n)
        if not tris:
            out += struct.pack("<i", 0)
            continue
        vmap, verts, subs = {}, [], {}
        for ps, ns, uvs, tipo, color in tris:
            idx = []
            for co, no, uv in zip(ps, ns, uvs):
                clave = (round(co.x, 4), round(co.y, 4), round(co.z, 4), round(no.x, 2), round(no.y, 2), round(no.z, 2),
                         round(uv[0], 5), round(uv[1], 5))
                if clave not in vmap:
                    vmap[clave] = len(verts)
                    verts.append((_a_unity(co), _a_unity(no), uv))
                idx.append(vmap[clave])
            # Blender es diestro y Unity zurdo: se invierte el orden de los vértices
            subs.setdefault((tipo, color if tipo == TIPO_BRILLO else None), []).extend((idx[0], idx[2], idx[1]))
            total += 1
        mn = [min(p[i] for p, _, _ in verts) for i in range(3)]
        mx = [max(p[i] for p, _, _ in verts) for i in range(3)]
        tam = [max(mx[i] - mn[i], 1e-6) for i in range(3)]
        out += struct.pack("<i6f", len(verts), *mn, *tam)
        for p, no, uv in verts:
            q = [int(round((p[i] - mn[i]) / tam[i] * 65535)) for i in range(3)]
            nq = [max(-127, min(127, int(round(no[i] * 127)))) for i in range(3)]
            uq = [max(0, min(65535, int(round(uv[i] * 65535)))) for i in range(2)]
            out += struct.pack("<3H3b2H", *q, *nq, *uq)
        out += struct.pack("<i", len(subs))
        corto = len(verts) < 65536
        for (tipo, color), lista in sorted(subs.items(), key=lambda kv: (kv[0][0], kv[0][1] or ())):
            out += struct.pack("<iBBB", tipo, *(color or (255, 255, 255)))
            out += struct.pack("<i", len(lista))
            out += struct.pack(("<%dH" if corto else "<%di") % len(lista), *lista)
    with open(ruta, "wb") as fh:
        fh.write(out)
    return total, len(out)


# ---------------------------------------------------------------- vista previa (render)
_MATS_PREVIA = {}


def materiales_previa(img):
    for tipo in (TIPO_NORMAL, TIPO_BRILLO, TIPO_METAL):
        m = bpy.data.materials.new("previa%d" % tipo)
        nt = m.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.interpolation = "Closest" if tipo != TIPO_NORMAL else "Linear"
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.35 if tipo == TIPO_METAL else 0.85
        bsdf.inputs["Metallic"].default_value = 0.6 if tipo == TIPO_METAL else 0.0
        if tipo == TIPO_BRILLO:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.5
        _MATS_PREVIA[tipo] = m


def a_escena(raiz, desplaz=(0, 0, 0), nivel=99):
    """Crea objetos de Blender con el modelo exportado (para el render de comprobación).
    nivel: oculta los nodos NivelN con N mayor."""
    objs = {}
    ocultos = set()
    for n in todos(raiz):
        if (n.padre and id(n.padre) in ocultos) or (n.nombre.startswith("Nivel") and int(n.nombre[5:]) > nivel):
            ocultos.add(id(n))
            continue
        tris = triangulos(n)
        if tris:
            vs, caras, uvs, tipos = [], [], [], []
            for ps, ns, uv, tipo, _ in tris:
                i = len(vs)
                vs.extend(ps)
                caras.append((i, i + 1, i + 2))
                uvs.extend(uv)
                tipos.append(tipo)
            me = bpy.data.meshes.new(n.nombre)
            me.from_pydata(vs, [], caras)
            capa = me.uv_layers.new()
            for i, l in enumerate(me.loops):
                capa.data[i].uv = uvs[l.vertex_index]
            for t in (TIPO_NORMAL, TIPO_BRILLO, TIPO_METAL):
                me.materials.append(_MATS_PREVIA[t])
            for p, t in zip(me.polygons, tipos):
                p.material_index = t
                p.use_smooth = True
            me.set_sharp_from_angle(angle=math.radians(38))
            ob = bpy.data.objects.new(n.nombre, me)
        else:
            ob = bpy.data.objects.new(n.nombre, None)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = n.pivote + Vector(desplaz)
        objs[id(n)] = ob
    return objs
