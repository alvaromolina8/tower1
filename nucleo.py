# -*- coding: utf-8 -*-
"""
Núcleo compartido de Rogue Tower: datos y reglas que usan las dos versiones
del juego (juego.py en 2D con pygame y juego3d.py en 3D con Ursina).

Aquí NO se importa pygame ni ursina: solo hay datos (torres, enemigos, árbol de
mejoras, sonidos), fórmulas de juego y generación de caminos. Cada versión toma
lo común de este módulo y le añade lo suyo (por ejemplo, la 3D amplía torres y
enemigos y tiene su propia rama de desbloqueo de torres).

Las distancias y velocidades están en "píxeles" del juego 2D (1 celda = 32 px).
La versión 3D las convierte a unidades de mundo con su constante PX.
"""
import array
import copy
import math
import random


def clamp(value, low, high):
    return max(low, min(high, value))


# --- PERFIL DEL JUGADOR ---
def perfil_nuevo(*ramas_extra):
    """Perfil vacío. `ramas_extra` son ramas del árbol que solo tiene una versión
    (van después de "torres", igual que en el árbol de mejoras)."""
    mejoras = {"dano": 0, "oro": 0, "torres": 0}
    for rama in ramas_extra:
        mejoras[rama] = 0
    mejoras.update({"upg_veneno": 0, "upg_fuego": 0, "upg_arcana": 0})
    return {"niveles_desbloqueados": 1, "oro_global": 0, "mejoras": mejoras}


# --- ÁRBOL DE MEJORAS ---
# Ramas idénticas en las dos versiones. La rama "torres" (qué torres se
# desbloquean y en qué orden) la define cada versión.
ARBOLES_COMUNES = {
    "dano": [
        {"nombre": "Afilado I", "costo": 200, "desc": "Daño Global +10%"},
        {"nombre": "Afilado II", "costo": 500, "desc": "Daño Global +20%"},
        {"nombre": "Afilado III", "costo": 1000, "desc": "Daño Global +40%"},
    ],
    "oro": [
        {"nombre": "Codicia I", "costo": 200, "desc": "Oro x Kill +20%"},
        {"nombre": "Codicia II", "costo": 600, "desc": "Oro x Kill +40%"},
        {"nombre": "Codicia III", "costo": 1200, "desc": "Oro x Kill +70%"},
    ],
    "upg_veneno": [
        {"nombre": "Toxina I", "costo": 300, "desc": "Daño base veneno +2"},
        {"nombre": "Toxina II", "costo": 600, "desc": "Duración de veneno +2 seg"},
        {"nombre": "Toxina III", "costo": 1200, "desc": "Daño base veneno +4"},
    ],
    "upg_fuego": [
        {"nombre": "Llama I", "costo": 400, "desc": "Daño de fuego +10"},
        {"nombre": "Llama II", "costo": 800, "desc": "Rango de ataque +20"},
        {"nombre": "Llama III", "costo": 1500, "desc": "Daño de fuego +20"},
    ],
    "upg_arcana": [
        {"nombre": "Runa I", "costo": 500, "desc": "Daño arcano +15"},
        {"nombre": "Runa II", "costo": 1000, "desc": "Vel. Ataque -10%"},
        {"nombre": "Runa III", "costo": 2500, "desc": "Daño en área (AoE)"},
    ],
}


def construir_arboles(torres, **ramas_extra):
    """Árbol completo: ramas comunes + la rama "torres" de cada versión + extras."""
    arboles = {"dano": ARBOLES_COMUNES["dano"], "oro": ARBOLES_COMUNES["oro"], "torres": torres}
    arboles.update(ramas_extra)
    for rama in ("upg_veneno", "upg_fuego", "upg_arcana"):
        arboles[rama] = ARBOLES_COMUNES[rama]
    return copy.deepcopy(arboles)


# --- TORRES Y ENEMIGOS ---
TORRES_COMBATE = {
    "arquera": {"costo": 50, "rango": 120, "daño": 12, "cooldown": 35, "nombre": "Vigía",
                "color_top": (200, 180, 100), "color_side": (150, 130, 50), "altura": 28, "ancho": 20},
    "canon":   {"costo": 120, "rango": 100, "daño": 60, "cooldown": 90, "nombre": "Cañón",
                "color_top": (80, 80, 90), "color_side": (50, 50, 60), "altura": 24, "ancho": 24},
    "hielo":   {"costo": 80, "rango": 110, "daño": 5, "cooldown": 25, "nombre": "Frío",
                "color_top": (100, 240, 255), "color_side": (50, 150, 200), "altura": 32, "ancho": 20},
    "veneno":  {"costo": 150, "rango": 130, "daño": 4, "cooldown": 20, "nombre": "Tóxica",
                "color_top": (100, 255, 100), "color_side": (40, 100, 40), "altura": 30, "ancho": 18},
    "fuego":   {"costo": 200, "rango": 110, "daño": 25, "cooldown": 60, "nombre": "Infernal",
                "color_top": (255, 100, 50), "color_side": (150, 50, 20), "altura": 36, "ancho": 22},
    "magia":   {"costo": 250, "rango": 150, "daño": 45, "cooldown": 45, "nombre": "Arcana",
                "color_top": (180, 80, 255), "color_side": (100, 40, 150), "altura": 34, "ancho": 20},
}

ENEMIGOS_BASE = {
    "goblin":       {"hp": 20, "vel": 2.8, "reward": 5, "radio": 8, "nombre": "Goblin", "blindado": False},
    "goblin_armor": {"hp": 40, "vel": 2.5, "reward": 8, "radio": 9, "nombre": "Goblin Blindado", "blindado": True},
    "orco":         {"hp": 60, "vel": 1.5, "reward": 15, "radio": 12, "nombre": "Orco", "blindado": False},
    "orco_armor":   {"hp": 120, "vel": 1.3, "reward": 25, "radio": 13, "nombre": "Orco Blindado", "blindado": True},
    "golem":        {"hp": 150, "vel": 0.8, "reward": 30, "radio": 16, "nombre": "Troll", "blindado": False},
    "golem_armor":  {"hp": 300, "vel": 0.7, "reward": 50, "radio": 17, "nombre": "Troll Blindado", "blindado": True},
    "boss":         {"hp": 1000, "vel": 0.5, "reward": 300, "radio": 35, "nombre": "REY OGRO", "blindado": True},
}


def ampliar(base, cambios=None, nuevos=None):
    """Copia de `base` con campos extra en tipos existentes (`cambios`) y tipos
    nuevos añadidos al final (`nuevos`). Nunca modifica `base`."""
    resultado = copy.deepcopy(base)
    for tipo, campos in (cambios or {}).items():
        resultado[tipo].update(campos)
    resultado.update(copy.deepcopy(nuevos or {}))
    return resultado


# --- REGLAS DE COMBATE ---
TICK_ESTADOS = 60           # cada cuántos frames hacen daño el veneno y el fuego
FACTOR_CONGELADO = 0.45     # velocidad de un enemigo congelado
DURACION_CONGELACION = 90
DURACION_FUEGO = 180
DANO_FUEGO = 5
RADIO_AREA_ARCANA = 80      # px
FACTOR_RANGO_MEJORA = 1.05  # cada nivel de torre multiplica el rango por esto

SONIDO_DISPARO = {"canon": "canon", "veneno": "poison", "fuego": "fire", "magia": "magia"}


def es_jefe(tipo):
    return "boss" in tipo


def vida_maxima(tipo, datos, oleada):
    multiplicador = 1.0 + oleada * (0.35 if es_jefe(tipo) else 0.25)
    return int(datos["hp"] * multiplicador)


def vidas_que_quita(tipo, datos):
    """Vidas que pierde el jugador cuando este enemigo llega al castillo."""
    return datos.get("vidas", 5 if es_jefe(tipo) else 1)


def dano_veneno(stacks, mejoras):
    dano = 2 * stacks
    if mejoras["upg_veneno"] >= 1:
        dano += 2
    if mejoras["upg_veneno"] >= 3:
        dano += 2
    return dano


def duracion_veneno(mejoras):
    return 300 + (120 if mejoras["upg_veneno"] >= 2 else 0)


def tiene_area_arcana(mejoras):
    return mejoras["upg_arcana"] >= 3


def dano_area_arcana(dano):
    return int(dano * 0.5)


def velocidad_proyectil(tipo):
    return 16 if tipo == "magia" else 12


def sonido_disparo(tipo):
    return SONIDO_DISPARO.get(tipo, "shoot")


def stats_torre(tipo, datos, mejoras):
    """(daño, rango en px, cooldown) de una torre nueva con las mejoras globales."""
    boost = 1.0 + 0.10 * mejoras["dano"]
    if mejoras["dano"] == 3:
        boost = 1.40
    dano = int(datos["daño"] * boost)
    rango = datos["rango"]
    cooldown = datos["cooldown"]
    if tipo == "fuego":
        if mejoras["upg_fuego"] >= 1:
            dano += 10
        if mejoras["upg_fuego"] >= 2:
            rango += 20
        if mejoras["upg_fuego"] >= 3:
            dano += 20
    elif tipo == "magia":
        if mejoras["upg_arcana"] >= 1:
            dano += 15
        if mejoras["upg_arcana"] >= 2:
            cooldown = max(5, int(cooldown * 0.9))
    return dano, rango, cooldown


def costo_mejora(costo_base, nivel):
    return int(costo_base * (0.8 * nivel))


def mejorar_combate(dano, cooldown):
    """Daño y cooldown de una torre de combate al subir de nivel."""
    return int(dano * 1.25), max(5, int(cooldown * 0.95))


def elegir_objetivo(objetivos):
    """El enemigo más avanzado en su camino."""
    return max(objetivos, key=lambda enemigo: enemigo.progress)


# --- ECONOMÍA Y OLEADAS ---
def multiplicador_oro(mejoras):
    nivel = mejoras["oro"]
    return 1.0 + (0.2 * nivel if nivel < 3 else 0.7)


def recompensa(datos, mejoras):
    return int(datos["reward"] * multiplicador_oro(mejoras))


def es_oleada_jefe(oleada):
    return oleada % 5 == 0


def enemigos_en_oleada(oleada):
    return 1 if es_oleada_jefe(oleada) else 5 + oleada * 2


# --- SONIDOS SINTETIZADOS ---
SONIDOS = [
    ("shoot", (800, 400, 0.08, 0.22)),
    ("canon", (220, 70, 0.22, 0.38, "square")),
    ("hit", (180, 120, 0.05, 0.28)),
    ("build", (320, 580, 0.18, 0.3)),
    ("click", (1000, 1000, 0.05, 0.12)),
    ("poison", (620, 820, 0.16, 0.3)),
    ("fire", (0, 0, 0.4, 0.28, "noise")),
    ("magia", (1500, 2100, 0.22, 0.2)),
    ("boss_spawn", (100, 50, 1.0, 0.8)),
    ("gold", (1180, 1480, 0.1, 0.15)),
    ("buy_upgrade", (420, 780, 0.28, 0.4)),
]


def crear_onda(freq_start, freq_end, duration, volume=0.5, tipo="sine"):
    """Muestras PCM 16 bits mono a 44100 Hz (para pygame.mixer.Sound(buffer=...))."""
    sample_rate = 44100
    n_samples = int(sample_rate * duration)
    buf = array.array("h")
    for i in range(n_samples):
        t = i / n_samples
        freq = freq_start + (freq_end - freq_start) * t
        if tipo == "noise":
            val = random.uniform(-1, 1) * 32767 * volume
        else:
            phase = 2 * math.pi * freq * (i / sample_rate)
            if tipo == "square":
                val = 32767 * volume if math.sin(phase) >= 0 else -32767 * volume
            else:
                val = math.sin(phase) * 32767 * volume
        val *= (1 - t)
        buf.append(int(clamp(val, -32767, 32767)))
    return buf


# --- CAMINOS ---
class PathBuilder:
    """Genera caminos en una cuadrícula de `grid_w` x `grid_h` celdas.

    Los parámetros de forma cambian entre versiones (el mapa 3D es 3 veces más
    grande): `desvio` es cuánto se separan los puntos clave de la línea recta,
    `puntos_principal`/`puntos_rama` cuántos puntos clave tiene cada camino y
    `margen_meta` a cuántas celdas del borde derecho está el castillo."""

    def __init__(self, grid_w, grid_h, desvio, puntos_principal, puntos_rama, margen_meta):
        self.grid_w = grid_w
        self.grid_h = grid_h
        self.desvio = desvio
        self.puntos_principal = puntos_principal
        self.puntos_rama = puntos_rama
        self.margen_meta = margen_meta

    @staticmethod
    def connect_grid(start, end):
        path = []
        x, y = start
        ex, ey = end
        while x != ex:
            path.append((x, y))
            x += 1 if ex > x else -1
        while y != ey:
            path.append((x, y))
            y += 1 if ey > y else -1
        path.append((ex, ey))
        return [node for i, node in enumerate(path) if i == 0 or node != path[i - 1]]

    def generate_random_segment(self, start, end, keypoints_count=3):
        sx, sy = start
        ex, ey = end
        d = self.desvio
        keypoints = [start]
        for i in range(keypoints_count):
            prog = (i + 1) / (keypoints_count + 1)
            kx = clamp(int(sx + (ex - sx) * prog + random.randint(-d, d)), 1, self.grid_w - 2)
            ky = clamp(int(sy + (ey - sy) * prog + random.randint(-d, d)), 1, self.grid_h - 2)
            keypoints.append((kx, ky))
        keypoints.append(end)
        full = []
        for i in range(len(keypoints) - 1):
            trecho = self.connect_grid(keypoints[i], keypoints[i + 1])
            full.extend(trecho[1:] if i > 0 else trecho)
        return full

    def generate_infinite_paths(self, dificultad):
        gw, gh = self.grid_w, self.grid_h
        destino = (gw - self.margen_meta, gh // 2)
        path1 = self.generate_random_segment((0, random.randint(gh // 4, gh * 3 // 4)), destino,
                                             keypoints_count=self.puntos_principal)
        caminos = [path1]
        if dificultad == "medio":
            m = random.randint(len(path1) // 2, len(path1) - 2)
            tramo = self.generate_random_segment((0, random.randint(1, gh - 2)), path1[m], self.puntos_rama)
            caminos.append(tramo + path1[m + 1:])
        if dificultad == "dificil":
            idx_a, idx_b = random.sample(range(len(path1) // 4, len(path1) - 2), 2)
            camino_a = self.generate_random_segment((0, random.randint(1, gh // 3)), path1[idx_a],
                                                    self.puntos_rama) + path1[idx_a + 1:]
            camino_b = self.generate_random_segment((0, random.randint(gh * 2 // 3, gh - 2)), path1[idx_b],
                                                    self.puntos_rama) + path1[idx_b + 1:]
            caminos.extend([camino_a, camino_b])
        return caminos


def _unir(puntos_clave):
    camino = []
    for a, b in zip(puntos_clave[:-1], puntos_clave[1:]):
        camino.extend(PathBuilder.connect_grid(a, b)[:-1])
    camino.append(puntos_clave[-1])
    return camino


def create_predefined_paths(escala=1):
    """Rutas de campaña (diseñadas para 40x22 celdas), multiplicadas por `escala`.
    Devuelve (bosque, ruta1, ruta2, ruta3): el bosque para los niveles 1-4 y las
    tres rutas del desierto (nivel 5), que se juntan antes del castillo."""
    def esc(p):
        return (p[0] * escala, p[1] * escala)

    bosque = _unir([esc(p) for p in [(0, 5), (8, 5), (8, 15), (20, 15), (20, 8), (30, 8), (30, 12), (39, 12)]])
    mid_pt = (25, 11)
    final_pt = (38, 11)
    ruta1 = _unir([esc(p) for p in [(0, 4), (10, 4), (15, 8), mid_pt, final_pt]])
    ruta2 = _unir([esc(p) for p in [(0, 11), (10, 11), mid_pt, final_pt]])
    ruta3 = _unir([esc(p) for p in [(0, 17), (10, 17), (15, 14), mid_pt, final_pt]])
    return bosque, ruta1, ruta2, ruta3
