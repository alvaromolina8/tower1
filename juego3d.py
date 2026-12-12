# -*- coding: utf-8 -*-
"""
ROGUE TOWER 3D: MASTER EDITION (v2)
Tower defense en 3D con Ursina (Panda3D). Empezó como port de una versión 2D en pygame
que ya no está en el proyecto.
- Cámara libre: WASD mover, clic derecho rotar/inclinar, rueda zoom (Q/E también rotan, R/F zoom).
- Mapa x3 (120x66 celdas).
- Toda la lógica original: torres, enemigos, oleadas, campaña, modo infinito y árbol de habilidades.

Requisitos:  pip install -r requirements.txt   (ursina; pygame solo para el sonido)
Ejecutar:    python juego3d.py
"""
import math
import os
import random
import sys
import time

from ursina import (
    Ursina, Entity, Button, Text, camera, mouse, window, scene, held_keys,
    color, Vec3, destroy, clamp, application, DirectionalLight,
    AmbientLight, Sky, BoxCollider, invoke, Mesh, Texture,
)
from ursina.models.procedural.cone import Cone
from ursina.models.procedural.cylinder import Cylinder

import guardado
import niveles
import nucleo
import visual3d

# Shader propio (visual3d.py): cielo/sol, niebla, brillos y piezas emisivas.
# Sin sombras dinámicas (eran el mayor coste de GPU en un mapa tan grande).
SHADER_MUNDO = visual3d.SHADER_MUNDO

SMOKE = "--smoke" in sys.argv

# --- CONFIGURACIÓN ---
GRID_W, GRID_H = 120, 66          # Mapa x3 respecto al original (40x22)
PX = 1.0 / 32.0                   # Conversión px (escala heredada de la 2D) -> unidades de mundo (1 celda = 1 unidad)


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

PERFIL_JUGADOR = nucleo.perfil_nuevo("economia")
ARCHIVO_GUARDADO = "partida_3d"
guardado.cargar(PERFIL_JUGADOR, ARCHIVO_GUARDADO)


def guardar_perfil():
    guardado.guardar(PERFIL_JUGADOR, ARCHIVO_GUARDADO)

# Datos base en nucleo.py. Aquí solo va lo propio de la 3D:
# su rama "torres" (se empieza solo con la Vigía), la rama "economía", el maná,
# las torres de recursos y los enemigos nuevos.
ARBOLES_MEJORAS = nucleo.construir_arboles(
    torres=[
        {"nombre": "Cañón", "costo": 150, "desc": "Habilita el Cañón"},
        {"nombre": "Frío", "costo": 250, "desc": "Habilita la Torre de Frío"},
        {"nombre": "Tóxica", "costo": 400, "desc": "Habilita la Torre Tóxica"},
        {"nombre": "Infernal", "costo": 800, "desc": "Habilita la Torre Infernal"},
        {"nombre": "Arcana", "costo": 1500, "desc": "Habilita la Torre Arcana"},
    ],
    economia=[
        {"nombre": "Mina de Oro", "costo": 250, "desc": "Desbloquea la Mina de Oro"},
        {"nombre": "Pozo de Maná", "costo": 500, "desc": "Desbloquea el Pozo de Maná"},
        {"nombre": "Almacenes", "costo": 900, "desc": "Desbloquea los Almacenes de Oro y Maná"},
    ],
)

TIPOS_TORRES = nucleo.ampliar(
    nucleo.TORRES_COMBATE,
    cambios={"veneno": {"costo_mana": 20}, "fuego": {"costo_mana": 30}, "magia": {"costo_mana": 50}},
    nuevos={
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
    },
)

ALTURA_PASO = 0.3  # unidades de mundo por cada nivel de altura del terreno (0..5)

TIPOS_ENEMIGOS = nucleo.ampliar(nucleo.ENEMIGOS_BASE, nuevos={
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
})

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

    def _create_sounds(self):
        for nombre, args in nucleo.SONIDOS:
            self.sounds[nombre] = self._pygame.mixer.Sound(buffer=nucleo.crear_onda(*args))

    def play(self, nombre):
        if self.ok and nombre in self.sounds:
            try:
                self.sounds[nombre].play()
            except Exception:
                pass


SONIDOS = SoundManager()


# --- CAMINOS ---
# Generador común (nucleo.py) con los parámetros del mapa 3D (x3: 120x66).
PathBuilder = nucleo.PathBuilder(GRID_W, GRID_H, desvio=15, puntos_principal=5, puntos_rama=3, margen_meta=4)
# Rutas del desierto del original (40x22) escaladas x3.
RUTA_1, RUTA_2, RUTA_3 = nucleo.create_predefined_paths(escala=3)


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
visual3d.activar()

SKY = Sky(color=C(158, 194, 235))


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
        visual3d.actualizar_camara()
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
        self.max_health = nucleo.vida_maxima(tipo, self.data, oleada)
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
        if nucleo.es_jefe(tipo):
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
        self._detalles(u, col, base)
        # Sombra en el suelo (se queda abajo aunque el enemigo vuele: da sensación de altura)
        ancho = {"lobo": 1.9, "jinete": 1.9, "dragoncillo": 2.4, "caja": 2.4}.get(base, 1.7)
        Entity(parent=self, model="circle", rotation_x=90, y=0.035, scale=(ancho * u, ancho * u * (1.3 if base in ("lobo", "jinete", "dragoncillo") else 1), 1),
               color=C(0, 0, 0, 80), unlit=True)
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
            Entity(parent=self.head, model="sphere", color=C(20, 15, 15), scale=0.09, position=(0.26 * s, 0.11, 0.53))
            Entity(parent=self.head, model="cube", color=col_cabeza.tint(-0.35), scale=(0.3, 0.07, 0.08),
                   position=(0.24 * s, 0.28, 0.45), rotation_z=-18 * s)  # cejas fruncidas
        Entity(parent=self.head, model="cube", color=C(40, 20, 20), scale=(0.32, 0.05, 0.05), position=(0, -0.22, 0.47))
        for leg in self.legs:  # botas
            Entity(parent=leg, model="cube", color=C(70, 50, 34), scale=(0.38 * u, 0.16 * u, 0.48 * u),
                   position=(0, -0.55 * u, 0.06 * u))
        for arm in self.arms:  # manos
            Entity(parent=arm, model="sphere", color=piel2.tint(0.05), scale=0.24 * u, y=-0.8 * u)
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

    def _detalles(self, u, col, base):
        """Armas, escudos, cinturones y otros detalles que dan personalidad a cada enemigo."""
        cuero, metal, madera = C(92, 62, 38), C(160, 162, 172), C(105, 72, 40)
        mano = None
        if self.arms:
            mano = Entity(parent=self.arms[1], y=-0.8 * u, z=0.08 * u)
        humanoide = base not in ("lobo", "jinete", "caja", "espectro", "dragoncillo")
        if humanoide and base != "nigromante":  # cinturón con hebilla
            cy = self.r
            Entity(parent=self.pivot, model=Cylinder(12), color=cuero, y=cy - 0.42 * u,
                   scale=(1.42 * u, 0.16 * u, 1.0 * u))
            Entity(parent=self.pivot, model="cube", color=C(220, 180, 70), y=cy - 0.34 * u, z=0.5 * u,
                   scale=(0.2 * u, 0.16 * u, 0.06 * u))
        if base == "goblin" and mano:  # daga
            Entity(parent=mano, model="cube", color=cuero, scale=(0.06, 0.06, 0.14), z=0.04)
            Entity(parent=mano, model="cube", color=metal, scale=(0.04, 0.02, 0.32), z=0.24)
        elif base == "orco" and mano:  # hacha
            Entity(parent=mano, model="cube", color=madera, scale=(0.06, 0.06, 0.9 * u + 0.2), z=0.25)
            Entity(parent=mano, model="cube", color=metal, scale=(0.03, 0.28, 0.2), z=0.5 * u + 0.2, y=0.08)
        elif base in ("ogro", "boss") and mano:  # garrote con pinchos
            maza = Entity(parent=mano, rotation_x=70)
            Entity(parent=maza, model=Cone(7), color=madera, scale=(0.32 * u, 1.5 * u, 0.32 * u), y=0.75 * u)
            for k in range(5):
                a = k * 1.25
                Entity(parent=maza, model=Cone(4), color=metal, scale=(0.08 * u, 0.2 * u, 0.08 * u),
                       position=(math.cos(a) * 0.12 * u, (1.0 + 0.1 * k) * u, math.sin(a) * 0.12 * u),
                       rotation=(math.sin(a) * 80, 0, -math.cos(a) * 80))
        elif base in ("golem", "coloso", "titan") and mano:  # tronco / pilar
            Entity(parent=mano, model=Cylinder(7), color=madera if base == "golem" else col.tint(-0.2),
                   scale=(0.3 * u, 1.3 * u, 0.3 * u), rotation_x=80, z=0.0)
        if base in ("golem",):  # musgo sobre el troll
            for k in range(4):
                Entity(parent=self.pivot, model="icosphere", color=C(80, 120, 60),
                       position=(math.cos(k * 1.7) * 0.6 * u, self.r + 0.45 * u, math.sin(k * 1.7) * 0.35 * u),
                       scale=(0.2 * u, 0.1 * u, 0.2 * u))
        if base in ("coloso", "titan"):  # grietas de magma
            for k in range(5):
                Entity(parent=self.pivot, model="cube", color=C(255, 120, 40), unlit=True,
                       position=((k - 2) * 0.25 * u, self.r + (k % 3 - 1) * 0.3 * u, 0.54 * u),
                       scale=(0.06 * u, 0.4 * u, 0.02), rotation_z=(k - 2) * 20)
        if bool(self.data.get("blindado")) and base not in ("boss", "jinete", "titan") and len(self.arms) > 1:
            escudo = Entity(parent=self.arms[0], y=-0.5 * u, x=-0.2 * u, z=0.25 * u, rotation_y=-70)
            Entity(parent=escudo, model=Cylinder(12, direction=(0, 0, 1)), color=C(120, 40, 36), scale=(0.8 * u, 0.8 * u, 0.08 * u))
            Entity(parent=escudo, model=Cylinder(12, direction=(0, 0, 1)), color=metal, scale=(0.88 * u, 0.88 * u, 0.05 * u), z=-0.01)
            Entity(parent=escudo, model="sphere", color=metal.tint(0.1), scale=0.2 * u, z=0.08 * u)
        if base == "boss":  # capa y hombreras
            capa = Entity(parent=self.pivot, model="quad", color=C(150, 25, 35), double_sided=True,
                          position=(0, self.r + 0.1 * u, -0.6 * u), scale=(1.5 * u, 1.9 * u), rotation_x=-12)
            self.tintables.append((capa, -0.3, 1.0))
            for sx in (-1, 1):
                Entity(parent=self.pivot, model="sphere", color=C(212, 175, 55), scale=(0.5 * u, 0.32 * u, 0.5 * u),
                       position=(0.8 * u * sx, self.r + 0.55 * u, 0))
            for k in range(3):  # gemas de la corona
                Entity(parent=self.head, model="diamond", color=(C(255, 40, 60), C(60, 200, 255), C(60, 255, 120))[k],
                       unlit=True, scale=0.12, position=((k - 1) * 0.22, 0.5, 0.33))
        if base in ("lobo", "jinete"):  # crin
            for k in range(4):
                Entity(parent=self.pivot, model=Cone(4), color=col.tint(-0.25),
                       scale=(0.2 * u, 0.4 * u, 0.2 * u), position=(0, self.r + 0.45 * u, (0.6 - k * 0.35) * u),
                       rotation_x=-35)
            for s in (-1, 1):  # colmillos
                Entity(parent=self.head, model=Cone(4), color=C(245, 240, 225), rotation_x=180,
                       scale=(0.07, 0.18, 0.07), position=(0.12 * s, -0.3, 0.62))
        if base == "jinete":  # lanza del orco
            lanza = Entity(parent=self.pivot, position=(0.45 * u, self.r + 1.0 * u, 0.3 * u), rotation_x=60)
            Entity(parent=lanza, model="cube", color=madera, scale=(0.05, 2.2 * u, 0.05))
            Entity(parent=lanza, model=Cone(4), color=metal, scale=(0.1, 0.3, 0.1), y=1.2 * u)
        if base == "caja":  # esquinas de hierro y cadenas
            for sx in (-1, 1):
                for sz in (-1, 1):
                    Entity(parent=self.body, model="cube", color=C(70, 70, 78), scale=(0.14, 1.02, 0.14),
                           position=(0.47 * sx, 0, 0.47 * sz))
            Entity(parent=self.body, model="cube", color=C(70, 70, 78), scale=(0.12, 0.1, 0.12), position=(0, 0.58, 0))
        if base == "espectro":  # jirones flotando
            for k in range(4):
                a = k * math.pi / 2
                jiron = Entity(parent=self.pivot, model=Cone(4), color=C(150, 175, 220, 120), rotation_x=180,
                               scale=(0.25 * u, 0.9 * u, 0.25 * u),
                               position=(math.cos(a) * 0.45 * u, 0.15 * u, math.sin(a) * 0.45 * u))
                self.tintables.append((jiron, -0.1, 0.45))
        if base == "dragoncillo":  # cuernos y púas en el lomo
            for s in (-1, 1):
                Entity(parent=self.head, model=Cone(4), color=C(235, 225, 200), rotation_x=-50,
                       scale=(0.1, 0.4, 0.1), position=(0.22 * s, 0.4, -0.2))
            for k in range(4):
                Entity(parent=self.pivot, model=Cone(4), color=col.tint(-0.25), scale=(0.15 * u, 0.32 * u, 0.15 * u),
                       position=(0, 0.6 * u + 0.45 * u, (0.6 - k * 0.38) * u))
            Entity(parent=self.body, model="sphere", color=C(240, 200, 120), scale=(0.7, 0.6, 0.85), y=-0.18)
        self.destello = 0

    def is_dead(self):
        return self.health <= 0

    def step(self, mult):
        self.anim_frame += 1 * mult
        self.damage_tick += 1 * mult
        s = self.session
        if self.damage_tick >= nucleo.TICK_ESTADOS:
            self.damage_tick = 0
            if self.poison_timer > 0:
                dmg = nucleo.dano_veneno(self.poison_stacks, PERFIL_JUGADOR["mejoras"])
                self.health -= dmg
                s.add_text(self.position, str(dmg), C(100, 255, 100))
                self.poison_timer -= nucleo.TICK_ESTADOS
                if self.poison_timer <= 0:
                    self.poison_stacks = 0  # el veneno terminó: no acumular para siempre
            if self.fire_timer > 0:
                self.health -= nucleo.DANO_FUEGO
                s.add_text(self.position, str(nucleo.DANO_FUEGO), C(255, 150, 0))
                self.fire_timer -= nucleo.TICK_ESTADOS
        speed = self.speed_base * mult
        if self.freeze_timer > 0:
            speed *= nucleo.FACTOR_CONGELADO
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
        if self.destello > 0:
            self.destello -= mult
        if self.destello > 0:
            estado = "golpe"
        elif self.freeze_timer > 0:
            estado = "hielo"
        elif self.fire_timer > 0:
            estado = "fuego"
        elif self.poison_timer > 0:
            estado = "veneno"
        else:
            estado = None
        if estado != self._tinte_actual:
            self._tinte_actual = estado
            tinte = {"golpe": C(255, 255, 255), "hielo": C(140, 200, 255), "fuego": C(255, 150, 90),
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
        self.damage, rango_px, self.cooldown = nucleo.stats_torre(self.tipo, self.stats, PERFIL_JUGADOR["mejoras"])
        # Bonus de altura: +1 de rango por cada nivel de altura de la celda
        self.range = rango_px * PX + (self.alt if self.stats["rango"] > 0 else 0)
        self.range_sq = self.range * self.range

    def _build_body(self):
        """Cada torre tiene su propio modelo. `cabeza` (si existe) gira hacia el objetivo;
        `_anims` son pequeñas animaciones (cristales que giran, llamas, burbujas...)."""
        self.modelo = Entity(parent=self)
        self.cabeza = None
        self._anims = []
        self._retroceso = 0.0
        constructor = getattr(self, "_torre_" + self.tipo, None) or self._torre_generica
        self.h, self.boca = constructor(self.modelo)
        self._fusionar_estaticas()
        # Sombra de contacto bajo la base
        Entity(parent=self, model="circle", rotation_x=90, y=0.02, scale=1.25,
               color=C(0, 0, 0, 85), unlit=True)
        self.pips = Entity(parent=self, y=self.h + 0.22)
        # Aro de rango
        self.aro = Entity(parent=self, model="circle", rotation_x=90, y=0.06,
                          scale=max(self.range * 2, 1.2), color=C(255, 235, 130, 55), unlit=True,
                          enabled=False, double_sided=True)

    def _fusionar_estaticas(self):
        """Une en una sola malla las piezas que no se mueven ni brillan (muchas menos llamadas de dibujo)."""
        m = self.modelo
        dinamicas = {self.cabeza, getattr(self, "orbe", None)}

        def brilla(e):
            return getattr(e, "unlit", False) or any(brilla(c) for c in e.children)
        estatico = Entity(parent=m)
        for c in list(m.children):
            if c is estatico or c in dinamicas or brilla(c):
                continue
            c.parent = estatico
        if estatico.children:
            estatico.combine()
            estatico.shader = SHADER_MUNDO

    # --- piezas comunes ---
    def _p(self, padre, modelo, pos, escala, col, **kw):
        return Entity(parent=padre, model=modelo, position=pos, scale=escala, color=col, **kw)

    def _plinto(self, m, piedra, r=0.42):
        """Base de piedra octogonal con escalón y piedras sueltas alrededor."""
        self._p(m, Cylinder(8), (0, 0, 0), (r * 2 + 0.14, 0.1, r * 2 + 0.14), piedra.tint(-0.18))
        self._p(m, Cylinder(8), (0, 0.1, 0), (r * 2, 0.1, r * 2), piedra.tint(-0.06))
        for k in range(5):
            a = k * 1.3 + 0.4
            self._p(m, "icosphere", (math.cos(a) * (r + 0.1), 0.04, math.sin(a) * (r + 0.1)),
                    (0.07, 0.045, 0.06), piedra.tint(-0.1 + 0.04 * (k % 3)))

    def _almenas(self, m, y, r, col, n=8, tam=0.12):
        for k in range(n):
            a = k * 2 * math.pi / n
            self._p(m, "cube", (math.cos(a) * r, y, math.sin(a) * r), (tam, tam * 1.2, tam), col,
                    rotation_y=-math.degrees(a))

    def _bandas(self, m, ys, r, col, lados=8):
        for y in ys:
            self._p(m, Cylinder(lados), (0, y, 0), (r * 2 + 0.04, 0.05, r * 2 + 0.04), col)

    # --- modelos de cada torre (devuelven (altura_total, altura_de_disparo)) ---
    def _torre_arquera(self, m):
        madera, madera_c = C(122, 84, 48), C(160, 116, 70)
        piedra = C(140, 134, 124)
        self._plinto(m, piedra)
        for sx in (-1, 1):  # patas de troncos, algo inclinadas hacia dentro
            for sz in (-1, 1):
                self._p(m, Cylinder(6), (0.29 * sx, 0.18, 0.29 * sz), (0.1, 1.32, 0.1), madera,
                        rotation=(-4 * sz, 0, 4 * sx))
        for (ry, ox, oz) in ((0, 0, 0.29), (0, 0, -0.29), (90, 0.29, 0), (90, -0.29, 0)):  # aspas
            for giro in (40, -40):
                e = Entity(parent=m, position=(ox, 0.78, oz), rotation_y=ry)
                self._p(e, "cube", (0, 0, 0), (0.75, 0.05, 0.04), madera.tint(-0.05), rotation_z=giro)
        self._p(m, "cube", (0, 1.47, 0), (0.86, 0.09, 0.86), madera_c)  # plataforma
        for (x, z, sx, sz) in ((0, 0.41, 0.86, 0.04), (0, -0.41, 0.86, 0.04), (0.41, 0, 0.04, 0.86), (-0.41, 0, 0.04, 0.86)):
            self._p(m, "cube", (x, 1.66, z), (sx, 0.05, sz), madera)
        for sx in (-1, 1):
            for sz in (-1, 1):
                self._p(m, "cube", (0.4 * sx, 1.85, 0.4 * sz), (0.06, 0.8, 0.06), madera)
        self._p(m, Cone(4), (0, 2.42, 0), (1.25, 0.6, 1.25), C(165, 58, 42), rotation_y=45)  # tejado
        self._p(m, "cube", (0, 2.85, 0), (0.03, 0.4, 0.03), madera)
        bandera = self._p(m, "quad", (0.13, 2.95, 0), (0.24, 0.14), C(60, 110, 200), unlit=True, double_sided=True)
        self._anims.append(lambda t, b=bandera: setattr(b, "rotation_y", math.sin(t * 3) * 25))
        # Arquero (cabeza giratoria)
        self.cabeza = Entity(parent=m, y=1.52)
        self._p(self.cabeza, Cylinder(6), (0, 0, 0), (0.2, 0.28, 0.2), C(60, 110, 55))
        self._p(self.cabeza, "sphere", (0, 0.36, 0), 0.15, C(236, 196, 160))
        self._p(self.cabeza, Cone(6), (0, 0.47, -0.01), (0.19, 0.17, 0.19), C(45, 90, 45))
        for k in range(5):  # arco
            a = (k - 2) * 0.45
            self._p(self.cabeza, "cube", (0, 0.22 + math.sin(a) * 0.16, 0.17 + math.cos(a) * 0.05), (0.025, 0.07, 0.025),
                    madera.tint(-0.1), rotation_x=math.degrees(a))
        return 3.0, 1.85

    def _torre_canon(self, m):
        piedra, piedra_c = C(108, 108, 118), C(140, 140, 150)
        metal = C(48, 48, 56)
        self._plinto(m, piedra)
        self._p(m, Cylinder(12), (0, 0.2, 0), (0.86, 0.55, 0.86), piedra)
        self._bandas(m, (0.36, 0.62), 0.43, piedra_c, 12)
        self._p(m, Cylinder(12), (0, 0.75, 0), (0.98, 0.1, 0.98), piedra_c)
        self._almenas(m, 0.92, 0.42, piedra_c, n=10, tam=0.13)
        self._p(m, "cube", (0, 0.45, 0.43), (0.2, 0.24, 0.04), C(30, 26, 24))  # tronera
        self.cabeza = Entity(parent=m, y=0.85)
        self._p(self.cabeza, "cube", (0, 0.09, -0.03), (0.4, 0.14, 0.5), C(112, 76, 44))  # cureña
        for sx in (-1, 1):
            self._p(self.cabeza, Cylinder(10, direction=(1, 0, 0)), (0.2 * sx - (0.06 if sx > 0 else 0), 0.08, 0.08),
                    (0.06, 0.26, 0.26), C(90, 60, 34))
        self.canon = Entity(parent=self.cabeza, y=0.24, rotation_x=-12)
        self._p(self.canon, Cylinder(12, direction=(0, 0, 1)), (0, 0, -0.25), (0.22, 0.22, 0.78), metal)
        self._p(self.canon, Cylinder(12, direction=(0, 0, 1)), (0, 0, 0.45), (0.27, 0.27, 0.1), metal.tint(0.08))
        self._p(self.canon, Cylinder(12, direction=(0, 0, 1)), (0, 0, -0.05), (0.25, 0.25, 0.06), C(150, 120, 60))
        self._p(self.canon, "sphere", (0, 0, -0.27), 0.16, metal)
        for k, (x, z) in enumerate(((0.28, -0.3), (0.34, -0.2), (0.31, -0.25))):  # balas apiladas
            self._p(m, "sphere", (x, 0.86 + (0.08 if k == 2 else 0), z), 0.1, metal)
        self._anims.append(self._anim_retroceso)
        return 1.35, 1.1

    def _anim_retroceso(self, t):
        if self._retroceso > 0:
            self._retroceso = max(0.0, self._retroceso - 0.08)
            self.canon.z = -0.14 * self._retroceso

    def _torre_hielo(self, m):
        piedra = C(150, 170, 190)
        nieve = C(236, 246, 255)
        self._plinto(m, piedra.tint(-0.1))
        self._p(m, Cylinder(6), (0, 0.2, 0), (0.66, 0.95, 0.66), piedra)
        self._p(m, Cylinder(6), (0, 0.2, 0), (0.72, 0.22, 0.72), piedra.tint(-0.12))
        self._bandas(m, (0.62,), 0.33, piedra.tint(0.12), 6)
        self._p(m, Cylinder(6), (0, 1.12, 0), (0.86, 0.12, 0.86), nieve)  # cornisa nevada
        for k in range(9):  # carámbanos
            a = k * 2 * math.pi / 9
            self._p(m, Cone(4), (math.cos(a) * 0.38, 1.03, math.sin(a) * 0.38), (0.06, 0.16 + 0.06 * (k % 3), 0.06),
                    C(200, 235, 255), rotation_x=180)
        for (x, z) in ((0.18, 0.31), (-0.3, -0.1)):  # escarcha en la pared
            self._p(m, "icosphere", (x, 0.5, z), (0.08, 0.05, 0.05), nieve)
        # Racimo de cristales que gira despacio
        self.cabeza = Entity(parent=m, y=1.25)
        cristal = C(150, 225, 255)
        self._p(self.cabeza, "diamond", (0, 0.42, 0), (0.28, 0.8, 0.28), cristal, unlit=True)
        for k in range(4):
            a = k * math.pi / 2 + 0.4
            self._p(self.cabeza, "diamond", (math.cos(a) * 0.18, 0.2, math.sin(a) * 0.18), (0.13, 0.42, 0.13),
                    C(200, 240, 255), rotation=(math.sin(a) * 28, 0, -math.cos(a) * 28), unlit=True)
        cab = self.cabeza
        self._anims.append(lambda t, c=cab: setattr(c, "rotation_y", t * 25))
        return 2.15, 1.7

    def _torre_veneno(self, m):
        piedra = C(84, 98, 80)
        musgo = C(70, 130, 60)
        hierro = C(52, 50, 56)
        self._plinto(m, piedra)
        self._p(m, Cylinder(8), (0, 0.2, 0), (0.64, 0.78, 0.64), piedra)
        self._bandas(m, (0.35, 0.8), 0.32, C(90, 64, 40), 8)
        for k in range(7):  # musgo
            a = k * 0.9
            self._p(m, "icosphere", (math.cos(a) * 0.31, 0.3 + (k % 3) * 0.2, math.sin(a) * 0.31),
                    (0.08, 0.06, 0.08), musgo.tint(0.05 * (k % 2)))
        # Caldero burbujeante
        self._p(m, Cylinder(10), (0, 0.98, 0), (0.62, 0.3, 0.62), hierro)
        self._p(m, Cylinder(10), (0, 1.25, 0), (0.7, 0.06, 0.7), hierro.tint(0.1))
        self._p(m, Cylinder(10), (0, 1.27, 0), (0.56, 0.02, 0.56), C(110, 255, 90), unlit=True)
        for sx in (-1, 1):  # asas
            self._p(m, "cube", (0.36 * sx, 1.15, 0), (0.04, 0.12, 0.12), hierro)
        # Tubo que gotea veneno
        self._p(m, Cylinder(6), (0.3, 0.55, 0.12), (0.07, 0.6, 0.07), C(120, 110, 70))
        self._p(m, "sphere", (0.3, 0.5, 0.12), 0.08, C(110, 255, 90), unlit=True)
        burbujas = [self._p(m, "sphere", (0, 1.3, 0), 0.07, C(160, 255, 130), unlit=True) for _ in range(3)]

        def burbujear(t, bs=burbujas):
            for k, b in enumerate(bs):
                f = (t * 0.7 + k / 3) % 1.0
                b.position = (math.cos(k * 2.1) * 0.12, 1.28 + f * 0.4, math.sin(k * 2.1) * 0.12)
                b.scale = 0.08 * (1 - f) + 0.02
        self._anims.append(burbujear)
        return 1.7, 1.45

    def _torre_fuego(self, m):
        basalto = C(58, 46, 48)
        lava = C(255, 110, 30)
        self._plinto(m, basalto.tint(0.1))
        self._p(m, Cylinder(6), (0, 0.2, 0), (0.7, 1.05, 0.7), basalto)
        self._p(m, Cylinder(6), (0, 0.2, 0), (0.78, 0.25, 0.78), basalto.tint(-0.1))
        for k in range(6):  # grietas de lava
            a = k * math.pi / 3 + math.pi / 6
            self._p(m, "cube", (math.cos(a) * 0.31, 0.62 + (k % 2) * 0.12, math.sin(a) * 0.31), (0.05, 0.38, 0.03),
                    lava, rotation=(0, -math.degrees(a) + 90, 8 * (1 if k % 2 else -1)), unlit=True)
        self._bandas(m, (1.0,), 0.36, lava.tint(-0.25), 6)
        for k in range(4):  # cuernos
            a = k * math.pi / 2 + math.pi / 4
            self._p(m, Cone(5), (math.cos(a) * 0.36, 1.38, math.sin(a) * 0.36), (0.09, 0.32, 0.09), C(40, 34, 36),
                    rotation=(math.sin(a) * 25, 0, -math.cos(a) * 25))
        self._p(m, Cone(8), (0, 1.38, 0), (0.78, 0.36, 0.78), C(40, 36, 40), rotation_x=180)  # brasero
        self._p(m, Cylinder(8), (0, 1.54, 0), (0.7, 0.04, 0.7), C(255, 80, 20), unlit=True)
        llamas = []
        for (x, z, r, h, col, off) in ((0, 0, 0.3, 0.62, C(255, 90, 20), 0.0),
                                       (0.12, 0.08, 0.2, 0.42, C(255, 120, 30), 0.7),
                                       (-0.12, -0.06, 0.2, 0.46, C(255, 120, 30), 1.9),
                                       (0.02, -0.02, 0.18, 0.44, C(255, 190, 60), 1.3),
                                       (0, 0.02, 0.1, 0.3, C(255, 245, 170), 2.1)):
            llamas.append((self._p(m, Cone(5), (x, 1.56 + h / 2, z), (r, h, r), col, unlit=True), h, off))
        for k in range(3):  # brasas
            self._p(m, "diamond", (math.cos(k * 2.1) * 0.22, 1.6, math.sin(k * 2.1) * 0.22), 0.06, C(255, 200, 80), unlit=True)

        def llamear(t, ls=llamas):
            for (e, h, off) in ls:
                f = 1 + math.sin(t * 13 + off) * 0.14 + math.sin(t * 7.3 + off * 2) * 0.1
                e.scale_y = h * f
                e.y = 1.56 + h * f / 2
                e.rotation_y = t * 60 + off * 40
        self._anims.append(llamear)
        return 2.3, 1.85

    def _torre_magia(self, m):
        piedra = C(96, 72, 130)
        oro = C(230, 190, 80)
        self._plinto(m, C(110, 100, 125))
        self._p(m, Cylinder(8), (0, 0.2, 0), (0.56, 1.3, 0.56), piedra)
        self._p(m, Cylinder(8), (0, 0.2, 0), (0.64, 0.2, 0.64), piedra.tint(-0.12))
        self._bandas(m, (0.62, 1.05, 1.45), 0.28, oro, 8)
        for k in range(4):  # runas brillantes
            a = k * math.pi / 2
            self._p(m, "cube", (math.cos(a) * 0.285, 0.85, math.sin(a) * 0.285), (0.08, 0.12, 0.02),
                    C(230, 150, 255), rotation_y=-math.degrees(a) + 90, unlit=True)
        self._p(m, Cone(8), (0, 1.72, 0), (0.62, 0.5, 0.62), C(70, 50, 110))
        for k in range(4):  # garras doradas que sostienen el cristal
            a = k * math.pi / 2 + math.pi / 4
            self._p(m, Cone(4), (math.cos(a) * 0.16, 2.0, math.sin(a) * 0.16), (0.05, 0.3, 0.05), oro,
                    rotation=(math.sin(a) * 30, 0, -math.cos(a) * 30))
        # Cristal flotante con anillo de motas orbitando
        self.orbe = Entity(parent=m, y=2.35)
        self._p(self.orbe, "diamond", (0, 0, 0), (0.3, 0.52, 0.3), C(225, 130, 255), unlit=True)
        anillo = Entity(parent=self.orbe)
        for k in range(6):
            a = k * math.pi / 3
            self._p(anillo, "sphere", (math.cos(a) * 0.36, 0, math.sin(a) * 0.36), 0.06, C(255, 200, 255), unlit=True)

        def flotar(t, o=self.orbe, an=anillo):
            o.y = 2.35 + math.sin(t * 2.5) * 0.08
            o.rotation_y = t * 70
            an.rotation_x = 25 + math.sin(t) * 10
            an.rotation_y = -t * 160
        self._anims.append(flotar)
        return 2.7, 2.35

    def _torre_mina(self, m):
        roca = C(126, 112, 98)
        madera = C(120, 82, 46)
        oro = C(255, 205, 70)
        for (x, y, z, r) in ((0, 0.25, -0.1, 0.38), (-0.25, 0.18, 0.05, 0.28), (0.26, 0.17, 0.02, 0.27),
                             (0.05, 0.5, -0.15, 0.26)):
            self._p(m, "icosphere", (x, y, z), (r, r * 0.85, r), roca.tint(random.uniform(-0.05, 0.05)))
        for (x, z) in ((0.18, -0.05), (-0.2, 0.15)):  # vetas de oro
            self._p(m, "diamond", (x, 0.45, z), 0.09, oro, unlit=True)
        self._p(m, "cube", (0, 0.22, 0.2), (0.3, 0.38, 0.1), C(20, 16, 14))  # bocamina
        for sx in (-1, 1):
            self._p(m, "cube", (0.18 * sx, 0.22, 0.26), (0.06, 0.46, 0.06), madera)
        self._p(m, "cube", (0, 0.46, 0.26), (0.46, 0.06, 0.08), madera)
        for sx in (-1, 1):  # raíles
            self._p(m, "cube", (0.08 * sx, 0.02, 0.42), (0.02, 0.02, 0.36), C(90, 90, 96))
        self._p(m, "cube", (0, 0.13, 0.46), (0.24, 0.13, 0.2), C(96, 70, 46))  # vagoneta
        for k in range(4):
            self._p(m, "diamond", (-0.06 + (k % 2) * 0.12, 0.22, 0.42 + (k // 2) * 0.08), 0.07, oro, unlit=True)
        self._p(m, "cube", (-0.3, 0.2, 0.32), (0.03, 0.34, 0.03), madera, rotation_z=25)  # pico
        self._p(m, "cube", (-0.36, 0.35, 0.32), (0.2, 0.03, 0.03), C(110, 110, 120), rotation_z=25)
        return 1.0, 0.8

    def _torre_pozo(self, m):
        piedra = C(130, 130, 140)
        madera = C(112, 78, 46)
        self._p(m, Cylinder(12), (0, 0, 0), (0.76, 0.4, 0.76), piedra)
        self._p(m, Cylinder(12), (0, 0.38, 0), (0.82, 0.06, 0.82), piedra.tint(0.08))
        self._p(m, Cylinder(12), (0, 0.33, 0), (0.6, 0.02, 0.6), C(90, 200, 255), unlit=True)
        for sx in (-1, 1):
            self._p(m, "cube", (0.36 * sx, 0.7, 0), (0.07, 0.7, 0.07), madera)
        self._p(m, Cylinder(8, direction=(1, 0, 0)), (-0.36, 0.86, 0), (0.72, 0.08, 0.08), madera.tint(-0.1))
        self._p(m, Cone(4), (0, 1.22, 0), (1.0, 0.42, 0.7), C(60, 90, 160), rotation_y=45)
        self._p(m, "cube", (0.03, 0.62, 0), (0.02, 0.45, 0.02), C(90, 70, 50))  # cuerda
        self._p(m, Cylinder(8), (0.03, 0.36, 0), (0.1, 0.1, 0.1), madera)  # cubo
        self.orbe = self._p(m, "sphere", (0, 0.65, 0), 0.2, C(120, 220, 255), unlit=True)
        self._anims.append(lambda t, o=self.orbe: setattr(o, "y", 0.62 + math.sin(t * 3) * 0.07))
        return 1.45, 1.0

    def _torre_alm_oro(self, m):
        madera, yeso = C(120, 84, 48), C(226, 210, 180)
        oro = C(255, 210, 80)
        self._p(m, "cube", (0, 0.06, 0), (0.86, 0.12, 0.72), C(120, 116, 110))
        self._p(m, "cube", (0, 0.4, 0), (0.76, 0.56, 0.62), yeso)
        for sx in (-1, 1):  # vigas
            self._p(m, "cube", (0.37 * sx, 0.4, 0.31), (0.05, 0.56, 0.03), madera)
        self._p(m, "cube", (0, 0.66, 0.31), (0.78, 0.05, 0.03), madera)
        self._p(m, "cube", (0, 0.3, 0.32), (0.22, 0.36, 0.02), madera.tint(-0.1))  # puerta
        for s in (-1, 1):  # tejado a dos aguas
            self._p(m, "cube", (0.19 * s, 0.82, 0), (0.48, 0.06, 0.74), C(170, 60, 44), rotation_z=32 * s)
        for k in range(3):  # pilas de monedas
            self._p(m, Cylinder(10), (-0.25 + k * 0.08, 0.12, 0.44), (0.09, 0.05 + 0.05 * k, 0.09), oro)
        self._p(m, "icosphere", (0.3, 0.2, 0.42), (0.12, 0.12, 0.1), C(200, 180, 130))  # saco
        self._p(m, "diamond", (0.3, 0.33, 0.42), 0.06, oro, unlit=True)
        return 1.1, 0.9

    def _torre_alm_mana(self, m):
        piedra = C(78, 64, 120)
        brillo = C(140, 200, 255)
        self._plinto(m, C(100, 96, 120))
        self._p(m, Cylinder(6), (0, 0.2, 0), (0.62, 0.95, 0.62), piedra)
        for y in (0.45, 0.85):
            self._p(m, Cylinder(6), (0, y, 0), (0.66, 0.05, 0.66), brillo, unlit=True)
        self._p(m, Cone(6), (0, 1.27, 0), (0.7, 0.24, 0.7), piedra.tint(-0.1))
        self.orbe = Entity(parent=m, y=1.62)
        self._p(self.orbe, "diamond", (0, 0, 0), (0.24, 0.42, 0.24), brillo, unlit=True)
        self._anims.append(lambda t, o=self.orbe: (setattr(o, "rotation_y", t * 40),
                                                     setattr(o, "y", 1.62 + math.sin(t * 2) * 0.05)))
        return 1.95, 1.4

    def _torre_generica(self, m):
        d = self.stats
        w = d["ancho"] * PX + 0.35
        h = d["altura"] * PX + 0.15
        self._plinto(m, C(130, 126, 120))
        self._p(m, Cylinder(10), (0, 0.2, 0), (w, h, w), C(*d["color_side"]))
        self._p(m, Cylinder(10), (0, h + 0.2, 0), (w + 0.12, 0.1, w + 0.12), C(*d["color_top"]))
        return h + 0.4, h + 0.4

    def _decorar_nivel(self):
        """Lo que se añade al subir de nivel: crece un poco, aro dorado y estandartes."""
        self.modelo.scale = 1 + (self.level - 1) * 0.045
        self.pips.y = self.h * self.modelo.scale_y + 0.22
        if self.level == 2:  # remaches dorados en la base
            for k in range(8):
                a = k * math.pi / 4 + math.pi / 8
                self._p(self.modelo, "diamond", (math.cos(a) * 0.45, 0.2, math.sin(a) * 0.45), (0.07, 0.09, 0.07),
                        COLORS["oro"], unlit=True)
        elif self.level == 3:
            tela = C(*self.stats["color_top"])
            for sx in (-1, 1):
                self._p(self.modelo, "cube", (0.46 * sx, 0.55, 0), (0.03, 0.7, 0.03), C(90, 64, 40))
                self._p(self.modelo, "quad", (0.46 * sx, 0.68, 0.02), (0.16, 0.34), tela, unlit=True, double_sided=True,
                        rotation_y=90)

    def upgrade_cost(self):
        return nucleo.costo_mejora(self.stats["costo"], self.level)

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
            self.damage, self.cooldown = nucleo.mejorar_combate(self.damage, self.cooldown)
            self.range = self.range * nucleo.FACTOR_RANGO_MEJORA
            self.range_sq = self.range * self.range
            self.aro.scale = self.range * 2
        self._decorar_nivel()
        ang = (self.level - 2) * 0.8
        Entity(parent=self.pips, model="diamond", color=COLORS["oro"], unlit=True, scale=(0.1, 0.16, 0.1),
               position=(math.cos(ang) * 0.3, 0, math.sin(ang) * 0.3))
        SONIDOS.play("build")

    def can_attack(self, enemy):
        dx = enemy.x - self.x
        dz = enemy.z - self.z
        return dx * dx + dz * dz <= self.range_sq

    def _producir(self, recurso):
        s = self.session
        arriba = Vec3(0, self.h + 0.4, 0)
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
        if self._anims:
            t = time.time() + self.gx * 0.37
            for anim in self._anims:
                anim(t)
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
        target = nucleo.elegir_objetivo(targets)
        if self.cabeza is not None and self.tipo != "hielo":  # apuntar al objetivo
            self.cabeza.rotation_y = math.degrees(math.atan2(target.x - self.x, target.z - self.z))
        if self.tipo == "canon":
            self._retroceso = 1.0
        origen = self.position + Vec3(0, self.boca * self.modelo.scale_y, 0)
        s.projectiles.append(Projectile(s, origen, target, self.damage, self.tipo))
        self.timer = self.cooldown
        SONIDOS.play(nucleo.sonido_disparo(self.tipo))


# --- PROYECTIL ---
COLORES_PROYECTIL = {
    "hielo": C(140, 230, 255), "veneno": C(100, 255, 100),
    "fuego": C(255, 130, 0), "magia": C(255, 100, 255),
    "canon": C(255, 120, 90),
}


class Projectile(Entity):
    def __init__(self, session, pos, target, damage, tipo):
        col = COLORES_PROYECTIL.get(tipo, C(255, 255, 180))
        # Forma propia por tipo: flecha, bala de cañón, esquirla de hielo, gota tóxica, bola de fuego, rayo arcano
        forma = {
            "arquera": ("cube", (0.04, 0.04, 0.5), C(120, 84, 48), False),
            "canon": ("sphere", 0.24, C(40, 40, 46), False),
            "hielo": ("diamond", (0.12, 0.12, 0.42), col, True),
            "veneno": ("sphere", 0.2, col, True),
            "fuego": ("sphere", 0.26, C(255, 160, 40), True),
            "magia": ("diamond", (0.2, 0.2, 0.4), col, True),
        }.get(tipo, ("sphere", 0.16, col, True))
        super().__init__(parent=session.world, model=forma[0], color=forma[2], unlit=forma[3],
                         scale=forma[1], position=pos)
        if tipo == "arquera":  # punta y plumas de la flecha
            Entity(parent=self, model=Cone(4), color=C(200, 200, 210), rotation_x=90, scale=(2.2, 0.2, 2.2), z=0.55)
            Entity(parent=self, model="cube", color=C(240, 240, 240), scale=(3.5, 0.4, 0.2), z=-0.42)
        elif tipo == "fuego":  # núcleo brillante
            Entity(parent=self, model="sphere", color=C(255, 240, 160), unlit=True, scale=0.6)
        self.estela = {"canon": C(120, 118, 115), "fuego": C(255, 120, 30), "magia": C(230, 130, 255),
                       "veneno": C(120, 255, 110), "hielo": C(200, 240, 255)}.get(tipo)
        self._tick = 0
        self.session = session
        self.target = target
        self.damage = damage
        self.tipo = tipo
        self.col = col
        self.active = True
        self.speed = nucleo.velocidad_proyectil(tipo) * PX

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
        self.look_at(objetivo)
        if self.tipo == "magia":
            self.rotation_z += 25 * mult
        self._tick += 1
        if self.estela and self._tick % 3 == 0:
            self.session.add_estela(self.position, self.estela)

    def _hit(self):
        s = self.session
        t = self.target
        t.health -= self.damage
        t.destello = 4
        heavy = self.tipo in ("canon", "magia")
        s.add_text(t.position, str(self.damage), self.col, crit=heavy)
        s.add_burst(t.position + Vec3(0, t.r, 0), self.col, 5 if heavy else 2)
        if self.tipo == "canon":  # explosión con humo
            s.add_burst(t.position + Vec3(0, t.r, 0), C(255, 200, 80), 4)
            s.add_burst(t.position + Vec3(0, t.r, 0), C(110, 105, 100), 4)
        inmune = t.data.get("inmune", ())
        if self.tipo == "hielo" and "hielo" not in inmune:
            t.freeze_timer = nucleo.DURACION_CONGELACION
        elif self.tipo == "veneno" and "veneno" not in inmune:
            t.poison_stacks += 1
            t.poison_timer = nucleo.duracion_veneno(PERFIL_JUGADOR["mejoras"])
        elif self.tipo == "fuego" and "fuego" not in inmune:
            t.fire_timer = nucleo.DURACION_FUEGO
        if self.tipo == "magia" and nucleo.tiene_area_arcana(PERFIL_JUGADOR["mejoras"]):
            for e in s.enemies:
                if e is not t:
                    dx, dz = e.x - t.x, e.z - t.z
                    if dx * dx + dz * dz < (nucleo.RADIO_AREA_ARCANA * PX) ** 2:
                        splash = nucleo.dano_area_arcana(self.damage)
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
            self.paths = niveles.construir_caminos(self.nivel, escala=3)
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
        # Luz y niebla según el bioma
        visual3d.ambiente(visual3d.AMBIENTE_DESIERTO if self.es_desierto else visual3d.AMBIENTE_BOSQUE)
        SKY.color = C(232, 212, 178) if self.es_desierto else C(158, 194, 235)
        # Collider plano invisible para detectar el ratón (la celda exacta se refina por altura)
        self.ground = Entity(parent=self.world, model="plane", collider="box", visible=False,
                             scale=(GRID_W, 1, GRID_H), position=(GRID_W / 2, 0, GRID_H / 2))
        # Terreno: una única malla con mesetas, bordes iluminados y paredes con estratos
        Entity(parent=self.world, model=self._mesh_terreno(suelo_col, suelo_col2), double_sided=True)
        # Camino: una única malla (siempre a nivel 0), con bordes más oscuros y huellas
        Entity(parent=self.world, model=self._mesh_camino(camino_col), double_sided=True)

        # Decoración (todo se fusiona en una sola malla: un único draw call)
        self.deco_cells = set()
        self._decorar(suelo_col, suelo_col2)
        self._construir_isla()
        self._crear_nubes()

        # Castillo al final de CADA camino
        metas = []
        for path in self.paths:
            g = path[-1]
            if g not in metas:
                metas.append(g)
        for g in metas:
            self._build_castle(cell_pos(*g))
        # Portales de aparición (uno por entrada distinta)
        self.portales = []
        inicios = []
        for path in self.paths:
            if path[0] not in inicios:
                inicios.append(path[0])
                self._build_portal(cell_pos(*path[0]), path)

    # -- decoración del mapa --
    def _celda_libre(self, gx, gy, margen_camino=0):
        if not (1 <= gx < GRID_W - 1 and 1 <= gy < GRID_H - 1):
            return False
        if (gx, gy) in self.deco_cells or (gx, gy) in self.castle_cells:
            return False
        for ox in range(-margen_camino, margen_camino + 1):
            for oy in range(-margen_camino, margen_camino + 1):
                if (gx + ox, gy + oy) in self.path_cells:
                    return False
        return True

    def _suelo(self, gx, gy):
        return self.alturas.get((gx, gy), 0) * ALTURA_PASO

    def _decorar(self, suelo_col, suelo_col2):
        deco = Entity(parent=self.world)
        rnd = random.random
        # Objetos grandes: ocupan su celda (no se puede construir encima)
        grandes = 150
        intentos = 0
        while grandes > 0 and intentos < 4000:
            intentos += 1
            gx, gy = random.randint(1, GRID_W - 2), random.randint(1, GRID_H - 2)
            if not self._celda_libre(gx, gy):
                continue
            # Más densidad lejos del camino: se ven "bosquecillos" y quedan huecos para construir
            cerca = any((gx + ox, gy + oy) in self.path_cells for ox in (-2, 0, 2) for oy in (-2, 0, 2))
            if cerca and rnd() < 0.7:
                continue
            self.deco_cells.add((gx, gy))
            grandes -= 1
            p = cell_pos(gx, gy, self._suelo(gx, gy)) + Vec3(random.uniform(-0.15, 0.15), 0, random.uniform(-0.15, 0.15))
            r = rnd()
            if self.es_desierto:
                if r < 0.45:
                    self._deco_cactus(deco, p)
                elif r < 0.75:
                    self._deco_rocas(deco, p, C(196, 140, 96))
                elif r < 0.9:
                    self._deco_arbusto_seco(deco, p)
                else:
                    self._deco_palmera(deco, p)
            else:
                if r < 0.42:
                    self._deco_pino(deco, p)
                elif r < 0.74:
                    self._deco_arbol(deco, p, suelo_col2)
                elif r < 0.88:
                    self._deco_rocas(deco, p, C(128, 128, 134))
                else:
                    self._deco_arbusto(deco, p, suelo_col2)
        # Detalles pequeños: no bloquean la construcción
        for _ in range(420):
            gx, gy = random.randint(1, GRID_W - 2), random.randint(1, GRID_H - 2)
            if (gx, gy) in self.path_cells or (gx, gy) in self.castle_cells or (gx, gy) in self.deco_cells:
                continue
            p = cell_pos(gx, gy, self._suelo(gx, gy)) + Vec3(random.uniform(-0.4, 0.4), 0, random.uniform(-0.4, 0.4))
            if self.es_desierto:
                if rnd() < 0.7:
                    self._deco_piedrita(deco, p, C(205, 160, 115))
                else:
                    self._deco_hueso(deco, p)
            else:
                r = rnd()
                if r < 0.5:
                    self._deco_hierba(deco, p, suelo_col)
                elif r < 0.85:
                    self._deco_flores(deco, p)
                elif r < 0.95:
                    self._deco_piedrita(deco, p, C(140, 140, 146))
                else:
                    self._deco_seta(deco, p)
        # Piedras sueltas en los bordes del camino
        for (gx, gy) in self.path_cells:
            if rnd() > 0.10:
                continue
            for (nx, ny) in ((gx + 1, gy), (gx - 1, gy), (gx, gy + 1), (gx, gy - 1)):
                if (nx, ny) not in self.path_cells and (nx, ny) not in self.castle_cells and 0 <= nx < GRID_W and 0 <= ny < GRID_H:
                    borde = Vec3((gx + nx) / 2 + 0.5, 0, (gy + ny) / 2 + 0.5)
                    self._deco_piedrita(deco, borde, C(165, 158, 148) if not self.es_desierto else C(190, 150, 110))
                    break
        deco.combine()
        deco.shader = SHADER_MUNDO

    @staticmethod
    def _parte(padre, modelo, pos, escala, col, **kw):
        return Entity(parent=padre, model=modelo, position=pos, scale=escala, color=col, **kw)

    def _deco_pino(self, d, p):
        s = random.uniform(0.8, 1.35)
        tronco = C(92, 62, 38)
        verde = C(30, 92 + random.randint(-12, 12), 52)
        self._parte(d, Cylinder(6), p, (0.22 * s, 0.6 * s, 0.22 * s), tronco)
        for i, (r, h) in enumerate(((1.25, 0.95), (1.0, 0.85), (0.7, 0.75))):
            self._parte(d, Cone(7), p + Vec3(0, (0.95 + i * 0.55) * s, 0), (r * s, h * s, r * s),
                        verde.tint(0.05 * i), rotation_y=random.uniform(0, 60))
        self._parte(d, Cone(5), p + Vec3(0, 2.25 * s, 0), (0.12 * s, 0.25 * s, 0.12 * s), verde.tint(0.15))

    def _deco_arbol(self, d, p, base):
        s = random.uniform(0.85, 1.3)
        tronco = C(110, 74, 44)
        hoja = color.Color(base.r * 0.62, base.g * 0.62, base.b * 0.55, 1).tint(random.uniform(-0.05, 0.05))
        alto = 0.9 * s
        self._parte(d, Cylinder(6), p, (0.24 * s, alto, 0.24 * s), tronco)
        self._parte(d, "cube", p + Vec3(0.16 * s, alto * 0.7, 0), (0.08 * s, 0.4 * s, 0.08 * s), tronco, rotation_z=-40)
        copa = p + Vec3(0, alto + 0.35 * s, 0)
        for (ox, oy, oz, r) in ((0, 0.15, 0, 0.62), (0.4, -0.05, 0.1, 0.45), (-0.35, 0, -0.15, 0.48),
                                (0.05, 0.05, 0.4, 0.42), (0, 0.55, 0, 0.42)):
            self._parte(d, "icosphere", copa + Vec3(ox, oy, oz) * s, r * s,
                        hoja.tint(random.uniform(-0.04, 0.08)), rotation_y=random.uniform(0, 90))

    def _deco_arbusto(self, d, p, base):
        hoja = color.Color(base.r * 0.7, base.g * 0.75, base.b * 0.6, 1)
        for _ in range(3):
            self._parte(d, "icosphere", p + Vec3(random.uniform(-0.25, 0.25), 0.18, random.uniform(-0.25, 0.25)),
                        random.uniform(0.22, 0.32), hoja.tint(random.uniform(-0.06, 0.06)))
        if random.random() < 0.5:  # bayas
            for _ in range(4):
                self._parte(d, "icosphere", p + Vec3(random.uniform(-0.3, 0.3), random.uniform(0.25, 0.45),
                                                    random.uniform(-0.3, 0.3)), 0.05, C(200, 40, 60))

    def _deco_rocas(self, d, p, col):
        for i in range(random.randint(1, 3)):
            r = random.uniform(0.22, 0.42) / (1 + i * 0.4)
            self._parte(d, "icosphere", p + Vec3(random.uniform(-0.25, 0.25), r * 0.45, random.uniform(-0.25, 0.25)),
                        (r * random.uniform(1.0, 1.4), r * random.uniform(0.6, 0.9), r), col.tint(random.uniform(-0.08, 0.06)),
                        rotation_y=random.uniform(0, 180))

    def _deco_piedrita(self, d, p, col):
        r = random.uniform(0.06, 0.12)
        self._parte(d, "icosphere", p + Vec3(0, r * 0.3, 0), (r * 1.3, r * 0.6, r),
                    col.tint(random.uniform(-0.08, 0.06)), rotation_y=random.uniform(0, 180))

    def _deco_hierba(self, d, p, base):
        verde = color.Color(base.r * 0.8, base.g * 0.9, base.b * 0.7, 1)
        for _ in range(3):
            self._parte(d, Cone(3), p + Vec3(random.uniform(-0.12, 0.12), 0.1, random.uniform(-0.12, 0.12)),
                        (0.07, random.uniform(0.18, 0.3), 0.07), verde.tint(random.uniform(-0.05, 0.08)),
                        rotation=(random.uniform(-15, 15), random.uniform(0, 120), random.uniform(-15, 15)))

    def _deco_flores(self, d, p):
        col = random.choice((C(250, 245, 240), C(250, 210, 60), C(230, 80, 90), C(170, 120, 230), C(250, 150, 190)))
        for _ in range(random.randint(2, 4)):
            q = p + Vec3(random.uniform(-0.18, 0.18), 0, random.uniform(-0.18, 0.18))
            self._parte(d, "cube", q + Vec3(0, 0.07, 0), (0.02, 0.14, 0.02), C(60, 120, 50))
            self._parte(d, "diamond", q + Vec3(0, 0.15, 0), (0.09, 0.05, 0.09), col)

    def _deco_seta(self, d, p):
        self._parte(d, Cylinder(5), p, (0.07, 0.12, 0.07), C(235, 225, 205))
        self._parte(d, "icosphere", p + Vec3(0, 0.13, 0), (0.1, 0.05, 0.1), C(200, 45, 40))

    def _deco_cactus(self, d, p):
        s = random.uniform(0.8, 1.3)
        verde = C(70, 140, 80).tint(random.uniform(-0.06, 0.04))
        alto = 1.3 * s
        self._parte(d, Cylinder(8), p, (0.3 * s, alto, 0.3 * s), verde)
        self._parte(d, "icosphere", p + Vec3(0, alto, 0), 0.15 * s, verde)
        for lado in random.sample((-1, 1), random.randint(1, 2)):
            codo = p + Vec3(0.28 * s * lado, alto * random.uniform(0.35, 0.55), 0)
            self._parte(d, Cylinder(6), codo - Vec3(0.14 * s * lado, 0, 0), (0.18 * s, 0.18 * s, 0.18 * s), verde,
                        rotation_z=90)
            self._parte(d, Cylinder(6), codo, (0.18 * s, 0.5 * s, 0.18 * s), verde)
            self._parte(d, "icosphere", codo + Vec3(0, 0.5 * s, 0), 0.09 * s, verde)
        if random.random() < 0.4:  # flor
            self._parte(d, "diamond", p + Vec3(0, alto + 0.15 * s, 0), 0.14, C(240, 90, 140))

    def _deco_arbusto_seco(self, d, p):
        rama = C(140, 105, 70)
        for i in range(6):
            self._parte(d, "cube", p + Vec3(0, 0.22, 0), (0.035, 0.5, 0.035), rama,
                        rotation=(random.uniform(-45, 45), i * 30, random.uniform(-45, 45)))

    def _deco_palmera(self, d, p):
        tronco = C(150, 115, 72)
        s = random.uniform(0.9, 1.2)
        inclina = random.uniform(-0.25, 0.25)
        for i in range(6):
            self._parte(d, Cylinder(6), p + Vec3(inclina * i * 0.25 * s, i * 0.35 * s, 0),
                        (0.22 * s - i * 0.015, 0.36 * s, 0.22 * s - i * 0.015), tronco.tint(0.04 * (i % 2)))
        cima = p + Vec3(inclina * 1.5 * s, 2.1 * s, 0)
        for k in range(7):
            self._parte(d, "cube", cima + Vec3(math.sin(k * 0.9) * 0.45, -0.1, math.cos(k * 0.9) * 0.45) * s,
                        (0.14 * s, 0.03, 1.0 * s), C(70, 140, 60).tint(random.uniform(-0.05, 0.05)),
                        rotation=(20, math.degrees(k * 0.9), 0))
        for k in range(3):
            self._parte(d, "icosphere", cima + Vec3(math.sin(k * 2.1) * 0.12, -0.15, math.cos(k * 2.1) * 0.12), 0.08,
                        C(110, 80, 40))

    def _deco_hueso(self, d, p):
        hueso = C(238, 230, 210)
        rot = random.uniform(0, 180)
        self._parte(d, "cube", p + Vec3(0, 0.04, 0), (0.3, 0.05, 0.05), hueso, rotation_y=rot)
        for s in (-1, 1):
            q = p + Vec3(math.cos(math.radians(rot)) * 0.15 * s, 0.05, -math.sin(math.radians(rot)) * 0.15 * s)
            self._parte(d, "icosphere", q, 0.045, hueso)

    def _construir_isla(self):
        """Base de tierra bajo el mapa, playa, agua con dos tonos y rocas en el mar."""
        tierra = C(112, 84, 58) if not self.es_desierto else C(176, 132, 90)
        arena = C(226, 208, 160) if not self.es_desierto else C(236, 210, 165)
        agua = C(46, 110, 165) if not self.es_desierto else C(70, 150, 160)
        agua_clara = C(80, 165, 190) if not self.es_desierto else C(110, 190, 185)
        Entity(parent=self.world, model="cube", position=(GRID_W / 2, -1.51, GRID_H / 2),
               scale=(GRID_W, 3, GRID_H), color=tierra)
        Entity(parent=self.world, model="cube", position=(GRID_W / 2, -0.5, GRID_H / 2),
               scale=(GRID_W + 2.4, 0.56, GRID_H + 2.4), color=arena)
        Entity(parent=self.world, model="plane", position=(GRID_W / 2, -0.36, GRID_H / 2),
               scale=(GRID_W + 16, 1, GRID_H + 16), color=agua_clara)
        Entity(parent=self.world, model="plane", position=(GRID_W / 2, -0.4, GRID_H / 2),
               scale=900, color=agua)
        # Rocas en el agua alrededor de la isla
        rocas = Entity(parent=self.world)
        for _ in range(40):
            lado = random.randint(0, 3)
            if lado < 2:
                x = random.uniform(-6, GRID_W + 6)
                z = random.choice((random.uniform(-7, -2.5), random.uniform(GRID_H + 2.5, GRID_H + 7)))
            else:
                z = random.uniform(-6, GRID_H + 6)
                x = random.choice((random.uniform(-7, -2.5), random.uniform(GRID_W + 2.5, GRID_W + 7)))
            self._deco_rocas(rocas, Vec3(x, -0.45, z), C(120, 118, 125) if not self.es_desierto else C(180, 130, 95))
        rocas.combine()
        rocas.shader = SHADER_MUNDO

    def _crear_nubes(self):
        """Nubes que pasan despacio por los bordes del mapa (no tapan el centro)."""
        self.nubes = []
        if self.es_desierto:
            return
        for i in range(12):
            nube = Entity(parent=self.world)
            for _ in range(random.randint(3, 5)):
                Entity(parent=nube, model="icosphere", color=C(250, 250, 255),
                       position=(random.uniform(-2.2, 2.2), random.uniform(-0.3, 0.5), random.uniform(-1, 1)),
                       scale=(random.uniform(1.2, 2.0), random.uniform(0.8, 1.1), random.uniform(1.0, 1.5)))
            nube.combine()
            nube.shader = SHADER_MUNDO
            borde = random.choice((random.uniform(-25, -8), random.uniform(GRID_H + 8, GRID_H + 25)))
            nube.position = (random.uniform(-30, GRID_W + 30), random.uniform(12, 17), borde)
            self.nubes.append(nube)

    def _animar_mapa(self, dt):
        for n in self.nubes:
            n.x += dt * 0.8
            if n.x > GRID_W + 35:
                n.x = -35
        t = time.time()
        for (anillo, nucleo_p, chispas) in self.portales:
            anillo.rotation_z += dt * 90
            nucleo_p.rotation_z -= dt * 140
            s = 1 + math.sin(t * 3) * 0.06
            nucleo_p.scale = (1.05 * s, 1.5 * s, 1)
            for k, c in enumerate(chispas):
                a = t * 1.6 + k * (2 * math.pi / len(chispas))
                c.position = (math.cos(a) * 0.75, 1.0 + math.sin(a) * 0.95, 0)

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

    @staticmethod
    def _ruido(paso, amplitud=1.0):
        """Ruido suave (interpolación bilineal de una rejilla aleatoria). Devuelve f(x, y) en [0, amplitud]."""
        coarse = {(cx, cy): random.random() for cx in range(GRID_W // paso + 3) for cy in range(GRID_H // paso + 3)}

        def f(x, y):
            fx, fy = x / paso, y / paso
            x0, y0 = int(fx), int(fy)
            tx, ty = fx - x0, fy - y0
            tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
            a, b = coarse[(x0, y0)], coarse[(x0 + 1, y0)]
            c, d = coarse[(x0, y0 + 1)], coarse[(x0 + 1, y0 + 1)]
            return ((a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty) * amplitud
        return f

    @staticmethod
    def _mezcla(a, b, t):
        t = max(0.0, min(1.0, t))
        return color.Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1)

    def _mesh_terreno(self, col_a, col_b):
        """Malla del terreno: un quad por celda a su altura + paredes con estratos hacia vecinos más bajos.
        Los colores van por vértice con ruido suave (manchas de hierba más clara/oscura)."""
        P = ALTURA_PASO
        mezcla = self._mezcla
        roca = C(150, 140, 122) if not self.es_desierto else C(205, 168, 125)
        pared = C(118, 96, 74) if not self.es_desierto else C(186, 146, 104)
        pared_osc = C(84, 66, 50) if not self.es_desierto else C(150, 112, 78)
        manchas = self._ruido(7)
        detalle = self._ruido(2)
        verts, tris, cols, norms = [], [], [], []

        def quad(v, cs, n):
            b = len(verts)
            verts.extend(v)
            tris.extend([(b, b + 2, b + 1), (b, b + 3, b + 2)])
            cols.extend(cs)
            norms.extend([n] * 4)

        cache = {}

        def col_vertice(x, y, h):
            clave = (x, y, h)
            if clave not in cache:
                c = mezcla(col_a, col_b, manchas(x, y) * 1.7 - 0.35)
                c = c.tint((detalle(x, y) - 0.5) * 0.16)
                cache[clave] = mezcla(c, roca, h / 5 * 0.5)
            return cache[clave]

        for (gx, gy), h in self.alturas.items():
            y = h * P
            # ¿Es borde de una meseta? Entonces el canto se ve más claro (luz en el filo)
            borde = any(self.alturas.get(v, 0) < h for v in ((gx - 1, gy), (gx + 1, gy), (gx, gy - 1), (gx, gy + 1)))
            esq = [(gx, gy), (gx + 1, gy), (gx + 1, gy + 1), (gx, gy + 1)]
            cs = [col_vertice(x, z, h) for (x, z) in esq]
            if borde:
                cs = [c.tint(0.06) for c in cs]
            quad([(x, y, z) for (x, z) in esq], cs, (0, 1, 0))
            # Paredes hacia vecinos más bajos (el borde del mapa cuenta como nivel 0), por estratos
            for (nx, ny, n) in ((gx - 1, gy, (-1, 0, 0)), (gx + 1, gy, (1, 0, 0)),
                                (gx, gy - 1, (0, 0, -1)), (gx, gy + 1, (0, 0, 1))):
                hn = self.alturas.get((nx, ny), 0)
                if hn >= h:
                    continue
                for lvl in range(hn, h):
                    y0, y1 = lvl * P, (lvl + 1) * P
                    tono = 0.05 if lvl % 2 else -0.03
                    abajo = mezcla(pared_osc, pared, lvl / 5).tint(tono)
                    arriba = mezcla(pared, roca, (lvl + 1) / 5 * 0.6).tint(tono + 0.03)
                    if lvl == h - 1:  # el filo superior con un poco de hierba
                        arriba = mezcla(arriba, col_vertice(gx, gy, h), 0.45)
                    if n[0] == -1:
                        v = [(gx, y0, gy), (gx, y0, gy + 1), (gx, y1, gy + 1), (gx, y1, gy)]
                    elif n[0] == 1:
                        v = [(gx + 1, y0, gy), (gx + 1, y0, gy + 1), (gx + 1, y1, gy + 1), (gx + 1, y1, gy)]
                    elif n[2] == -1:
                        v = [(gx, y0, gy), (gx + 1, y0, gy), (gx + 1, y1, gy), (gx, y1, gy)]
                    else:
                        v = [(gx, y0, gy + 1), (gx + 1, y0, gy + 1), (gx + 1, y1, gy + 1), (gx, y1, gy + 1)]
                    quad(v, [abajo, abajo, arriba, arriba], n)
        return Mesh(vertices=verts, triangles=tris, colors=cols, normals=norms, mode="triangle")

    def _mesh_camino(self, col):
        """Camino de tierra: tono con ruido, bordes más oscuros y una franja central más gastada."""
        y = 0.02
        detalle = self._ruido(2)
        oscuro = col.tint(-0.16)
        claro = col.tint(0.06)
        celdas = self.path_cells
        verts, tris, cols, norms = [], [], [], []

        def es_borde(x, z):
            # Un vértice es borde si alguna de las 4 celdas que lo rodean no es camino
            return any(c not in celdas for c in ((x - 1, z - 1), (x, z - 1), (x - 1, z), (x, z)))

        for (gx, gy) in sorted(celdas):
            b = len(verts)
            esq = [(gx, gy), (gx + 1, gy), (gx + 1, gy + 1), (gx, gy + 1)]
            verts += [(x, y, z) for (x, z) in esq]
            tris += [(b, b + 2, b + 1), (b, b + 3, b + 2)]
            for (x, z) in esq:
                base = oscuro if es_borde(x, z) else claro
                cols.append(base.tint((detalle(x, z) - 0.5) * 0.14))
            norms += [(0, 1, 0)] * 4
        return Mesh(vertices=verts, triangles=tris, colors=cols, normals=norms, mode="triangle")

    def _build_castle(self, p):
        """Castillo: torreones en las esquinas, murallas con almenas, torreón central con tejado,
        puerta con arco, antorchas, estandartes y bloques de piedra a dos tonos."""
        piedra, piedra_c, techo = C(118, 116, 126), C(150, 148, 160), C(178, 48, 44)
        madera = C(101, 67, 33)
        cast = Entity(parent=self.world)
        # Plataforma escalonada
        Entity(parent=cast, model="cube", position=p + Vec3(0, 0.08, 0), scale=(6.2, 0.16, 6.2), color=piedra.tint(-0.2))
        Entity(parent=cast, model="cube", position=p + Vec3(0, 0.2, 0), scale=(5.6, 0.16, 5.6), color=piedra.tint(-0.1))
        # Murallas
        for (ox, oz, sx, sz) in ((0, -2.4, 4.6, 0.55), (0, 2.4, 4.6, 0.55),
                                 (-2.4, 0, 0.55, 4.6), (2.4, 0, 0.55, 4.6)):
            Entity(parent=cast, model="cube", position=p + Vec3(ox, 1.05, oz), scale=(sx, 1.8, sz), color=piedra)
            # Franja de piedra más clara y zócalo
            Entity(parent=cast, model="cube", position=p + Vec3(ox, 1.75, oz), scale=(sx + 0.04, 0.12, sz + 0.04), color=piedra_c)
            Entity(parent=cast, model="cube", position=p + Vec3(ox, 0.4, oz), scale=(sx + 0.06, 0.3, sz + 0.06), color=piedra.tint(-0.12))
            # Almenas
            n = 6
            for k in range(n):
                f = (k / (n - 1) - 0.5) * (sx - 0.4 if sx > sz else 0)
                fz = (k / (n - 1) - 0.5) * (sz - 0.4 if sz > sx else 0)
                Entity(parent=cast, model="cube", position=p + Vec3(ox + f, 2.05, oz + fz),
                       scale=(0.3, 0.36, 0.3) if sx > sz else (0.3, 0.36, 0.3), color=piedra_c)
        # Torreones de esquina con tejado cónico, anillo de almenas y estandarte
        for sx in (-2.4, 2.4):
            for sz in (-2.4, 2.4):
                q = p + Vec3(sx, 0, sz)
                Entity(parent=cast, model=Cylinder(12), position=q, scale=(1.3, 3.0, 1.3), color=piedra_c)
                Entity(parent=cast, model=Cylinder(12), position=q + Vec3(0, 0.2, 0), scale=(1.45, 0.4, 1.45), color=piedra.tint(-0.1))
                Entity(parent=cast, model=Cylinder(12), position=q + Vec3(0, 2.9, 0), scale=(1.55, 0.3, 1.55), color=piedra)
                for k in range(8):
                    a = k * math.pi / 4
                    Entity(parent=cast, model="cube", position=q + Vec3(math.cos(a) * 0.68, 3.3, math.sin(a) * 0.68),
                           scale=(0.22, 0.25, 0.22), rotation_y=-math.degrees(a), color=piedra_c)
                Entity(parent=cast, model=Cone(12), position=q + Vec3(0, 3.95, 0), scale=(1.45, 1.4, 1.45), color=techo)
                Entity(parent=cast, model="cube", position=q + Vec3(0, 5.0, 0), scale=(0.06, 0.8, 0.06), color=madera)
                Entity(parent=self.world, model="quad", position=q + Vec3(0.3, 5.15, 0),
                       scale=(0.5, 0.3), color=C(200, 45, 45), unlit=True, double_sided=True)
                # Ventana con luz
                Entity(parent=self.world, model="quad", color=C(255, 210, 110), unlit=True,
                       position=q + Vec3(0, 2.0, -0.66 if sz < 0 else 0.66), scale=(0.18, 0.32),
                       double_sided=True)
        # Torreón central
        Entity(parent=cast, model=Cylinder(14), position=p, scale=(2.1, 4.4, 2.1), color=piedra)
        Entity(parent=cast, model=Cylinder(14), position=p + Vec3(0, 2.2, 0), scale=(2.18, 0.14, 2.18), color=piedra_c)
        Entity(parent=cast, model=Cylinder(14), position=p + Vec3(0, 4.25, 0), scale=(2.4, 0.3, 2.4), color=piedra_c)
        Entity(parent=cast, model=Cone(14), position=p + Vec3(0, 5.35, 0), scale=(2.5, 2.0, 2.5), color=techo)
        Entity(parent=cast, model="cube", position=p + Vec3(0, 6.7, 0), scale=(0.08, 1.0, 0.08), color=madera)
        Entity(parent=self.world, model="quad", position=p + Vec3(0.4, 6.95, 0), scale=(0.7, 0.42),
               color=COLORS["oro"], unlit=True, double_sided=True)
        # Ventanas del torreón
        for ang in (0, 90, 180, 270):
            rad = math.radians(ang)
            Entity(parent=self.world, model="quad", color=C(255, 215, 120), unlit=True,
                   position=p + Vec3(math.sin(rad) * 1.06, 3.1, math.cos(rad) * 1.06),
                   rotation_y=ang, scale=(0.3, 0.5), double_sided=True)
        # Puerta de madera con arco (mirando al oeste, de donde vienen los enemigos)
        Entity(parent=cast, model="cube", position=p + Vec3(-2.48, 0.85, 0), scale=(0.2, 1.3, 1.1), color=madera)
        Entity(parent=cast, model=Cylinder(12, direction=(1, 0, 0)), position=p + Vec3(-2.58, 1.45, 0),
               scale=(0.2, 1.0, 1.0), color=madera)
        for k in (-0.3, 0, 0.3):
            Entity(parent=cast, model="cube", position=p + Vec3(-2.6, 1.0, k), scale=(0.05, 1.6, 0.06), color=C(70, 45, 20))
        Entity(parent=cast, model="cube", position=p + Vec3(-2.62, 0.95, 0), scale=(0.04, 0.08, 1.05), color=C(60, 60, 66))
        # Antorchas a ambos lados de la puerta
        for k in (-0.85, 0.85):
            Entity(parent=cast, model="cube", position=p + Vec3(-2.75, 1.3, k), scale=(0.07, 0.4, 0.07), color=madera)
            Entity(parent=self.world, model=Cone(6), position=p + Vec3(-2.75, 1.6, k), scale=(0.14, 0.26, 0.14),
                   color=C(255, 170, 50), unlit=True)
        # Fusionar las partes sólidas del castillo en una sola entidad
        cast.combine()
        cast.shader = SHADER_MUNDO

    def _build_portal(self, p, path):
        """Portal de piedra con un remolino mágico que gira y chispas orbitando."""
        portal = Entity(parent=self.world, position=p)
        # Orientar el arco hacia la dirección del camino
        if len(path) > 1:
            dx, dz = path[1][0] - path[0][0], path[1][1] - path[0][1]
            portal.rotation_y = math.degrees(math.atan2(dx, dz))
        piedra = C(92, 86, 104)
        solido = Entity(parent=portal)
        for sx in (-0.75, 0.75):
            for k in range(4):  # columnas de bloques
                Entity(parent=solido, model="cube", position=(sx + random.uniform(-0.03, 0.03), 0.22 + k * 0.42, 0),
                       scale=(0.42, 0.4, 0.46), color=piedra.tint(random.uniform(-0.06, 0.06)))
        for k in range(7):  # arco
            a = math.pi * k / 6
            Entity(parent=solido, model="cube", position=(math.cos(a) * 0.78, 1.8 + math.sin(a) * 0.6, 0),
                   rotation_z=-math.degrees(a) + 90, scale=(0.4, 0.34, 0.48), color=piedra.tint(0.05))
        Entity(parent=solido, model="diamond", position=(0, 2.55, 0), scale=(0.3, 0.4, 0.3), color=C(190, 110, 255))
        Entity(parent=solido, model="cube", position=(0, 0.04, 0), scale=(2.1, 0.08, 1.0), color=piedra.tint(-0.15))
        solido.combine()
        solido.shader = SHADER_MUNDO
        # Remolino (dos discos emisivos que giran en sentidos opuestos)
        anillo = Entity(parent=portal, model="circle", position=(0, 1.15, 0), scale=(1.2, 1.75, 1),
                        color=C(120, 40, 200), unlit=True, double_sided=True)
        nucleo_p = Entity(parent=portal, model="circle", position=(0, 1.15, -0.01),
                          scale=(1.05, 1.5, 1), color=C(190, 100, 250), unlit=True, double_sided=True)
        Entity(parent=portal, model="circle", position=(0, 1.15, -0.02), scale=(0.55, 0.8, 1),
               color=C(245, 215, 255), unlit=True, double_sided=True)
        chispas = [Entity(parent=portal, model="diamond", scale=0.09, color=C(230, 180, 255), unlit=True)
                   for _ in range(5)]
        self.portales.append((anillo, nucleo_p, chispas))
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

    def add_estela(self, pos, col):
        """Partícula de estela: se queda casi quieta, sube un poco y se encoge."""
        if len(self.vfx) > 90:
            return
        e = Entity(parent=self.world, model="diamond", color=col, unlit=True, scale=random.uniform(0.07, 0.12),
                   position=pos + Vec3(random.uniform(-0.05, 0.05), 0, random.uniform(-0.05, 0.05)))
        self.vfx.append({"e": e, "vel": Vec3(0, 0.012, 0), "life": 14, "encoge": True})

    def add_burst(self, pos, col, n=6):
        if len(self.vfx) > 90:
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
        self.enemies_remaining = nucleo.enemigos_en_oleada(self.wave, self._datos_nivel("enemigos_x", 1.0))
        if hasattr(self, "ui"):
            texto = f"OLEADA {self.wave}" + ("  ·  ¡JEFE!" if nucleo.es_oleada_jefe(self.wave) else "")
            # Las oleadas múltiplo de 5 son solo de jefe: el enemigo nuevo aparece en la siguiente
            debut = self.wave - 1 + self._datos_nivel("adelanto", 0)
            if debut in DEBUTS:
                texto += f"  ·  ¡Nuevo enemigo: {DEBUTS[debut]}!"
            self.ui.announce(texto)

    def _datos_nivel(self, clave, defecto):
        return niveles.dato(self.modo, self.nivel, clave, defecto)

    def _choose_enemy_type(self):
        w = self.wave + self._datos_nivel("adelanto", 0)
        if nucleo.es_oleada_jefe(self.wave):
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

    def _handle_enemy_killed(self, enemy):
        reward = nucleo.recompensa(enemy.data, PERFIL_JUGADOR["mejoras"])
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
        self._animar_mapa(time.dt)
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
                if nucleo.es_jefe(tipo):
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
                self.lives -= nucleo.vidas_que_quita(e.tipo, e.data)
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
            if v.get("encoge"):
                v["e"].scale *= 0.9
            else:
                v["vel"] += Vec3(0, -0.004, 0)
                v["e"].rotation_y += 12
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
