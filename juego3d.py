# -*- coding: utf-8 -*-
"""
ROGUE TOWER 3D: MASTER EDITION (v2)
Port 3D del juego original (juego.py) usando Ursina (Panda3D).
- Cámara libre: WASD mover, clic derecho rotar/inclinar, rueda zoom (Q/E también rotan, R/F zoom).
- Mapa x3 (120x66 celdas).
- Toda la lógica original: torres, enemigos, oleadas, campaña, modo infinito y árbol de habilidades.

Requisitos:  pip install ursina
Ejecutar:    python juego3d.py
"""
import math
import os
import random
import sys
import array
import time

from ursina import (
    Ursina, Entity, Button, Text, camera, mouse, window, scene, held_keys,
    color, Vec3, destroy, clamp, application, DirectionalLight,
    AmbientLight, Sky, BoxCollider, invoke, Mesh, Texture,
)
from ursina.models.procedural.cone import Cone
from ursina.models.procedural.cylinder import Cylinder
from ursina.shaders import lit_with_shadows_shader

import guardado
import niveles

# Shader iluminado para el mundo 3D. Las sombras dinámicas están DESACTIVADAS
# (renderizar el mapa de sombras de un mapa tan grande era el mayor coste de GPU).
SHADER_MUNDO = lit_with_shadows_shader

SMOKE = "--smoke" in sys.argv

# --- CONFIGURACIÓN ---
GRID_W, GRID_H = 120, 66          # Mapa x3 respecto al original (40x22)
PX = 1.0 / 32.0                   # Conversión px (juego 2D) -> unidades de mundo (1 celda = 1 unidad)


def C(r, g, b, a=255):
    """Color 0-255 -> Color ursina 0-1."""
    return color.Color(r / 255, g / 255, b / 255, a / 255)


COLORS = {
    "ui_bg": C(43, 29, 14),
    "ui_border": C(181, 142, 58),
    "text": C(255, 250, 240),
    "btn_normal": C(60, 40, 20),
    "btn_hover": C(80, 50, 30),
    "btn_upgrade": C(50, 100, 180),
    "oro": C(255, 215, 0),
}

PERFIL_JUGADOR = {
    "niveles_desbloqueados": 1,
    "oro_global": 0,
    "mejoras": {"dano": 0, "oro": 0, "torres": 0, "economia": 0,
                "upg_veneno": 0, "upg_fuego": 0, "upg_arcana": 0},
}
ARCHIVO_GUARDADO = "partida_3d"
guardado.cargar(PERFIL_JUGADOR, ARCHIVO_GUARDADO)


def guardar_perfil():
    guardado.guardar(PERFIL_JUGADOR, ARCHIVO_GUARDADO)

ARBOLES_MEJORAS = {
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
    "torres": [
        {"nombre": "Cañón", "costo": 150, "desc": "Habilita el Cañón"},
        {"nombre": "Frío", "costo": 250, "desc": "Habilita la Torre de Frío"},
        {"nombre": "Tóxica", "costo": 400, "desc": "Habilita la Torre Tóxica"},
        {"nombre": "Infernal", "costo": 800, "desc": "Habilita la Torre Infernal"},
        {"nombre": "Arcana", "costo": 1500, "desc": "Habilita la Torre Arcana"},
    ],
    "economia": [
        {"nombre": "Mina de Oro", "costo": 250, "desc": "Desbloquea la Mina de Oro"},
        {"nombre": "Pozo de Maná", "costo": 500, "desc": "Desbloquea el Pozo de Maná"},
        {"nombre": "Almacenes", "costo": 900, "desc": "Desbloquea los Almacenes de Oro y Maná"},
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

TIPOS_TORRES = {
    "arquera": {"costo": 50, "rango": 120, "daño": 12, "cooldown": 35, "nombre": "Vigía",
                "color_top": (200, 180, 100), "color_side": (150, 130, 50), "altura": 28, "ancho": 20},
    "canon":   {"costo": 120, "rango": 100, "daño": 60, "cooldown": 90, "nombre": "Cañón",
                "color_top": (80, 80, 90), "color_side": (50, 50, 60), "altura": 24, "ancho": 24},
    "hielo":   {"costo": 80, "rango": 110, "daño": 5, "cooldown": 25, "nombre": "Frío",
                "color_top": (100, 240, 255), "color_side": (50, 150, 200), "altura": 32, "ancho": 20},
    "veneno":  {"costo": 150, "costo_mana": 20, "rango": 130, "daño": 4, "cooldown": 20, "nombre": "Tóxica",
                "color_top": (100, 255, 100), "color_side": (40, 100, 40), "altura": 30, "ancho": 18},
    "fuego":   {"costo": 200, "costo_mana": 30, "rango": 110, "daño": 25, "cooldown": 60, "nombre": "Infernal",
                "color_top": (255, 100, 50), "color_side": (150, 50, 20), "altura": 36, "ancho": 22},
    "magia":   {"costo": 250, "costo_mana": 50, "rango": 150, "daño": 45, "cooldown": 45, "nombre": "Arcana",
                "color_top": (180, 80, 255), "color_side": (100, 40, 150), "altura": 34, "ancho": 20},
    # --- Torres de recursos ---
    "mina":     {"costo": 100, "rango": 0, "daño": 0, "cooldown": 300, "nombre": "Mina Oro",
                 "color_top": (255, 215, 80), "color_side": (140, 110, 40), "altura": 20, "ancho": 22,
                 "produce": ("oro", 8)},
    "pozo":     {"costo": 120, "rango": 0, "daño": 0, "cooldown": 180, "nombre": "Pozo Maná",
                 "color_top": (100, 220, 255), "color_side": (40, 110, 160), "altura": 24, "ancho": 20,
                 "produce": ("mana", 5)},
    "alm_oro":  {"costo": 150, "rango": 0, "daño": 0, "cooldown": 0, "nombre": "Alm. Oro",
                 "color_top": (210, 170, 60), "color_side": (120, 90, 30), "altura": 26, "ancho": 26,
                 "almacena": ("oro", 1000)},
    "alm_mana": {"costo": 150, "rango": 0, "daño": 0, "cooldown": 0, "nombre": "Alm. Maná",
                 "color_top": (150, 120, 255), "color_side": (70, 50, 140), "altura": 26, "ancho": 26,
                 "almacena": ("mana", 100)},
}

ALTURA_PASO = 0.3  # unidades de mundo por cada nivel de altura del terreno (0..5)

TIPOS_ENEMIGOS = {
    "goblin":       {"hp": 20, "vel": 2.8, "reward": 5, "radio": 8, "nombre": "Goblin", "blindado": False},
    "goblin_armor": {"hp": 40, "vel": 2.5, "reward": 8, "radio": 9, "nombre": "Goblin Blindado", "blindado": True},
    "orco":         {"hp": 60, "vel": 1.5, "reward": 15, "radio": 12, "nombre": "Orco", "blindado": False},
    "orco_armor":   {"hp": 120, "vel": 1.3, "reward": 25, "radio": 13, "nombre": "Orco Blindado", "blindado": True},
    "golem":        {"hp": 150, "vel": 0.8, "reward": 30, "radio": 16, "nombre": "Troll", "blindado": False},
    "golem_armor":  {"hp": 300, "vel": 0.7, "reward": 50, "radio": 17, "nombre": "Troll Blindado", "blindado": True},
    "boss":         {"hp": 1000, "vel": 0.5, "reward": 300, "radio": 35, "nombre": "REY OGRO", "blindado": True},
    # --- Enemigos nuevos: uno debuta cada 5 oleadas hasta la 50 ---
    "lobo":         {"hp": 35, "vel": 4.2, "reward": 12, "radio": 10, "nombre": "Lobo Veloz", "blindado": False},
    "chaman":       {"hp": 80, "vel": 1.6, "reward": 25, "radio": 11, "nombre": "Chamán Goblin", "blindado": False,
                     "cura": 20},
    "caja_ogros":   {"hp": 260, "vel": 0.55, "reward": 20, "radio": 15, "nombre": "Caja de Ogros", "blindado": False,
                     "spawn_muerte": ("ogro_grande", 2), "vidas": 2},
    "ogro_grande":  {"hp": 200, "vel": 1.1, "reward": 30, "radio": 14, "nombre": "Ogro", "blindado": False},
    "coloso":       {"hp": 550, "vel": 0.55, "reward": 60, "radio": 18, "nombre": "Coloso de Piedra", "blindado": False},
    "espectro":     {"hp": 160, "vel": 2.4, "reward": 40, "radio": 11, "nombre": "Espectro", "blindado": False,
                     "inmune": ("hielo", "veneno")},
    "jinete":       {"hp": 220, "vel": 3.2, "reward": 50, "radio": 12, "nombre": "Jinete Lobo", "blindado": True},
    "nigromante":   {"hp": 300, "vel": 1.2, "reward": 70, "radio": 12, "nombre": "Nigromante", "blindado": False,
                     "spawn_muerte": ("goblin", 3)},
    "dragoncillo":  {"hp": 350, "vel": 2.6, "reward": 90, "radio": 13, "nombre": "Dragoncillo", "blindado": False,
                     "inmune": ("fuego",), "vidas": 3},
    "titan":        {"hp": 1500, "vel": 0.5, "reward": 200, "radio": 22, "nombre": "Titán", "blindado": True,
                     "vidas": 5},
}

# Oleada en la que debuta cada enemigo nuevo
DEBUTS = {10: "Lobo Veloz", 15: "Chamán Goblin", 20: "Caja de Ogros", 25: "Coloso de Piedra",
          30: "Espectro", 35: "Jinete Lobo", 40: "Nigromante", 45: "Dragoncillo", 50: "Titán"}

COLORES_ENEMIGOS = {
    "goblin": (62, 174, 72),
    "orco": (120, 130, 55),
    "golem": (115, 115, 130),
    "boss": (160, 60, 50),
    "lobo": (130, 115, 95),
    "chaman": (95, 65, 140),
    "caja": (155, 115, 62),
    "ogro": (165, 105, 70),
    "coloso": (82, 88, 105),
    "espectro": (185, 205, 235),
    "jinete": (125, 95, 55),
    "nigromante": (55, 48, 70),
    "dragoncillo": (185, 60, 60),
    "titan": (95, 52, 45),
}


# --- SONIDO (pygame.mixer independiente, sonidos sintetizados como el original) ---
class SoundManager:
    def __init__(self):
        self.ok = False
        self.sounds = {}
        try:
            import pygame
            pygame.mixer.init(frequency=44100, size=-16, channels=1, buffer=512)
            self._pygame = pygame
            self._create_sounds()
            self.ok = True
        except Exception:
            pass

    def _create_wave(self, freq_start, freq_end, duration, volume=0.5, tipo="sine"):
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
        return self._pygame.mixer.Sound(buffer=buf)

    def _create_sounds(self):
        self.sounds["shoot"] = self._create_wave(800, 400, 0.08, 0.22)
        self.sounds["canon"] = self._create_wave(220, 70, 0.22, 0.38, tipo="square")
        self.sounds["hit"] = self._create_wave(180, 120, 0.05, 0.28)
        self.sounds["build"] = self._create_wave(320, 580, 0.18, 0.3)
        self.sounds["click"] = self._create_wave(1000, 1000, 0.05, 0.12)
        self.sounds["poison"] = self._create_wave(620, 820, 0.16, 0.3)
        self.sounds["fire"] = self._create_wave(0, 0, 0.4, 0.28, tipo="noise")
        self.sounds["magia"] = self._create_wave(1500, 2100, 0.22, 0.2)
        self.sounds["boss_spawn"] = self._create_wave(100, 50, 1.0, 0.8)
        self.sounds["gold"] = self._create_wave(1180, 1480, 0.1, 0.15)
        self.sounds["buy_upgrade"] = self._create_wave(420, 780, 0.28, 0.4)

    def play(self, nombre):
        if self.ok and nombre in self.sounds:
            try:
                self.sounds[nombre].play()
            except Exception:
                pass


SONIDOS = SoundManager()


# --- CAMINOS ---
class PathBuilder:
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

    @staticmethod
    def generate_random_segment(start, end, keypoints_count=3):
        sx, sy = start
        ex, ey = end
        keypoints = [start]
        for i in range(keypoints_count):
            prog = (i + 1) / (keypoints_count + 1)
            kx = clamp(int(sx + (ex - sx) * prog + random.randint(-15, 15)), 1, GRID_W - 2)
            ky = clamp(int(sy + (ey - sy) * prog + random.randint(-15, 15)), 1, GRID_H - 2)
            keypoints.append((kx, ky))
        keypoints.append(end)
        full = []
        for i in range(len(keypoints) - 1):
            trecho = PathBuilder.connect_grid(keypoints[i], keypoints[i + 1])
            full.extend(trecho[1:] if i > 0 else trecho)
        return full

    @staticmethod
    def generate_infinite_paths(dificultad):
        destino = (GRID_W - 4, GRID_H // 2)
        path1 = PathBuilder.generate_random_segment((0, random.randint(GRID_H // 4, GRID_H * 3 // 4)), destino, keypoints_count=5)
        caminos = [path1]
        if dificultad == "medio":
            m = random.randint(len(path1) // 2, len(path1) - 2)
            tramo = PathBuilder.generate_random_segment((0, random.randint(1, GRID_H - 2)), path1[m], 3)
            caminos.append(tramo + path1[m + 1:])
        if dificultad == "dificil":
            idx_a, idx_b = random.sample(range(len(path1) // 4, len(path1) - 2), 2)
            camino_a = PathBuilder.generate_random_segment((0, random.randint(1, GRID_H // 3)), path1[idx_a], 3) + path1[idx_a + 1:]
            camino_b = PathBuilder.generate_random_segment((0, random.randint(GRID_H * 2 // 3, GRID_H - 2)), path1[idx_b], 3) + path1[idx_b + 1:]
            caminos.extend([camino_a, camino_b])
        return caminos


def create_predefined_paths():
    """Rutas del desierto (nivel 5) del original (40x22) escaladas x3."""
    def esc(p):
        return (p[0] * 3, p[1] * 3)

    def connect(a, b):
        return PathBuilder.connect_grid(a, b)

    final_pt = esc((38, 11))
    mid_pt = esc((25, 11))
    ruta1, ruta2, ruta3 = [], [], []
    for ruta, kps in (
        (ruta1, [esc((0, 4)), esc((10, 4)), esc((15, 8)), mid_pt, final_pt]),
        (ruta2, [esc((0, 11)), esc((10, 11)), mid_pt, final_pt]),
        (ruta3, [esc((0, 17)), esc((10, 17)), esc((15, 14)), mid_pt, final_pt]),
    ):
        for p1, p2 in zip(kps[:-1], kps[1:]):
            tramo = connect(p1, p2)
            ruta.extend(tramo[:-1])
        ruta.append(final_pt)
    return ruta1, ruta2, ruta3


RUTA_1, RUTA_2, RUTA_3 = create_predefined_paths()


def cell_pos(gx, gy, y=0.0):
    return Vec3(gx + 0.5, y, gy + 0.5)


# --- APP ---
app = Ursina(title="Rogue Tower 3D: Master Edition", borderless=False, fullscreen=False,
             development_mode=False, vsync=True)
window.color = C(26, 32, 44)
window.exit_button.visible = False
try:
    window.fps_counter.enabled = False
except Exception:
    pass

Entity.default_shader = SHADER_MUNDO

SKY = Sky(color=C(120, 170, 230))
LUZ_SOL = DirectionalLight(shadows=False, rotation=(55, -35, 0))
LUZ_AMB = AmbientLight(color=color.Color(0.55, 0.55, 0.6, 1))
# Niebla suave para dar sensación de profundidad en el mapa grande
try:
    scene.fog_color = C(150, 190, 235)
    scene.fog_density = 0.0035
except Exception:
    pass


# --- CÁMARA RTS/ORBITAL ---
class CamaraRTS(Entity):
    def __init__(self):
        super().__init__(position=Vec3(GRID_W / 2, 0, GRID_H * 0.25), rotation_y=0)
        self.tilt = Entity(parent=self, rotation_x=55)
        camera.parent = self.tilt
        camera.rotation = Vec3(0, 0, 0)
        camera.fov = 60
        self.dist = 45
        self.dist_objetivo = 45
        self.activa = False
        camera.position = Vec3(0, 0, -self.dist)

    def update(self):
        if not self.activa:
            return
        # Movimiento WASD (y flechas) relativo al giro de la cámara
        mov = (self.forward * (held_keys["w"] + held_keys["up arrow"] - held_keys["s"] - held_keys["down arrow"])
               + self.right * (held_keys["d"] + held_keys["right arrow"] - held_keys["a"] - held_keys["left arrow"]))
        if mov.length() > 0:
            velocidad = self.dist * 0.8 * (2 if held_keys["shift"] else 1)
            self.position += mov.normalized() * velocidad * time.dt
            self.x = clamp(self.x, -5, GRID_W + 5)
            self.z = clamp(self.z, -5, GRID_H + 5)
        # Rotación con clic derecho
        if held_keys["right mouse"]:
            self.rotation_y += mouse.velocity[0] * 250
            self.tilt.rotation_x = clamp(self.tilt.rotation_x - mouse.velocity[1] * 180, 8, 89)
        # Rotación con teclado
        self.rotation_y += (held_keys["e"] - held_keys["q"]) * 70 * time.dt
        # Zoom suave
        self.dist_objetivo = clamp(self.dist_objetivo + (held_keys["f"] - held_keys["r"]) * 40 * time.dt, 8, 90)
        self.dist += (self.dist_objetivo - self.dist) * min(1, time.dt * 8)
        camera.z = -self.dist

    def input(self, key):
        if not self.activa:
            return
        if key == "scroll down":
            self.dist_objetivo = clamp(self.dist_objetivo * 1.12, 8, 90)
        elif key == "scroll up":
            self.dist_objetivo = clamp(self.dist_objetivo * 0.89, 8, 90)


CAMARA = CamaraRTS()


# --- TEXTO FLOTANTE 3D ---
class FloatingText3D(Entity):
    def __init__(self, parent_world, pos, texto, col, crit=False):
        super().__init__(parent=parent_world, position=pos + Vec3(0, 0.4, 0), billboard=True)
        self.t = Text(parent=self, text=texto, color=col, scale=(28 if crit else 18),
                      origin=(0, 0), unlit=True)
        self.life = 55.0

    def step(self, mult):
        self.life -= mult
        self.y += 0.025 * mult
        if self.life < 20:
            self.t.alpha = max(0, self.life / 20)


# --- ENEMIGO ---
class Enemy(Entity):
    def __init__(self, session, tipo, oleada, caminos, path=None, waypoint_index=0, pos=None):
        self.data = TIPOS_ENEMIGOS[tipo]
        self.tipo = tipo
        self.session = session
        self.path = path if path is not None else random.choice(caminos)
        gx, gy = self.path[0]
        super().__init__(parent=session.world, position=cell_pos(gx, gy))
        if pos is not None:
            self.x, self.z = pos
        self.waypoint_index = waypoint_index
        multiplier = 1.0 + oleada * (0.35 if "boss" in tipo else 0.25)
        self.max_health = int(self.data["hp"] * multiplier)
        self.health = self.max_health
        self.speed_base = self.data["vel"] * PX
        self.progress = 0
        self.anim_frame = random.uniform(0, 100)
        self.freeze_timer = 0
        self.poison_stacks = 0
        self.poison_timer = 0
        self.fire_timer = 0
        self.damage_tick = 0
        self.heal_tick = 0
        self._tinte_actual = None
        self._bar_ratio = 1.0
        self.eliminado = False  # True cuando sale de la partida (muere o llega al castillo)
        self._build_body()
        if "boss" in tipo:
            SONIDOS.play("boss_spawn")

    def _build_body(self):
        base = self.tipo.split("_")[0]
        self.base = base
        mult = {"goblin": 1.0, "orco": 1.4, "golem": 1.8, "boss": 3.1, "lobo": 1.1,
                "chaman": 1.15, "caja": 1.9, "ogro": 1.6, "coloso": 2.3, "espectro": 1.3,
                "jinete": 1.25, "nigromante": 1.5, "dragoncillo": 1.4, "titan": 2.7}[base]
        u = 0.34 * mult  # unidad de tamaño del cuerpo
        self.u = u
        col = C(*COLORES_ENEMIGOS[base])
        self.base_color = col
        self.legs, self.arms, self.tintables = [], [], []
        self.pivot = Entity(parent=self)
        self.flota = 0.0
        if base in ("lobo", "jinete"):
            self._cuerpo_lobo(u, col, jinete=(base == "jinete"))
        elif base == "caja":
            self._cuerpo_caja(u, col)
        elif base == "espectro":
            self._cuerpo_espectro(u, col)
        elif base == "dragoncillo":
            self._cuerpo_dragon(u, col)
        else:
            self._cuerpo_humanoide(u, col, base)
        # Barra de vida (billboard)
        self.bar_w = 2.1 * u
        self.bar_pivot = Entity(parent=self, billboard=True, y=self.alto + 0.35)
        if "boss" not in self.tipo:
            self.bar_bg = Entity(parent=self.bar_pivot, model="quad", color=C(40, 0, 0),
                                 scale=(self.bar_w, 0.12), unlit=True)
            self.bar_fill = Entity(parent=self.bar_pivot, model="quad", color=C(60, 220, 60),
                                   scale=(self.bar_w, 0.12), z=-0.01, unlit=True,
                                   origin=(-0.5, 0), x=-self.bar_w / 2)
            self.bar_pivot.enabled = False

    def _cuerpo_humanoide(self, u, col, base):
        piel2 = col.tint(-0.12)
        blindado = bool(self.data.get("blindado")) and base != "boss"
        es_bloque = base in ("golem", "coloso", "titan")
        # Piernas (giran al caminar)
        for s in (-1, 1):
            leg = Entity(parent=self, position=(0.42 * u * s, 0.6 * u, 0))
            Entity(parent=leg, model="cube", color=piel2,
                   scale=(0.32 * u, 0.6 * u, 0.32 * u), y=-0.3 * u)
            self.legs.append(leg)
        cuerpo_y = 1.15 * u
        self.r = cuerpo_y  # punto al que apuntan los proyectiles
        if base == "nigromante":  # túnica
            self.body = Entity(parent=self.pivot, model=Cone(8), color=col,
                               scale=(1.5 * u, 1.9 * u, 1.2 * u), y=0.35 * u)
        else:
            self.body = Entity(parent=self.pivot, model="cube" if es_bloque else "sphere",
                               color=col, scale=(1.5 * u, 1.3 * u, 1.05 * u), y=cuerpo_y)
        self.tintables.append((self.body, 0.0, 1.0))
        if not es_bloque and base != "nigromante":  # barriga más clara
            Entity(parent=self.body, model="sphere", color=col.tint(0.14),
                   scale=(0.72, 0.72, 0.55), position=(0, -0.1, 0.42))
        # Brazos (se balancean)
        for s in (-1, 1):
            arm = Entity(parent=self.pivot, position=(0.82 * u * s, 1.55 * u, 0))
            Entity(parent=arm, model="cube", color=piel2,
                   scale=(0.28 * u, 0.8 * u, 0.28 * u), y=-0.38 * u)
            self.arms.append(arm)
        # Cabeza
        head_y = cuerpo_y + 1.0 * u
        col_cabeza = C(225, 220, 205) if base == "nigromante" else col.tint(0.08)
        self.head = Entity(parent=self.pivot, model="cube" if es_bloque else "sphere",
                           color=col_cabeza, scale=(0.82 * u, 0.78 * u, 0.82 * u), y=head_y)
        self.tintables.append((self.head, 0.08, 1.0))
        # Ojos
        ojo_col = C(255, 80, 60) if base in ("boss", "titan", "nigromante") else C(240, 255, 180)
        for s in (-1, 1):
            Entity(parent=self.head, model="sphere", color=ojo_col, unlit=True,
                   scale=0.2, position=(0.26 * s, 0.12, 0.44))
        # Rasgos por tipo
        if base in ("goblin", "chaman"):
            for s in (-1, 1):  # orejas puntiagudas
                Entity(parent=self.head, model=Cone(4), color=piel2, rotation_z=-72 * s,
                       scale=(0.3, 0.75, 0.16), position=(0.6 * s, 0.15, 0))
            Entity(parent=self.head, model=Cone(4), color=piel2,  # nariz
                   rotation_x=90, scale=(0.16, 0.35, 0.16), position=(0, -0.05, 0.5))
        elif base in ("orco", "boss", "ogro"):
            for s in (-1, 1):  # colmillos
                Entity(parent=self.head, model="cube", color=C(240, 235, 210),
                       scale=(0.1, 0.24, 0.1), position=(0.2 * s, -0.34, 0.42))
        elif es_bloque:
            for s in (-1, 1):  # hombreras de roca
                Entity(parent=self.pivot, model="cube", color=piel2,
                       scale=(0.5 * u, 0.4 * u, 0.5 * u), position=(0.85 * u * s, 1.7 * u, 0))
            if base in ("coloso", "titan"):  # pinchos
                for s in (-1, 1):
                    Entity(parent=self.pivot, model=Cone(4), color=piel2.tint(-0.08),
                           scale=(0.3 * u, 0.55 * u, 0.3 * u), position=(0.85 * u * s, 2.0 * u, 0))
        if base == "chaman":  # capucha y bastón con orbe curativo
            Entity(parent=self.head, model=Cone(6), color=C(95, 65, 140),
                   scale=(1.25, 0.95, 1.25), y=0.3)
            baston = Entity(parent=self.arms[1], model="cube", color=C(90, 60, 30),
                            scale=(0.1, 1.6 * u, 0.1), y=-0.3 * u, z=0.15 * u)
            Entity(parent=baston, model="sphere", color=C(120, 255, 140), unlit=True,
                   scale=(2.2, 0.14, 2.2), y=0.62)
        if base == "nigromante":  # bastón con orbe oscuro
            baston = Entity(parent=self.arms[1], model="cube", color=C(60, 45, 60),
                            scale=(0.1, 1.7 * u, 0.1), y=-0.3 * u, z=0.15 * u)
            Entity(parent=baston, model="sphere", color=C(200, 90, 255), unlit=True,
                   scale=(2.2, 0.13, 2.2), y=0.62)
        if blindado:  # casco y peto
            Entity(parent=self.head, model=Cone(6), color=C(150, 150, 165),
                   scale=(1.2, 0.75, 1.2), y=0.35)
            Entity(parent=self.pivot, model="cube", color=C(140, 140, 155),
                   scale=(1.56 * u, 0.6 * u, 1.12 * u), y=cuerpo_y + 0.18 * u)
        if base == "boss":  # corona
            Entity(parent=self.head, model=Cone(8), color=COLORS["oro"], unlit=True,
                   scale=(0.72, 0.55, 0.72), y=0.48)
        self.alto = head_y + 0.8 * u

    def _cuerpo_lobo(self, u, col, jinete=False):
        piel2 = col.tint(-0.12)
        for i, (sx, sz) in enumerate(((-0.5, -0.7), (0.5, -0.7), (-0.5, 0.7), (0.5, 0.7))):
            leg = Entity(parent=self, position=(sx * u, 0.55 * u, sz * u))
            Entity(parent=leg, model="cube", color=piel2,
                   scale=(0.24 * u, 0.55 * u, 0.24 * u), y=-0.28 * u)
            self.legs.append(leg)
        cuerpo_y = 0.85 * u
        self.r = cuerpo_y
        self.body = Entity(parent=self.pivot, model="sphere", color=col,
                           scale=(1.1 * u, 0.9 * u, 2.2 * u), y=cuerpo_y)
        self.tintables.append((self.body, 0.0, 1.0))
        self.head = Entity(parent=self.pivot, model="sphere", color=col.tint(0.08),
                           scale=(0.65 * u, 0.6 * u, 0.85 * u), y=cuerpo_y + 0.35 * u, z=1.15 * u)
        self.tintables.append((self.head, 0.08, 1.0))
        Entity(parent=self.head, model=Cone(4), color=piel2, rotation_x=90,  # hocico
               scale=(0.35, 0.5, 0.3), position=(0, -0.1, 0.5))
        for s in (-1, 1):  # orejas y ojos
            Entity(parent=self.head, model=Cone(4), color=piel2, scale=(0.22, 0.5, 0.16),
                   position=(0.3 * s, 0.45, -0.1))
            Entity(parent=self.head, model="sphere", color=C(255, 220, 100), unlit=True,
                   scale=0.16, position=(0.26 * s, 0.15, 0.42))
        Entity(parent=self.pivot, model=Cone(4), color=piel2, rotation_x=-60,  # cola
               scale=(0.25 * u, 1.0 * u, 0.25 * u), position=(0, cuerpo_y + 0.3 * u, -1.2 * u))
        self.alto = cuerpo_y + 1.0 * u
        if jinete:  # orco montado encima
            verde = C(120, 130, 55)
            torso = Entity(parent=self.pivot, model="sphere", color=verde,
                           scale=(0.75 * u, 0.85 * u, 0.6 * u), y=cuerpo_y + 0.85 * u, z=-0.2 * u)
            self.tintables.append((torso, 0.0, 1.0))
            cab = Entity(parent=self.pivot, model="sphere", color=verde.tint(0.08),
                         scale=0.5 * u, y=cuerpo_y + 1.5 * u, z=-0.2 * u)
            self.tintables.append((cab, 0.08, 1.0))
            Entity(parent=cab, model=Cone(6), color=C(150, 150, 165), scale=(1.2, 0.8, 1.2), y=0.3)
            self.alto = cuerpo_y + 2.0 * u

    def _cuerpo_caja(self, u, col):
        lado = 2.0 * u
        cy = lado * 0.55 + 0.05
        self.r = cy
        self.body = Entity(parent=self.pivot, model="cube", color=col,
                           scale=(lado, lado * 1.1, lado), y=cy)
        self.tintables.append((self.body, 0.0, 1.0))
        for k in (-0.38, 0.38):  # listones de madera
            Entity(parent=self.body, model="cube", color=col.tint(-0.25), scale=(1.05, 0.12, 1.05), y=k)
        # Ranura oscura con los ojos de los dos ogros asomando
        Entity(parent=self.body, model="cube", color=C(22, 15, 8), scale=(0.75, 0.18, 1.02), y=0.12)
        for sx in (-0.3, -0.14, 0.14, 0.3):
            Entity(parent=self.body, model="sphere", color=C(255, 90, 50), unlit=True,
                   scale=0.08, position=(sx, 0.12, 0.52))
        self.alto = cy + lado * 0.65

    def _cuerpo_espectro(self, u, col):
        self.flota = 0.5
        cy = 0.9 * u
        self.r = self.flota + cy
        self.body = Entity(parent=self.pivot, model="sphere", color=col,
                           scale=(1.3 * u, 1.5 * u, 1.3 * u), y=cy)
        self.tintables.append((self.body, 0.0, 0.68))
        cola = Entity(parent=self.pivot, model=Cone(6), color=col.tint(-0.05), rotation_x=180,
                      scale=(1.0 * u, 1.3 * u, 1.0 * u), y=cy - 1.2 * u)
        self.tintables.append((cola, -0.05, 0.45))
        for s in (-1, 1):  # cuencas oscuras
            Entity(parent=self.body, model="sphere", color=C(25, 30, 70), unlit=True,
                   scale=0.2, position=(0.24 * s, 0.15, 0.42))
        self.alto = self.flota + cy + 1.0 * u

    def _cuerpo_dragon(self, u, col):
        piel2 = col.tint(-0.12)
        self.flota = 1.1
        cy = 0.6 * u
        self.r = self.flota + cy
        self.body = Entity(parent=self.pivot, model="sphere", color=col,
                           scale=(1.0 * u, 0.9 * u, 2.0 * u), y=cy)
        self.tintables.append((self.body, 0.0, 1.0))
        self.head = Entity(parent=self.pivot, model="sphere", color=col.tint(0.08),
                           scale=(0.6 * u, 0.55 * u, 0.75 * u), y=cy + 0.3 * u, z=1.1 * u)
        self.tintables.append((self.head, 0.08, 1.0))
        Entity(parent=self.head, model=Cone(4), color=piel2, rotation_x=90,  # morro
               scale=(0.35, 0.55, 0.3), position=(0, -0.08, 0.5))
        for s in (-1, 1):
            Entity(parent=self.head, model="sphere", color=C(255, 230, 120), unlit=True,
                   scale=0.16, position=(0.24 * s, 0.15, 0.4))
        Entity(parent=self.pivot, model=Cone(4), color=piel2, rotation_x=-75,  # cola
               scale=(0.22 * u, 1.4 * u, 0.22 * u), position=(0, cy + 0.2 * u, -1.3 * u))
        self.alas = []
        for s in (-1, 1):  # alas que aletean
            ala = Entity(parent=self.pivot, position=(0.3 * u * s, cy + 0.35 * u, 0))
            Entity(parent=ala, model="cube", color=piel2,
                   scale=(1.8 * u, 0.07 * u, 0.95 * u), x=0.9 * u * s)
            Entity(parent=ala, model="cube", color=piel2.tint(-0.06),
                   scale=(0.9 * u, 0.09 * u, 0.5 * u), x=1.5 * u * s, z=0.15 * u)
            self.alas.append(ala)
        self.alto = self.flota + cy + 1.0 * u

    def is_dead(self):
        return self.health <= 0

    def step(self, mult):
        self.anim_frame += 1 * mult
        self.damage_tick += 1 * mult
        s = self.session
        if self.damage_tick >= 60:
            self.damage_tick = 0
            if self.poison_timer > 0:
                dmg = 2 * self.poison_stacks
                if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 1:
                    dmg += 2
                if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 3:
                    dmg += 2
                self.health -= dmg
                s.add_text(self.position, str(dmg), C(100, 255, 100))
                self.poison_timer -= 60
                if self.poison_timer <= 0:
                    self.poison_stacks = 0  # el veneno terminó: no acumular para siempre
            if self.fire_timer > 0:
                self.health -= 5
                s.add_text(self.position, "5", C(255, 150, 0))
                self.fire_timer -= 60
        speed = self.speed_base * mult
        if self.freeze_timer > 0:
            speed *= 0.45
            self.freeze_timer -= 1 * mult
        # Animación de caminar (a mitad de frecuencia: mismo aspecto, mitad de coste)
        if int(self.anim_frame) & 1 == 0:
            swing = math.sin(self.anim_frame * 0.28) * 30
            for i, leg in enumerate(self.legs):
                leg.rotation_x = swing * (1 if i % 3 == 0 else -1)
            for i, arm in enumerate(self.arms):
                arm.rotation_x = swing * (-0.7 if i == 0 else 0.7)
            if self.flota:
                self.pivot.y = self.flota + math.sin(self.anim_frame * 0.14) * 0.14
            else:
                self.pivot.y = abs(math.sin(self.anim_frame * 0.28)) * 0.1 * self.u
            if self.base == "caja":  # la caja se bambolea al arrastrarse
                self.pivot.rotation_z = math.sin(self.anim_frame * 0.14) * 5
            if getattr(self, "alas", None):  # aleteo del dragoncillo
                f = math.sin(self.anim_frame * 0.45) * 32
                self.alas[0].rotation_z = -20 - f
                self.alas[1].rotation_z = 20 + f
        # Aura curativa del chamán
        if self.data.get("cura"):
            self.heal_tick += mult
            if self.heal_tick >= 180:
                self.heal_tick = 0
                curados = 0
                for e in s.enemies:
                    if e is not self and not e.is_dead() and e.health < e.max_health:
                        dx, dz = e.x - self.x, e.z - self.z
                        if dx * dx + dz * dz < 3.5 ** 2:
                            e.health = min(e.max_health, e.health + self.data["cura"])
                            curados += 1
                if curados:
                    s.add_text(self.position + Vec3(0, self.alto, 0),
                               f"+{self.data['cura']}", C(120, 255, 120))
                    s.add_burst(self.position + Vec3(0, self.r, 0), C(120, 255, 120), 4)
        # Tintado por estados (solo se aplica cuando el estado CAMBIA)
        if self.freeze_timer > 0:
            estado = "hielo"
        elif self.fire_timer > 0:
            estado = "fuego"
        elif self.poison_timer > 0:
            estado = "veneno"
        else:
            estado = None
        if estado != self._tinte_actual:
            self._tinte_actual = estado
            tinte = {"hielo": C(140, 200, 255), "fuego": C(255, 150, 90),
                     "veneno": C(150, 255, 130)}.get(estado)
            for parte, delta, alfa in self.tintables:
                c = (tinte or self.base_color).tint(delta)
                parte.color = color.Color(c.r, c.g, c.b, alfa)
        # Movimiento por waypoints
        if self.waypoint_index < len(self.path) - 1:
            target = cell_pos(*self.path[self.waypoint_index + 1])
            dx = target.x - self.x
            dz = target.z - self.z
            dist = math.sqrt(dx * dx + dz * dz)
            self.progress = self.waypoint_index * 1000 + (1000 - dist * 32)
            if dist < speed or dist == 0:
                self.position = target
                self.waypoint_index += 1
            else:
                self.x += dx / dist * speed
                self.z += dz / dist * speed
                self.rotation_y = math.degrees(math.atan2(dx, dz))
            return False
        return True

    def refresh_bar(self):
        if "boss" in self.tipo or self.health >= self.max_health:
            return
        ratio = max(0.0, self.health / self.max_health)
        if abs(ratio - self._bar_ratio) < 0.01:  # solo actualizar si cambió
            return
        self._bar_ratio = ratio
        self.bar_pivot.enabled = True
        self.bar_fill.scale_x = self.bar_w * ratio
        self.bar_fill.color = (C(60, 220, 60) if ratio > 0.5 else
                               C(230, 200, 40) if ratio > 0.25 else C(230, 60, 40))


# --- TORRE ---
class Tower(Entity):
    def __init__(self, session, gx, gy, tipo):
        self.alt = session.alturas.get((gx, gy), 0)  # nivel de altura de la celda
        super().__init__(parent=session.world, position=cell_pos(gx, gy, self.alt * ALTURA_PASO))
        self.session = session
        self.gx, self.gy = gx, gy
        self.tipo = tipo
        self.stats = TIPOS_TORRES[tipo]
        self.level = 1
        self.timer = 0
        self.produccion = self.stats.get("produce", (None, 0))[1]
        alm = self.stats.get("almacena")
        if alm:
            if alm[0] == "oro":
                session.cap_oro += alm[1]
            else:
                session.cap_mana += alm[1]
        self._apply_global_improvements()
        self._build_body()
        self.collider = BoxCollider(self, center=Vec3(0, 0.7, 0), size=Vec3(0.9, 1.6, 0.9))
        self.on_click = self._clicked
        SONIDOS.play("build")

    def _clicked(self):
        self.session.select_tower(self)

    def _apply_global_improvements(self):
        boost = 1.0 + 0.10 * PERFIL_JUGADOR["mejoras"]["dano"]
        if PERFIL_JUGADOR["mejoras"]["dano"] == 3:
            boost = 1.40
        self.damage = int(self.stats["daño"] * boost)
        # Bonus de altura: +1 de rango por cada nivel de altura de la celda
        self.range = self.stats["rango"] * PX + (self.alt if self.stats["rango"] > 0 else 0)
        self.cooldown = self.stats["cooldown"]
        if self.tipo == "fuego":
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 1:
                self.damage += 10
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 2:
                self.range += 20 * PX
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 3:
                self.damage += 20
        elif self.tipo == "magia":
            if PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 1:
                self.damage += 15
            if PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 2:
                self.cooldown = max(5, int(self.cooldown * 0.9))
        self.range_sq = self.range * self.range

    def _build_body(self):
        d = self.stats
        top = C(*d["color_top"])
        side = C(*d["color_side"])
        w = d["ancho"] * PX + 0.35
        h = d["altura"] * PX + 0.15
        self.h = h
        Entity(parent=self, model=Cylinder(10), color=side.tint(-0.15), scale=(w + 0.35, 0.14, w + 0.35))
        self.cuerpo = Entity(parent=self, model=Cylinder(10), color=side, scale=(w, h, w), y=0.1)
        Entity(parent=self, model=Cylinder(10), color=top.tint(-0.1), scale=(w + 0.16, 0.1, w + 0.16), y=h + 0.08)
        # Detalle superior según tipo
        ty = h + 0.15
        if self.tipo == "arquera":
            Entity(parent=self, model=Cone(6), color=C(124, 72, 42), scale=(w + 0.3, 0.55, w + 0.3), y=ty)
        elif self.tipo == "canon":
            Entity(parent=self, model="cube", color=C(35, 35, 42), scale=(0.22, 0.22, 0.75), y=ty + 0.1, z=0.2)
        elif self.tipo == "hielo":
            Entity(parent=self, model=Cone(6), color=C(210, 250, 255), scale=(0.45, 0.75, 0.45), y=ty, unlit=True)
        elif self.tipo == "veneno":
            Entity(parent=self, model="sphere", color=C(70, 255, 110), scale=0.4, y=ty + 0.15, unlit=True)
        elif self.tipo == "fuego":
            Entity(parent=self, model=Cone(8), color=C(255, 120, 20), scale=(0.4, 0.7, 0.4), y=ty, unlit=True)
        elif self.tipo == "magia":
            self.orbe = Entity(parent=self, model="sphere", color=C(220, 140, 255), scale=0.42, y=ty + 0.3, unlit=True)
        elif self.tipo == "mina":
            Entity(parent=self, model=Cone(6), color=C(255, 215, 80), scale=(0.52, 0.35, 0.52), y=ty, unlit=True)
            Entity(parent=self, model="cube", color=C(120, 90, 50), scale=(0.14, 0.55, 0.14),
                   y=ty + 0.22, rotation_z=38)
        elif self.tipo == "pozo":
            self.orbe = Entity(parent=self, model="sphere", color=C(120, 220, 255), scale=0.4, y=ty + 0.3, unlit=True)
        elif self.tipo == "alm_oro":
            Entity(parent=self, model="cube", color=C(120, 85, 45), scale=(0.62, 0.3, 0.45), y=ty)
            Entity(parent=self, model="cube", color=C(255, 210, 90), scale=(0.64, 0.08, 0.47), y=ty, unlit=True)
        elif self.tipo == "alm_mana":
            Entity(parent=self, model=Cylinder(10), color=C(90, 70, 170), scale=(0.5, 0.45, 0.5), y=ty - 0.15)
            Entity(parent=self, model="cube", color=C(160, 210, 255), scale=(0.54, 0.06, 0.54),
                   y=ty + 0.05, unlit=True)
        self.pips = Entity(parent=self, y=h + 0.25)
        # Aro de rango
        self.aro = Entity(parent=self, model="circle", rotation_x=90, y=0.06,
                          scale=max(self.range * 2, 1.2), color=C(255, 235, 130, 55), unlit=True,
                          enabled=False, double_sided=True)

    def upgrade_cost(self):
        return int(self.stats["costo"] * (0.8 * self.level))

    def upgrade(self):
        self.level += 1
        if self.stats.get("produce"):
            # Generadores: más producción y algo más rápidos
            self.produccion = int(self.produccion * 1.5 + 0.5)
            self.cooldown = max(30, int(self.cooldown * 0.92))
        elif self.stats.get("almacena"):
            # Almacenes: +50% de la capacidad base por nivel
            rec, cant = self.stats["almacena"]
            if rec == "oro":
                self.session.cap_oro += cant // 2
            else:
                self.session.cap_mana += cant // 2
        else:
            self.damage = int(self.damage * 1.25)
            self.cooldown = max(5, int(self.cooldown * 0.95))
            self.range = self.range * 1.05
            self.range_sq = self.range * self.range
            self.aro.scale = self.range * 2
        self.cuerpo.scale_y = self.h + self.level * 0.06
        ang = (self.level - 2) * 0.8
        Entity(parent=self.pips, model="sphere", color=COLORS["oro"], unlit=True, scale=0.12,
               position=(math.cos(ang) * 0.3, 0, math.sin(ang) * 0.3))
        SONIDOS.play("build")

    def can_attack(self, enemy):
        dx = enemy.x - self.x
        dz = enemy.z - self.z
        return dx * dx + dz * dz <= self.range_sq

    def _producir(self, recurso):
        s = self.session
        arriba = Vec3(0, self.h + 0.6, 0)
        if recurso == "oro":
            gan = max(0, min(self.produccion, s.cap_oro - s.money))
            if gan:
                s.money += gan
                s.add_text(self.position + arriba, f"+${gan}", COLORS["oro"])
        else:
            gan = max(0, min(self.produccion, s.cap_mana - s.mana))
            if gan:
                s.mana += gan
                s.add_text(self.position + arriba, f"+{gan}", C(120, 200, 255))

    def step(self):
        if self.tipo in ("magia", "pozo") and hasattr(self, "orbe"):
            self.orbe.y = self.h + 0.45 + math.sin(time.time() * 3) * 0.08
        if self.stats.get("almacena"):
            return
        if self.timer > 0:
            self.timer -= 1
            return
        prod = self.stats.get("produce")
        if prod:
            self._producir(prod[0])
            self.timer = self.cooldown
            return
        s = self.session
        targets = [e for e in s.enemies if self.can_attack(e)]
        if not targets:
            self.timer = 8  # sin objetivos: reintentar en unos ticks (ahorra CPU)
            return
        target = max(targets, key=lambda e: e.progress)
        origen = self.position + Vec3(0, self.h + 0.3, 0)
        s.projectiles.append(Projectile(s, origen, target, self.damage, self.tipo))
        self.timer = self.cooldown
        SONIDOS.play({"canon": "canon", "veneno": "poison", "fuego": "fire", "magia": "magia"}.get(self.tipo, "shoot"))


# --- PROYECTIL ---
COLORES_PROYECTIL = {
    "hielo": C(140, 230, 255), "veneno": C(100, 255, 100),
    "fuego": C(255, 130, 0), "magia": C(255, 100, 255),
    "canon": C(255, 120, 90),
}


class Projectile(Entity):
    def __init__(self, session, pos, target, damage, tipo):
        col = COLORES_PROYECTIL.get(tipo, C(255, 255, 180))
        super().__init__(parent=session.world, model="sphere", color=col, unlit=True,
                         scale=0.22 if tipo == "magia" else 0.16, position=pos)
        self.session = session
        self.target = target
        self.damage = damage
        self.tipo = tipo
        self.col = col
        self.active = True
        self.speed = (16 if tipo == "magia" else 12) * PX

    def step(self, mult):
        if not self.active or self.target.eliminado or self.target.is_dead():
            self.active = False
            return
        objetivo = self.target.position + Vec3(0, self.target.r, 0)
        delta = objetivo - self.position
        dist = delta.length()
        paso = self.speed * mult
        if dist < paso or dist == 0:
            self._hit()
            self.active = False
            return
        self.position += delta / dist * paso

    def _hit(self):
        s = self.session
        t = self.target
        t.health -= self.damage
        heavy = self.tipo in ("canon", "magia")
        s.add_text(t.position, str(self.damage), self.col, crit=heavy)
        s.add_burst(t.position + Vec3(0, t.r, 0), self.col, 5 if heavy else 2)
        inmune = t.data.get("inmune", ())
        if self.tipo == "hielo" and "hielo" not in inmune:
            t.freeze_timer = 90
        elif self.tipo == "veneno" and "veneno" not in inmune:
            t.poison_stacks += 1
            t.poison_timer = 300 + (120 if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 2 else 0)
        elif self.tipo == "fuego" and "fuego" not in inmune:
            t.fire_timer = 180
        if self.tipo == "magia" and PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 3:
            for e in s.enemies:
                if e is not t:
                    dx, dz = e.x - t.x, e.z - t.z
                    if dx * dx + dz * dz < (80 * PX) ** 2:
                        splash = int(self.damage * 0.5)
                        e.health -= splash
                        s.add_text(e.position, str(splash), C(200, 50, 200))
        SONIDOS.play("hit")


# --- SESIÓN DE JUEGO ---
class GameSession(Entity):
    def __init__(self, modo, max_waves=None, nivel=1, dificultad_infinita="facil"):
        super().__init__()
        self.modo = modo
        self.max_waves = max_waves
        self.nivel = nivel
        self.dificultad = dificultad_infinita
        self.world = Entity()          # raíz de todo lo 3D de la partida
        self.selected_tower = None
        self._build_map()
        self._reset_state()
        self.ui = GameUI(self)
        CAMARA.activa = True
        CAMARA.position = Vec3(GRID_W / 2, 0, GRID_H * 0.3)
        CAMARA.rotation_y = 0
        CAMARA.tilt.rotation_x = 55
        CAMARA.dist_objetivo = 45
        self.start_wave()

    # -- construcción del mundo --
    def _build_map(self):
        self.es_desierto = self.modo == "campana" and self.nivel == 5
        if self.modo == "infinito":
            self.paths = PathBuilder.generate_infinite_paths(self.dificultad)
        elif self.es_desierto:
            self.paths = [RUTA_1, RUTA_2, RUTA_3]
        else:
            self.paths = niveles.construir_caminos(self.nivel, PathBuilder.connect_grid, escala=3)
        self.path_cells = {cell for path in self.paths for cell in path}
        # Celdas ocupadas por los castillos (plataforma de ~5.6x5.6 alrededor de cada meta)
        self.castle_cells = {(mx + ox, my + oy) for (mx, my) in {p[-1] for p in self.paths}
                             for ox in range(-3, 4) for oy in range(-3, 4)}

        if self.es_desierto:
            suelo_col, suelo_col2, camino_col = C(237, 201, 175), C(210, 180, 140), C(180, 150, 120)
        elif self.modo == "campana" and self.nivel in niveles.NIVELES:
            suelo_col, suelo_col2, camino_col = (C(*rgb) for rgb in niveles.NIVELES[self.nivel]["paleta"])
        else:
            suelo_col, suelo_col2, camino_col = C(58, 163, 68), C(45, 135, 55), C(194, 178, 128)

        # Alturas del terreno: camino a nivel 0, resto entre 0 y 5
        self.alturas = self._generar_alturas()
        # Collider plano invisible para detectar el ratón (la celda exacta se refina por altura)
        self.ground = Entity(parent=self.world, model="plane", collider="box", visible=False,
                             scale=(GRID_W, 1, GRID_H), position=(GRID_W / 2, 0, GRID_H / 2))
        # Terreno: una única malla con mesetas y paredes entre niveles
        Entity(parent=self.world, model=self._mesh_terreno(suelo_col, suelo_col2),
               shader=SHADER_MUNDO, double_sided=True)
        # Camino: una única malla (siempre a nivel 0)
        Entity(parent=self.world, model=self._mesh_de_celdas(sorted(self.path_cells), 0.02, camino_col, 0.06),
               shader=SHADER_MUNDO, double_sided=True)

        # Decoración: árboles o cactus (entidades simples, sin combine para no frenar la carga)
        goal = self.paths[0][-1]
        deco = Entity(parent=self.world)
        self.deco_cells = set()
        for _ in range(110):
            dx = random.randint(1, GRID_W - 2)
            dy = random.randint(1, GRID_H - 2)
            if (dx, dy) in self.path_cells or (dx, dy) in self.deco_cells:
                continue
            if abs(dx - goal[0]) < 4 and abs(dy - goal[1]) < 4:
                continue
            self.deco_cells.add((dx, dy))
            p = cell_pos(dx, dy, self.alturas.get((dx, dy), 0) * ALTURA_PASO)
            if self.es_desierto:
                Entity(parent=deco, model="cube", position=p + Vec3(0, 0.5, 0),
                       scale=(0.28, 1.1, 0.28), color=C(46, 139, 87))
                Entity(parent=deco, model="cube", position=p + Vec3(0.3, 0.75, 0),
                       scale=(0.34, 0.5, 0.16), color=C(52, 150, 95))
            else:
                alto = random.uniform(0.8, 1.4)
                Entity(parent=deco, model="cube", position=p + Vec3(0, alto / 2, 0),
                       scale=(0.22, alto, 0.22), color=C(101, 67, 33))
                Entity(parent=deco, model="sphere", position=p + Vec3(0, alto + 0.35, 0),
                       scale=random.uniform(0.9, 1.3), color=C(34, 100 + random.randint(-15, 25), 34))
        # Fusionar toda la decoración en una sola entidad (muchas menos llamadas por frame)
        deco.combine()
        deco.shader = SHADER_MUNDO

        # Océano alrededor del mapa
        agua = C(40, 95, 155) if not self.es_desierto else C(150, 120, 85)
        Entity(parent=self.world, model="plane", scale=900,
               position=(GRID_W / 2, -0.35, GRID_H / 2), color=agua)
        # Borde del mapa (acantilado)
        for (px, pz, sx, sz) in ((GRID_W / 2, -0.15, GRID_W + 0.6, 0.6), (GRID_W / 2, GRID_H + 0.15, GRID_W + 0.6, 0.6),
                                 (-0.15, GRID_H / 2, 0.6, GRID_H + 0.6), (GRID_W + 0.15, GRID_H / 2, 0.6, GRID_H + 0.6)):
            Entity(parent=self.world, model="cube", position=(px, -0.25, pz),
                   scale=(sx, 0.5, sz), color=C(90, 70, 50))
        # Castillo al final de CADA camino
        metas = []
        for path in self.paths:
            g = path[-1]
            if g not in metas:
                metas.append(g)
        for g in metas:
            self._build_castle(cell_pos(*g))
        # Portales de aparición
        for path in self.paths:
            self._build_portal(cell_pos(*path[0]))

    def _generar_alturas(self):
        """Mapa de alturas 0..5 con colinas suaves; el camino y los castillos a nivel 0."""
        paso = 9
        coarse = {}
        for cx in range(GRID_W // paso + 3):
            for cy in range(GRID_H // paso + 3):
                coarse[(cx, cy)] = random.uniform(-1.5, 6.5)
        alturas = {}
        for gx in range(GRID_W):
            for gy in range(GRID_H):
                fx, fy = gx / paso, gy / paso
                x0, y0 = int(fx), int(fy)
                tx, ty = fx - x0, fy - y0
                a = coarse[(x0, y0)]
                b = coarse[(x0 + 1, y0)]
                c = coarse[(x0, y0 + 1)]
                d = coarse[(x0 + 1, y0 + 1)]
                v = (a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty
                alturas[(gx, gy)] = int(clamp(round(v), 0, 5))
        for cell in self.path_cells:
            alturas[cell] = 0
        # Aplanar la zona de cada castillo
        for path in self.paths:
            mx, my = path[-1]
            for ox in range(-3, 4):
                for oy in range(-3, 4):
                    if (mx + ox, my + oy) in alturas:
                        alturas[(mx + ox, my + oy)] = 0
        return alturas

    def _mesh_terreno(self, col_a, col_b):
        """Malla del terreno: un quad por celda a su altura + paredes hacia vecinos más bajos."""
        P = ALTURA_PASO
        roca = C(155, 143, 120) if not self.es_desierto else C(205, 170, 128)
        pared_base = C(110, 85, 58) if not self.es_desierto else C(178, 142, 100)
        verts, tris, cols, norms = [], [], [], []

        def quad(v1, v2, v3, v4, ccol, n):
            b = len(verts)
            verts.extend([v1, v2, v3, v4])
            tris.extend([(b, b + 2, b + 1), (b, b + 3, b + 2)])
            cols.extend([ccol] * 4)
            norms.extend([n] * 4)

        def mezcla(a, b, t):
            return color.Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t,
                               a.b + (b.b - a.b) * t, 1)

        for (gx, gy), h in self.alturas.items():
            y = h * P
            base = col_a if (gx + gy) % 2 == 0 else col_b
            top = mezcla(base, roca, h / 5 * 0.55)
            quad((gx, y, gy), (gx + 1, y, gy), (gx + 1, y, gy + 1), (gx, y, gy + 1), top, (0, 1, 0))
            # Paredes hacia vecinos más bajos (el borde del mapa cuenta como nivel 0)
            for (nx, ny, n) in ((gx - 1, gy, (-1, 0, 0)), (gx + 1, gy, (1, 0, 0)),
                                (gx, gy - 1, (0, 0, -1)), (gx, gy + 1, (0, 0, 1))):
                hn = self.alturas.get((nx, ny), 0)
                if hn >= h:
                    continue
                y0 = hn * P
                pc = mezcla(pared_base, roca, h / 5 * 0.3).tint(random.uniform(-0.04, 0.04))
                if n[0] == -1:
                    quad((gx, y0, gy), (gx, y0, gy + 1), (gx, y, gy + 1), (gx, y, gy), pc, n)
                elif n[0] == 1:
                    quad((gx + 1, y0, gy), (gx + 1, y0, gy + 1), (gx + 1, y, gy + 1), (gx + 1, y, gy), pc, n)
                elif n[2] == -1:
                    quad((gx, y0, gy), (gx + 1, y0, gy), (gx + 1, y, gy), (gx, y, gy), pc, n)
                else:
                    quad((gx, y0, gy + 1), (gx + 1, y0, gy + 1), (gx + 1, y, gy + 1), (gx, y, gy + 1), pc, n)
        return Mesh(vertices=verts, triangles=tris, colors=cols, normals=norms, mode="triangle")

    @staticmethod
    def _mesh_de_celdas(celdas, y, col, variacion=0.05):
        """Construye una malla plana con un quad por celda (rápido y un solo draw call)."""
        verts, tris, cols, norms = [], [], [], []
        for (gx, gy) in celdas:
            b = len(verts)
            verts += [(gx, y, gy), (gx + 1, y, gy), (gx + 1, y, gy + 1), (gx, y, gy + 1)]
            tris += [(b, b + 2, b + 1), (b, b + 3, b + 2)]
            c = col.tint(random.uniform(-variacion, variacion)) if variacion else col
            cols += [c] * 4
            norms += [(0, 1, 0)] * 4
        return Mesh(vertices=verts, triangles=tris, colors=cols, normals=norms, mode="triangle")

    def _build_castle(self, p):
        """Castillo estilo el original: torreones en las esquinas, murallas,
        torreón central con tejado, puerta de madera y estandartes."""
        piedra, piedra_c, techo = C(100, 100, 110), C(135, 135, 148), C(185, 40, 40)
        madera = C(101, 67, 33)
        cast = Entity(parent=self.world)
        # Plataforma
        Entity(parent=cast, model="cube", position=p + Vec3(0, 0.12, 0),
               scale=(5.6, 0.24, 5.6), color=piedra.tint(-0.12))
        # Murallas
        for (ox, oz, sx, sz) in ((0, -2.4, 4.6, 0.55), (0, 2.4, 4.6, 0.55),
                                 (-2.4, 0, 0.55, 4.6), (2.4, 0, 0.55, 4.6)):
            Entity(parent=cast, model="cube", position=p + Vec3(ox, 1.0, oz),
                   scale=(sx, 1.9, sz), color=piedra)
            # Almenas
            n = 5
            for k in range(n):
                f = (k / (n - 1) - 0.5) * (sx - 0.5 if sx > sz else 0)
                fz = (k / (n - 1) - 0.5) * (sz - 0.5 if sz > sx else 0)
                Entity(parent=cast, model="cube", position=p + Vec3(ox + f, 2.1, oz + fz),
                       scale=(0.32, 0.32, 0.32), color=piedra_c)
        # Torreones de esquina con tejado y estandarte
        for sx in (-2.4, 2.4):
            for sz in (-2.4, 2.4):
                Entity(parent=cast, model=Cylinder(10), position=p + Vec3(sx, 0, sz),
                       scale=(1.25, 3.1, 1.25), color=piedra_c)
                Entity(parent=cast, model=Cone(8), position=p + Vec3(sx, 3.1, sz),
                       scale=(1.55, 1.1, 1.55), color=techo)
                Entity(parent=cast, model="cube", position=p + Vec3(sx, 4.5, sz),
                       scale=(0.07, 0.9, 0.07), color=madera)
                Entity(parent=self.world, model="quad", position=p + Vec3(sx + 0.32, 4.62, sz),
                       scale=(0.55, 0.34), color=C(200, 45, 45), unlit=True, double_sided=True)
        # Torreón central
        Entity(parent=cast, model=Cylinder(10), position=p, scale=(2.0, 4.4, 2.0), color=piedra)
        Entity(parent=cast, model=Cone(8), position=p + Vec3(0, 4.4, 0), scale=(2.5, 1.6, 2.5), color=techo)
        Entity(parent=cast, model="cube", position=p + Vec3(0, 6.2, 0), scale=(0.08, 1.0, 0.08), color=madera)
        Entity(parent=self.world, model="quad", position=p + Vec3(0.4, 6.35, 0), scale=(0.7, 0.42),
               color=COLORS["oro"], unlit=True, double_sided=True)
        # Ventanas del torreón
        for ang in (0, 90, 180, 270):
            rad = math.radians(ang)
            Entity(parent=self.world, model="quad", color=C(255, 220, 120), unlit=True,
                   position=p + Vec3(math.sin(rad) * 1.02, 2.9, math.cos(rad) * 1.02),
                   rotation_y=ang, scale=(0.3, 0.5))
        # Puerta de madera (mirando al oeste, de donde vienen los enemigos)
        Entity(parent=cast, model="cube", position=p + Vec3(-2.45, 0.75, 0),
               scale=(0.2, 1.5, 1.1), color=madera)
        Entity(parent=cast, model="cube", position=p + Vec3(-2.56, 0.75, 0),
               scale=(0.06, 1.5, 0.16), color=C(70, 45, 20))
        # Fusionar las partes sólidas del castillo en una sola entidad
        cast.combine()
        cast.shader = SHADER_MUNDO

    def _build_portal(self, p):
        portal = Entity(parent=self.world)
        col = C(60, 45, 80)
        for sx in (-0.55, 0.55):
            Entity(parent=portal, model="cube", position=p + Vec3(sx, 0.7, 0), scale=(0.3, 1.4, 0.3), color=col)
        Entity(parent=portal, model="cube", position=p + Vec3(0, 1.45, 0), scale=(1.4, 0.3, 0.3), color=col)
        Entity(parent=portal, model="quad", position=p + Vec3(0, 0.7, 0),
               scale=(0.85, 1.3), color=C(150, 60, 220, 160), unlit=True, double_sided=True)

    # -- estado --
    def _reset_state(self):
        self.money = self._datos_nivel("oro_inicial", 450)
        self.mana = 30
        self.cap_oro = 2000
        self.cap_mana = 100
        self.lives = 20
        self.wave = 1
        self.gold_earned = 0
        self._oro_cobrado = False
        self.enemies = []
        self.towers = []
        self.projectiles = []
        self.texts = []
        self.vfx = []
        self.spawn_timer = 0
        self.enemies_remaining = 0
        self.boss_target = None
        self.state = "JUGANDO"
        self.paused = False
        self.speed = 1
        self.tower_choice = None  # hay que elegir torre en la barra cada vez
        self._acc = 0.0
        self.tower_cells = set()
        # Fantasma de colocación
        self.ghost = Entity(parent=self.world, enabled=False)
        self.ghost_cube = Entity(parent=self.ghost, model="cube", scale=(0.9, 0.9, 0.9),
                                 y=0.45, color=C(120, 255, 120, 120), unlit=True)
        self.ghost_aro = Entity(parent=self.ghost, model="circle", rotation_x=90, y=0.07,
                                color=C(255, 255, 255, 40), unlit=True, double_sided=True)
        # Indicador de altura de la celda (+1, +2...)
        pivote = Entity(parent=self.ghost, billboard=True, y=1.6)
        self.ghost_txt = Text(parent=pivote, text="", origin=(0, 0), scale=18,
                              color=C(255, 235, 130), unlit=True)

    # -- efectos --
    def add_text(self, pos, texto, col, crit=False):
        if len(self.texts) > 14:
            return
        self.texts.append(FloatingText3D(self.world, pos, texto, col, crit))

    def add_burst(self, pos, col, n=6):
        if len(self.vfx) > 40:
            return
        for _ in range(n):
            e = Entity(parent=self.world, model="cube", color=col, unlit=True,
                       scale=random.uniform(0.06, 0.16), position=pos)
            vel = Vec3(random.uniform(-1, 1), random.uniform(0.5, 2.2), random.uniform(-1, 1)) * 0.05
            self.vfx.append({"e": e, "vel": vel, "life": random.uniform(18, 30)})

    # -- oleadas --
    def start_wave(self):
        self.boss_target = None
        if self.modo == "campana" and self.wave > self.max_waves:
            self.state = "VICTORIA"
            if self.nivel == PERFIL_JUGADOR["niveles_desbloqueados"]:
                PERFIL_JUGADOR["niveles_desbloqueados"] += 1
            self._cobrar_oro()
            self.ui.show_end()
            return
        self.enemies_remaining = 1 if self.wave % 5 == 0 else round((5 + self.wave * 2) * self._datos_nivel("enemigos_x", 1.0))
        if hasattr(self, "ui"):
            texto = f"OLEADA {self.wave}" + ("  ·  ¡JEFE!" if self.wave % 5 == 0 else "")
            # Las oleadas múltiplo de 5 son solo de jefe: el enemigo nuevo aparece en la siguiente
            debut = self.wave - 1 + self._datos_nivel("adelanto", 0)
            if debut in DEBUTS:
                texto += f"  ·  ¡Nuevo enemigo: {DEBUTS[debut]}!"
            self.ui.announce(texto)

    def _datos_nivel(self, clave, defecto):
        if self.modo == "campana" and self.nivel in niveles.NIVELES:
            return niveles.NIVELES[self.nivel][clave]
        return defecto

    def _choose_enemy_type(self):
        w = self.wave + self._datos_nivel("adelanto", 0)
        if self.wave % 5 == 0:
            return "boss"
        if w < 3:
            return "goblin"
        # Bolsa ponderada: cada 5 oleadas se suma un enemigo nuevo (hasta la 50)
        pool = [("goblin", 26), ("orco", 20)]
        if w >= 6:
            pool += [("goblin_armor", 11), ("orco_armor", 9), ("golem", 13)]
        if w >= 8:
            pool.append(("golem_armor", 8))
        if w >= 10:
            pool.append(("lobo", 14))
        if w >= 15:
            pool.append(("chaman", 9))
        if w >= 20:
            pool.append(("caja_ogros", 10))
        if w >= 25:
            pool.append(("coloso", 8))
        if w >= 30:
            pool.append(("espectro", 10))
        if w >= 35:
            pool.append(("jinete", 10))
        if w >= 40:
            pool.append(("nigromante", 8))
        if w >= 45:
            pool.append(("dragoncillo", 8))
        if w >= 50:
            pool.append(("titan", 6))
        r = random.uniform(0, sum(p for _, p in pool))
        for tipo, p in pool:
            r -= p
            if r <= 0:
                return tipo
        return "goblin"

    def _gold_multiplier(self):
        level = PERFIL_JUGADOR["mejoras"]["oro"]
        return 1.0 + (0.2 * level if level < 3 else 0.7)

    def _handle_enemy_killed(self, enemy):
        reward = int(enemy.data["reward"] * self._gold_multiplier())
        reward = max(0, min(reward, self.cap_oro - self.money))
        self.money += reward
        self.gold_earned += reward
        SONIDOS.play("gold")
        self.add_text(enemy.position, f"+${reward}", COLORS["oro"])
        is_boss = "boss" in enemy.tipo
        self.add_burst(enemy.position + Vec3(0, enemy.r, 0), COLORS["oro"], 10 if is_boss else 5)
        if enemy is self.boss_target:
            self.boss_target = None
        if enemy in self.enemies:
            self.enemies.remove(enemy)
        enemy.eliminado = True
        # Al morir, algunos enemigos liberan a otros (caja de ogros, nigromante...)
        sp = enemy.data.get("spawn_muerte")
        if sp and self.state == "JUGANDO":
            tipo_s, n = sp
            for _ in range(n):
                nuevo = Enemy(self, tipo_s, self.wave, self.paths, path=enemy.path,
                              waypoint_index=enemy.waypoint_index,
                              pos=(enemy.x + random.uniform(-0.5, 0.5),
                                   enemy.z + random.uniform(-0.5, 0.5)))
                self.enemies.append(nuevo)
            self.add_text(enemy.position + Vec3(0, 0.8, 0), "¡Se liberan!", C(255, 190, 110))
        destroy(enemy)

    # -- bucle principal --
    def update(self):
        if self.state != "JUGANDO":
            return
        self._update_ghost()
        if self.paused:
            return
        self._acc += time.dt * 60 * self.speed
        pasos = int(self._acc)
        self._acc -= pasos
        for _ in range(min(pasos, 5)):
            self._step()
        for e in self.enemies:
            e.refresh_bar()
        self.ui.refresh_hud()

    def _step(self):
        if self.state != "JUGANDO":
            return
        if self.enemies_remaining > 0:
            self.spawn_timer += 1
            if self.spawn_timer > 60:
                self.spawn_timer = 0
                tipo = self._choose_enemy_type()
                enemigo = Enemy(self, tipo, self.wave, self.paths)
                self.enemies.append(enemigo)
                if "boss" in tipo:
                    self.boss_target = enemigo
                self.enemies_remaining -= 1
        elif not self.enemies:
            self.wave += 1
            self.mana = min(self.cap_mana, self.mana + 10)  # maná por oleada completada
            self.start_wave()
        for t in self.towers:
            t.step()
        for p in self.projectiles[:]:
            p.step(1)
            if not p.active:
                self.projectiles.remove(p)
                destroy(p)
        for e in self.enemies[:]:
            if e.is_dead():
                self._handle_enemy_killed(e)
                continue
            llego = e.step(1)
            if llego:
                self.enemies.remove(e)
                e.eliminado = True
                if e is self.boss_target:
                    self.boss_target = None
                self.lives -= e.data.get("vidas", 5 if "boss" in e.tipo else 1)
                destroy(e)
                if self.lives <= 0:
                    self.lives = 0
                    self.state = "DERROTA"
                    self._cobrar_oro()
                    self.ui.show_end()
                    return
        for t in self.texts[:]:
            t.step(1)
            if t.life <= 0:
                self.texts.remove(t)
                destroy(t)
        for v in self.vfx[:]:
            v["life"] -= 1
            v["vel"] += Vec3(0, -0.004, 0)
            v["e"].position += v["vel"]
            if v["life"] <= 0 or v["e"].y < 0:
                self.vfx.remove(v)
                destroy(v["e"])

    # -- colocación / selección --
    def _celda_bajo_raton(self):
        """Celda apuntada por el ratón, corrigiendo la paralaje del terreno elevado."""
        if mouse.hovered_entity != self.ground or not mouse.world_point:
            return None
        origen = camera.world_position
        p = Vec3(*mouse.world_point)
        d = p - origen
        gx, gy = int(p.x), int(p.z)
        for _ in range(3):
            if not (0 <= gx < GRID_W and 0 <= gy < GRID_H):
                return None
            objetivo = self.alturas.get((gx, gy), 0) * ALTURA_PASO
            if abs(d.y) > 1e-5:
                t = (objetivo - origen.y) / d.y
                q = origen + d * t
                gx, gy = int(q.x), int(q.z)
        if 0 <= gx < GRID_W and 0 <= gy < GRID_H:
            return gx, gy
        return None

    def _update_ghost(self):
        celda = None
        if self.tower_choice and not self.selected_tower:
            celda = self._celda_bajo_raton()
        if not celda:
            self.ghost.enabled = False
            return
        gx, gy = celda
        h = self.alturas.get((gx, gy), 0)
        self.ghost.enabled = True
        self.ghost.position = cell_pos(gx, gy, h * ALTURA_PASO)
        datos = TIPOS_TORRES[self.tower_choice]
        rango = datos["rango"] * PX + (h if datos["rango"] > 0 else 0)
        self.ghost_aro.scale = max(rango * 2, 1.2)
        valido = self._can_build(gx, gy)
        self.ghost_cube.color = C(120, 255, 120, 120) if valido else C(255, 90, 90, 120)
        # Indicador de altura (+rango por nivel)
        if h > 0 and datos["rango"] > 0:
            self.ghost_txt.text = f"+{h}"
            self.ghost_txt.color = C(140, 255, 140) if valido else C(255, 160, 120)
        else:
            self.ghost_txt.text = ""

    def _can_build(self, gx, gy):
        if not self.tower_choice:
            return False
        d = TIPOS_TORRES[self.tower_choice]
        return ((gx, gy) not in self.path_cells and (gx, gy) not in self.tower_cells
                and (gx, gy) not in self.deco_cells and (gx, gy) not in self.castle_cells
                and self.money >= d["costo"] and self.mana >= d.get("costo_mana", 0))

    def select_tower(self, torre):
        SONIDOS.play("click")
        if self.selected_tower:
            self.selected_tower.aro.enabled = False
        self.selected_tower = torre
        torre.aro.enabled = True
        self.ui.refresh_seleccion()

    def deselect(self):
        if self.selected_tower:
            self.selected_tower.aro.enabled = False
            self.selected_tower = None
            self.ui.refresh_seleccion()

    def try_build(self, gx, gy):
        if self._can_build(gx, gy):
            d = TIPOS_TORRES[self.tower_choice]
            self.towers.append(Tower(self, gx, gy, self.tower_choice))
            self.tower_cells.add((gx, gy))
            self.money -= d["costo"]
            self.mana -= d.get("costo_mana", 0)
            h = self.alturas.get((gx, gy), 0)
            if h > 0 and d["rango"] > 0:
                self.add_text(cell_pos(gx, gy, h * ALTURA_PASO + 0.6), f"+{h} rango", C(255, 235, 130))
            # Tras construir hay que volver a elegir torre en la barra
            self.tower_choice = None
            if hasattr(self, "ui"):
                self.ui._marcar_eleccion()

    def input(self, key):
        if self.state != "JUGANDO":
            return
        if key == "left mouse down":
            if self.selected_tower:
                if mouse.hovered_entity == self.ground:
                    self.deselect()
                return
            celda = self._celda_bajo_raton()
            if celda:
                self.try_build(*celda)
        elif key == "space":
            self.paused = not self.paused
            self.ui.refresh_hud()

    def _cobrar_oro(self):
        """Pasa el oro de la partida al oro global una sola vez."""
        if not self._oro_cobrado:
            self._oro_cobrado = True
            PERFIL_JUGADOR["oro_global"] += self.gold_earned
            guardar_perfil()

    def salir(self):
        self._cobrar_oro()
        self.destruir()
        mostrar_menu()

    def destruir(self):
        CAMARA.activa = False
        destroy(self.ui.root)
        destroy(self.world)
        destroy(self)


# --- HUD / UI DE PARTIDA ---
class GameUI:
    def __init__(self, session):
        self.s = session
        self.root = Entity(parent=camera.ui)
        self._hud_txt = None
        self._pausa_prev = None
        self._botones_clave = None
        s = session
        # Estado superior
        self.txt_estado = Text(parent=self.root, position=(-0.86, 0.475), origin=(-0.5, 0),
                               text="", color=COLORS["text"], scale=1.1)
        Text(parent=self.root, position=(0, -0.365), origin=(0, 0), scale=0.7, color=C(225, 225, 225),
             text="WASD mover | Clic der. rotar | Rueda zoom | ESPACIO pausa | Altura del terreno = +rango")
        self.btn_menu = Button(parent=self.root, text="MENU/X", color=C(150, 50, 50),
                               scale=(0.11, 0.045), position=(-0.82, 0.41), on_click=s.salir)
        self.btn_pausa = Button(parent=self.root, text="PAUSA", color=COLORS["btn_normal"],
                                scale=(0.1, 0.045), position=(0.71, 0.47), on_click=self._toggle_pausa)
        self.btn_vel = Button(parent=self.root, text="x1", color=COLORS["btn_normal"],
                              scale=(0.07, 0.045), position=(0.82, 0.47), on_click=self._toggle_vel)
        for b in (self.btn_menu, self.btn_pausa, self.btn_vel):
            b.text_entity.scale *= 0.7
        # Barra de compra de torres: solo la Vigía de inicio, el resto se desbloquea
        unlocked = PERFIL_JUGADOR["mejoras"]["torres"]
        combate = ["arquera"]
        for n, tipo_c in enumerate(["canon", "hielo", "veneno", "fuego", "magia"], start=1):
            if unlocked >= n:
                combate.append(tipo_c)
        eco_lvl = PERFIL_JUGADOR["mejoras"]["economia"]
        economia = []
        if eco_lvl >= 1:
            economia.append("mina")
        if eco_lvl >= 2:
            economia.append("pozo")
        if eco_lvl >= 3:
            economia += ["alm_oro", "alm_mana"]
        self.tower_btns = {}
        ancho = 0.136
        gap = 0.035 if economia else 0.0
        total = (len(combate) + len(economia) - 1) * ancho + gap
        x0 = -total / 2
        # Panel de fondo y separador entre combate y economía
        self.barra_bg = Entity(parent=self.root, model="quad", color=C(25, 18, 10, 195), unlit=True,
                               scale=(total + 0.2, 0.13), position=(0, -0.44), z=0.02)
        if economia:
            Entity(parent=self.root, model="quad", color=COLORS["ui_border"], unlit=True,
                   scale=(0.005, 0.105), z=0.01,
                   position=(x0 + (len(combate) - 0.5) * ancho + gap / 2, -0.44))
        x = x0
        for tipo in combate + economia:
            if economia and tipo == economia[0]:
                x += gap
            d = TIPOS_TORRES[tipo]
            extra = f" +{d['costo_mana']}M" if d.get("costo_mana") else ""
            b = Button(parent=self.root, text=f"{d['nombre']}\n${d['costo']}{extra}",
                       color=C(*d["color_side"]), scale=(0.128, 0.088),
                       position=(x, -0.44),
                       on_click=lambda t=tipo: self._elegir(t))
            b.text_entity.scale *= 0.55
            b.pos_base = Vec3(x, -0.44, 0)
            self.tower_btns[tipo] = b
            x += ancho
        # Panel de mejora (torre seleccionada)
        self.panel_sel = Entity(parent=self.root, enabled=False)
        self.txt_sel = Text(parent=self.panel_sel, position=(-0.35, -0.42), origin=(0, 0),
                            color=COLORS["text"], scale=1.0, text="")
        self.btn_up = Button(parent=self.panel_sel, text="MEJORAR", color=COLORS["btn_upgrade"],
                             scale=(0.2, 0.06), position=(0, -0.43), on_click=self._mejorar)
        self.btn_up.text_entity.scale *= 0.75
        Text(parent=self.panel_sel, position=(0.32, -0.43), origin=(0, 0), scale=0.7,
             color=C(190, 190, 190), text="Clic en el suelo para cancelar")
        # Barra del jefe
        self.boss_ui = Entity(parent=self.root, enabled=False)
        Text(parent=self.boss_ui, position=(0, 0.44), origin=(0, 0), color=C(220, 60, 60),
             scale=1.4, text="¡¡REY OGRO!!")
        Entity(parent=self.boss_ui, model="quad", color=C(50, 0, 0), scale=(0.52, 0.028), position=(0, 0.405))
        self.boss_fill = Entity(parent=self.boss_ui, model="quad", color=C(200, 0, 0),
                                scale=(0.5, 0.02), position=(-0.25, 0.405), origin=(-0.5, 0), z=-0.01)
        # Overlay de fin
        self.end_ui = Entity(parent=self.root, enabled=False)
        self._marcar_eleccion()

    def _toggle_pausa(self):
        SONIDOS.play("click")
        self.s.paused = not self.s.paused

    def _toggle_vel(self):
        SONIDOS.play("click")
        self.s.speed = 2 if self.s.speed == 1 else 1
        self.btn_vel.text = f"x{self.s.speed}"

    def _elegir(self, tipo):
        SONIDOS.play("click")
        # Volver a pulsar la misma torre la deselecciona
        self.s.tower_choice = None if self.s.tower_choice == tipo else tipo
        self.s.deselect()
        self._marcar_eleccion()

    def _marcar_eleccion(self):
        for tipo, b in self.tower_btns.items():
            sel = tipo == self.s.tower_choice
            b.position = b.pos_base + (Vec3(0, 0.014, 0) if sel else Vec3(0, 0, 0))
        self._pintar_botones()

    def _pintar_botones(self):
        s = self.s
        clave = (s.money, s.mana, s.tower_choice)
        if clave == self._botones_clave:
            return
        self._botones_clave = clave
        for tipo, b in self.tower_btns.items():
            d = TIPOS_TORRES[tipo]
            afford = s.money >= d["costo"] and s.mana >= d.get("costo_mana", 0)
            if tipo == s.tower_choice:
                b.color = C(*d["color_top"])
            elif afford:
                b.color = C(*d["color_side"])
            else:
                b.color = C(48, 44, 40)

    def _mejorar(self):
        SONIDOS.play("click")
        t = self.s.selected_tower
        if t:
            cost = t.upgrade_cost()
            if self.s.money >= cost:
                self.s.money -= cost
                t.upgrade()
            self.refresh_seleccion()

    def refresh_seleccion(self):
        t = self.s.selected_tower
        self.panel_sel.enabled = t is not None
        for b in self.tower_btns.values():
            b.enabled = t is None
        if t:
            cost = t.upgrade_cost()
            self.txt_sel.text = f"{t.stats['nombre']} Lv{t.level}"
            self.btn_up.text = f"MEJORAR ${cost}"
            self.btn_up.text_entity.world_scale = Vec3(0.9, 0.9, 1) * 25
            self.btn_up.color = COLORS["btn_upgrade"] if self.s.money >= cost else C(100, 100, 100)

    def refresh_hud(self):
        s = self.s
        pausa = "  [PAUSA]" if s.paused else ""
        texto = (f"Oro {s.money}/{s.cap_oro}   Maná {s.mana}/{s.cap_mana}"
                 f"   Vida {s.lives}   Oleada {s.wave}{pausa}")
        # Regenerar el texto solo si cambió (regenerarlo cada frame es carísimo)
        if texto != self._hud_txt:
            self._hud_txt = texto
            self.txt_estado.text = texto
        self._pintar_botones()
        if s.paused != self._pausa_prev:
            self._pausa_prev = s.paused
            self.btn_pausa.text = "SEGUIR" if s.paused else "PAUSA"
        if s.boss_target and not s.boss_target.is_dead():
            self.boss_ui.enabled = True
            ratio = max(0.0, s.boss_target.health / s.boss_target.max_health)
            self.boss_fill.scale_x = 0.5 * ratio
        else:
            self.boss_ui.enabled = False

    def announce(self, texto):
        t = Text(parent=self.root, text=texto, position=(0, 0.28), origin=(0, 0),
                 scale=2.4, color=COLORS["oro"])
        destroy(t, delay=2.5)

    def show_end(self):
        s = self.s
        self.end_ui.enabled = True
        Entity(parent=self.end_ui, model="quad", color=C(0, 0, 0, 205), scale=(2.5, 1.5), z=0.1)
        Text(parent=self.end_ui, position=(0, 0.08), origin=(0, 0), scale=2.6,
             color=(C(120, 255, 120) if s.state == "VICTORIA" else C(255, 90, 90)), text=s.state)
        Text(parent=self.end_ui, position=(0, -0.02), origin=(0, 0), scale=1.1,
             color=COLORS["oro"], text=f"Oro conseguido: {s.gold_earned}")
        Button(parent=self.end_ui, text="VOLVER AL MENÚ", color=COLORS["btn_normal"],
               scale=(0.3, 0.07), position=(0, -0.12), on_click=s.salir)


# --- MENÚ DE HABILIDADES ---
class SkillMenu:
    TITULOS = {
        "dano": "Poder Global", "oro": "Riqueza Global", "torres": "Ingeniería",
        "economia": "Economía",
        "upg_veneno": "Maestría Tóxica", "upg_fuego": "Maestría Infernal", "upg_arcana": "Maestría Arcana",
    }

    def __init__(self):
        self.root = Entity(parent=camera.ui)
        Entity(parent=self.root, model="quad", color=COLORS["ui_bg"], scale=(2.5, 1.5), z=0.2)
        Text(parent=self.root, position=(0, 0.45), origin=(0, 0), scale=2, color=COLORS["ui_border"],
             text="ÁRBOL DE HABILIDADES")
        self.txt_oro = Text(parent=self.root, position=(0, 0.39), origin=(0, 0), scale=1.1,
                            color=COLORS["oro"], text="")
        Button(parent=self.root, text="VOLVER AL MENÚ", color=COLORS["btn_normal"],
               scale=(0.3, 0.06), position=(0, -0.45), on_click=mostrar_menu)
        self.nodos = Entity(parent=self.root)
        self.refresh()

    def _locked(self, key):
        m = PERFIL_JUGADOR["mejoras"]["torres"]
        return ((key == "upg_veneno" and m < 3) or (key == "upg_fuego" and m < 4)
                or (key == "upg_arcana" and m < 5))

    def refresh(self):
        for ch in self.nodos.children[:]:
            destroy(ch)
        self.txt_oro.text = f"Oro: {PERFIL_JUGADOR['oro_global']}"
        filas = ["dano", "oro", "torres", "economia", "upg_veneno", "upg_fuego", "upg_arcana"]
        for fi, key in enumerate(filas):
            y = 0.31 - fi * 0.104
            locked_row = self._locked(key)
            Text(parent=self.nodos, position=(-0.84, y), origin=(-0.5, 0), scale=0.85,
                 color=COLORS["text"] if not locked_row else C(140, 140, 140),
                 text=self.TITULOS[key])
            nivel = PERFIL_JUGADOR["mejoras"][key]
            nodos_fila = ARBOLES_MEJORAS[key]
            sep = 0.42 if len(nodos_fila) <= 3 else 0.26
            bw = 0.38 if len(nodos_fila) <= 3 else 0.245
            for ci, nodo in enumerate(nodos_fila):
                x = -0.38 + ci * sep
                if locked_row:
                    estado = "BLOQUEADO"
                elif ci < nivel:
                    estado = "COMPRADO"
                elif ci == nivel:
                    estado = "DISPONIBLE"
                else:
                    estado = "BLOQUEADO"
                col = {"COMPRADO": C(30, 80, 30), "DISPONIBLE": COLORS["btn_normal"],
                       "BLOQUEADO": C(30, 20, 20)}[estado]
                puede = PERFIL_JUGADOR["oro_global"] >= nodo["costo"]
                extra = ("  [OK]" if estado == "COMPRADO" else f"  ${nodo['costo']}" if estado == "DISPONIBLE" else "")
                b = Button(parent=self.nodos, color=col, scale=(bw, 0.095), position=(x, y),
                           text=f"{nodo['nombre']}{extra}\n{nodo['desc']}")
                b.text_entity.scale *= 0.52 if len(nodos_fila) <= 3 else 0.4
                if estado == "DISPONIBLE" and puede:
                    b.text_entity.color = COLORS["text"]
                    b.on_click = lambda k=key, n=nodo: self._comprar(k, n)
                elif estado == "BLOQUEADO":
                    b.text_entity.color = C(130, 130, 130)

    def _comprar(self, key, nodo):
        if PERFIL_JUGADOR["oro_global"] >= nodo["costo"]:
            PERFIL_JUGADOR["oro_global"] -= nodo["costo"]
            PERFIL_JUGADOR["mejoras"][key] += 1
            guardar_perfil()
            SONIDOS.play("buy_upgrade")
            self.refresh()

    def destruir(self):
        destroy(self.root)


# --- MENÚ PRINCIPAL ---
class MenuPrincipal:
    def __init__(self):
        self.root = Entity(parent=camera.ui)
        # Imagen de fondo del juego original (menu.png), si existe
        fondo = None
        try:
            base_dir = getattr(sys, "_MEIPASS", os.path.dirname(os.path.abspath(__file__)))
            for nombre in os.listdir(base_dir):
                if nombre.startswith("menu."):
                    fondo = Texture(os.path.join(base_dir, nombre))
                    break
        except Exception:
            fondo = None
        if fondo:
            Entity(parent=self.root, model="quad", texture=fondo, unlit=True,
                   scale=(window.aspect_ratio + 0.02, 1.02), z=0.3)
            Entity(parent=self.root, model="quad", color=C(0, 0, 0, 120), unlit=True,
                   scale=(2.5, 1.5), z=0.25)
        else:
            Entity(parent=self.root, model="quad", color=COLORS["ui_bg"], unlit=True,
                   scale=(2.5, 1.5), z=0.2)
        Text(parent=self.root, position=(0.002, 0.348), origin=(0, 0), scale=2.6, color=C(0, 0, 0),
             text="ROGUE TOWER 3D")
        Text(parent=self.root, position=(0, 0.35), origin=(0, 0), scale=2.6, color=COLORS["ui_border"],
             text="ROGUE TOWER 3D")
        Text(parent=self.root, position=(0, 0.27), origin=(0, 0), scale=0.9, color=C(200, 190, 170),
             text="MASTER EDITION — cámara libre: WASD + clic derecho + rueda")
        self.txt_oro = Text(parent=self.root, position=(-0.84, 0.45), origin=(-0.5, 0), scale=1.2,
                            color=COLORS["oro"], text=f"Oro Global: {PERFIL_JUGADOR['oro_global']}")
        self.paginas = {}
        self._build_principal()
        self._build_dificultad()
        self._build_campana()
        self.mostrar("principal")

    def _boton(self, parent, texto, y, accion, activo=True):
        b = Button(parent=parent, text=texto, scale=(0.42, 0.075), position=(0, y),
                   color=COLORS["btn_normal"] if activo else C(30, 20, 10))
        b.text_entity.scale *= 0.8
        if activo:
            b.on_click = accion
        else:
            b.text_entity.color = C(120, 120, 120)
        return b

    def _build_principal(self):
        pag = Entity(parent=self.root)
        self._boton(pag, "MODO INFINITO", 0.14, lambda: self.mostrar("dificultad"))
        self._boton(pag, "CAMPAÑA", 0.03, lambda: self.mostrar("campana"))
        self._boton(pag, "SKILL TREE", -0.08, mostrar_skills)
        self._boton(pag, "SALIR", -0.32, application.quit)
        self.paginas["principal"] = pag

    def _build_dificultad(self):
        pag = Entity(parent=self.root)
        Text(parent=pag, position=(0, 0.18), origin=(0, 0), scale=1.4, color=COLORS["text"],
             text="SELECCIONA DIFICULTAD")
        self._boton(pag, "FÁCIL", 0.08, lambda: iniciar_partida("infinito", dificultad="facil"))
        self._boton(pag, "MEDIO", -0.03, lambda: iniciar_partida("infinito", dificultad="medio"))
        self._boton(pag, "DIFÍCIL", -0.14, lambda: iniciar_partida("infinito", dificultad="dificil"))
        self._boton(pag, "VOLVER", -0.32, lambda: self.mostrar("principal"))
        self.paginas["dificultad"] = pag

    def _build_campana(self):
        pag = Entity(parent=self.root)
        for i in range(5):
            nivel = i + 1
            unlocked = nivel <= PERFIL_JUGADOR["niveles_desbloqueados"]
            nombre = f"Nivel {nivel}: {niveles.nombre_nivel(nivel)}"
            self._boton(pag, nombre if unlocked else "BLOQUEADO", 0.16 - i * 0.09,
                        (lambda n=nivel: iniciar_partida("campana", nivel=n)), unlocked)
        self._boton(pag, "VOLVER", -0.36, lambda: self.mostrar("principal"))
        self.paginas["campana"] = pag

    def mostrar(self, nombre):
        SONIDOS.play("click")
        for k, p in self.paginas.items():
            p.enabled = (k == nombre)

    def destruir(self):
        destroy(self.root)


# --- CONTROL DE ESTADOS ---
ESTADO = {"pantalla": None, "sesion": None}


def limpiar():
    if ESTADO["pantalla"] is not None:
        ESTADO["pantalla"].destruir()
        ESTADO["pantalla"] = None


def mostrar_menu():
    SONIDOS.play("click")
    limpiar()
    ESTADO["sesion"] = None
    CAMARA.activa = False
    ESTADO["pantalla"] = MenuPrincipal()


def mostrar_skills():
    limpiar()
    ESTADO["pantalla"] = SkillMenu()


def iniciar_partida(modo, nivel=1, dificultad="facil"):
    limpiar()
    max_waves = None
    if modo == "campana":
        max_waves = niveles.oleadas_nivel(nivel)
    ESTADO["sesion"] = GameSession(modo, max_waves=max_waves, nivel=nivel, dificultad_infinita=dificultad)


def input(key):
    if key == "escape":
        s = ESTADO["sesion"]
        if s is not None:
            s.salir()
            ESTADO["sesion"] = None
        elif isinstance(ESTADO["pantalla"], SkillMenu):
            mostrar_menu()
        else:
            application.quit()


mostrar_menu()

if SMOKE:
    # Prueba automática sin interacción: partida, torres, mejoras, capturas y salida
    from panda3d.core import Filename

    def _smoke_setup():
        iniciar_partida("infinito", dificultad="dificil")
        s = ESTADO["sesion"]
        s.money = 99999
        s.mana = 999
        s.cap_oro = 999999
        s.cap_mana = 9999
        tipos = list(TIPOS_TORRES.keys())
        i = 0
        for (gx, gy) in s.paths[0][::5]:
            for (ox, oy) in ((1, 1), (-1, -1), (2, -2)):
                cx, cy = gx + ox, gy + oy
                if 0 <= cx < GRID_W and 0 <= cy < GRID_H:
                    s.tower_choice = tipos[i % len(tipos)]
                    if s._can_build(cx, cy):
                        s.try_build(cx, cy)
                        i += 1
                        break
        for t in s.towers[:3]:
            t.upgrade()
            t.upgrade()
        if s.towers:
            s.select_tower(s.towers[0])
        s.speed = 2
        inicio = s.paths[0][0]
        CAMARA.position = Vec3(inicio[0] + 8, 0, inicio[1])
        CAMARA.dist_objetivo = 25
        print(f"SMOKE: torres={len(s.towers)} caminos={len(s.paths)}")

    def _shot(n):
        application.base.win.saveScreenshot(Filename(f"smoke_{n}.png"))
        s = ESTADO["sesion"]
        if s:
            print(f"SMOKE shot {n}: enemigos={len(s.enemies)} proyectiles={len(s.projectiles)} oleada={s.wave} vidas={s.lives} oro={s.money}")

    invoke(_smoke_setup, delay=0.5)
    invoke(lambda: _shot(1), delay=5)
    invoke(lambda: setattr(CAMARA.tilt, 'rotation_x', 20) or setattr(CAMARA, 'rotation_y', 60), delay=8)
    invoke(lambda: _shot(2), delay=11)
    invoke(application.quit, delay=12)

app.run()
