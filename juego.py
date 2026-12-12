import pygame
import math
import random
import sys
import array
import os

import guardado
import niveles

# --- CONFIGURACIÓN ---
pygame.init()
try:
    pygame.mixer.init(frequency=44100, size=-16, channels=1, buffer=512)
    AUDIO_OK = True
except Exception:
    AUDIO_OK = False  # sin audio (algunos móviles/PCs): el juego sigue sin sonido

ANCHO_LOGICO, ALTO_LOGICO = 1280, 720
GRID_SIZE = 32
GRID_W = ANCHO_LOGICO // GRID_SIZE
GRID_H = ALTO_LOGICO // GRID_SIZE

# SCALED dibuja a 1280x720 y lo escala a la pantalla real (PC o móvil) con bandas
# si hace falta, y traduce los toques/clics a coordenadas lógicas automáticamente.
VENTANA = pygame.display.set_mode((ANCHO_LOGICO, ALTO_LOGICO), pygame.FULLSCREEN | pygame.SCALED)
pygame.display.set_caption("Rogue Tower: Master Edition")

# --- PALETA ---
COLORS = {
    "ui_bg": (43, 29, 14),
    "ui_border": (181, 142, 58),
    "text": (255, 250, 240),
    "btn_hover": (80, 50, 30),
    "btn_normal": (60, 40, 20),
    "btn_upgrade": (50, 100, 180),
    "grass_light": (58, 163, 68),
    "grass_dark": (45, 135, 55),
    "path_bosque": (194, 178, 128),
    "tree_trunk": (101, 67, 33),
    "tree_leaves": (34, 100, 34),
    "desert_light": (237, 201, 175),
    "desert_dark": (210, 180, 140),
    "sand_path": (180, 150, 120),
    "cactus": (46, 139, 87),
    "stone_light": (130, 130, 140),
    "stone_mid": (100, 100, 110),
    "stone_dark": (70, 70, 80),
    "wood_door": (101, 67, 33),
    "wood_detail": (70, 45, 20),
    "banner": (180, 40, 40),
}

font_ui = pygame.font.SysFont("Verdana", 10)
font_md = pygame.font.SysFont("Verdana", 12, bold=True)
font_lg = pygame.font.SysFont("Verdana", 24, bold=True)
font_xl = pygame.font.SysFont("Verdana", 40, bold=True)

PERFIL_JUGADOR = {
    "niveles_desbloqueados": 1,
    "oro_global": 0,
    "mejoras": {
        "dano": 0,
        "oro": 0,
        "torres": 0,
        "upg_veneno": 0,
        "upg_fuego": 0,
        "upg_arcana": 0,
    },
}
ARCHIVO_GUARDADO = "partida_2d"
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
        {"nombre": "Desbloqueo Tóxica", "costo": 300, "desc": "Habilita la Torre Tóxica"},
        {"nombre": "Desbloqueo Infernal", "costo": 800, "desc": "Habilita la Torre Infernal"},
        {"nombre": "Desbloqueo Arcana", "costo": 1500, "desc": "Habilita la Torre Arcana"},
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
    "arquera": {
        "costo": 50,
        "rango": 120,
        "daño": 12,
        "cooldown": 35,
        "nombre": "Vigía",
        "color_top": (200, 180, 100),
        "color_side": (150, 130, 50),
        "altura": 28,
        "ancho": 20,
    },
    "canon": {
        "costo": 120,
        "rango": 100,
        "daño": 60,
        "cooldown": 90,
        "nombre": "Cañón",
        "color_top": (80, 80, 90),
        "color_side": (50, 50, 60),
        "altura": 24,
        "ancho": 24,
    },
    "hielo": {
        "costo": 80,
        "rango": 110,
        "daño": 5,
        "cooldown": 25,
        "nombre": "Frío",
        "color_top": (100, 240, 255),
        "color_side": (50, 150, 200),
        "altura": 32,
        "ancho": 20,
    },
    "veneno": {
        "costo": 150,
        "rango": 130,
        "daño": 4,
        "cooldown": 20,
        "nombre": "Tóxica",
        "color_top": (100, 255, 100),
        "color_side": (40, 100, 40),
        "altura": 30,
        "ancho": 18,
    },
    "fuego": {
        "costo": 200,
        "rango": 110,
        "daño": 25,
        "cooldown": 60,
        "nombre": "Infernal",
        "color_top": (255, 100, 50),
        "color_side": (150, 50, 20),
        "altura": 36,
        "ancho": 22,
    },
    "magia": {
        "costo": 250,
        "rango": 150,
        "daño": 45,
        "cooldown": 45,
        "nombre": "Arcana",
        "color_top": (180, 80, 255),
        "color_side": (100, 40, 150),
        "altura": 34,
        "ancho": 20,
    },
}

TIPOS_ENEMIGOS = {
    "goblin": {
        "hp": 20,
        "vel": 2.8,
        "reward": 5,
        "radio": 8,
        "nombre": "Goblin",
        "blindado": False,
    },
    "goblin_armor": {
        "hp": 40,
        "vel": 2.5,
        "reward": 8,
        "radio": 9,
        "nombre": "Goblin Blindado",
        "blindado": True,
    },
    "orco": {
        "hp": 60,
        "vel": 1.5,
        "reward": 15,
        "radio": 12,
        "nombre": "Orco",
        "blindado": False,
    },
    "orco_armor": {
        "hp": 120,
        "vel": 1.3,
        "reward": 25,
        "radio": 13,
        "nombre": "Orco Blindado",
        "blindado": True,
    },
    "golem": {
        "hp": 150,
        "vel": 0.8,
        "reward": 30,
        "radio": 16,
        "nombre": "Troll",
        "blindado": False,
    },
    "golem_armor": {
        "hp": 300,
        "vel": 0.7,
        "reward": 50,
        "radio": 17,
        "nombre": "Troll Blindado",
        "blindado": True,
    },
    "boss": {
        "hp": 1000,
        "vel": 0.5,
        "reward": 300,
        "radio": 35,
        "nombre": "REY OGRO",
        "blindado": True,
    },
}

CACHE_TORRES = {}

# --- UTILIDADES ---

def to_grid(px, py):
    return int(px // GRID_SIZE), int(py // GRID_SIZE)


def to_pixel(gx, gy):
    return gx * GRID_SIZE + GRID_SIZE // 2, gy * GRID_SIZE + GRID_SIZE // 2


def get_rect(gx, gy):
    return pygame.Rect(gx * GRID_SIZE, gy * GRID_SIZE, GRID_SIZE, GRID_SIZE)


def clamp(value, low, high):
    return max(low, min(high, value))


def draw_shadow(surf, x, y, radius):
    s = pygame.Surface((int(radius * 2.4), int(radius * 0.9)), pygame.SRCALPHA)
    pygame.draw.ellipse(s, (0, 0, 0, 80), s.get_rect())
    surf.blit(s, (x - radius * 1.2, y - radius * 0.45))


def shade(color, amount):
    return tuple(clamp(int(c + amount), 0, 255) for c in color)


def mix_color(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def draw_gloss_ellipse(surf, color, rect, outline=(20, 20, 20), border=1):
    rect = pygame.Rect(rect)
    pygame.draw.ellipse(surf, shade(color, -28), rect)
    inner = pygame.Rect(rect)
    inner.inflate_ip(-max(2, rect.w // 8), -max(2, rect.h // 8))
    pygame.draw.ellipse(surf, color, inner)
    shine = pygame.Rect(rect.x + rect.w * 0.18, rect.y + rect.h * 0.12, rect.w * 0.38, rect.h * 0.2)
    pygame.draw.ellipse(surf, shade(color, 55), shine)
    pygame.draw.ellipse(surf, outline, rect, border)


def draw_iso_block(surf, x, y, w, h, depth, top_color, side_color, outline=(30, 25, 20)):
    left = x - w // 2
    right = x + w // 2
    top = y - h
    front = [(left, top + depth), (right, top + depth), (right, y), (left, y)]
    top_poly = [(left, top + depth), (x, top), (right, top + depth), (x, top + depth * 2)]
    side_poly = [(right, top + depth), (x, top + depth * 2), (x, y + depth), (right, y)]
    pygame.draw.polygon(surf, shade(side_color, -25), side_poly)
    pygame.draw.polygon(surf, side_color, front)
    pygame.draw.polygon(surf, top_color, top_poly)
    pygame.draw.polygon(surf, outline, front, 1)
    pygame.draw.polygon(surf, outline, top_poly, 1)
    pygame.draw.line(surf, shade(top_color, 40), (left + 3, top + depth + 1), (x, top + 2), 1)


# --- ILUMINACIÓN / GLOW ---
GLOW_CACHE = {}


def get_glow(radius, color):
    radius = max(2, int(radius))
    key = (radius, color)
    if key not in GLOW_CACHE:
        size = radius * 2
        s = pygame.Surface((size, size))
        s.fill((0, 0, 0))
        for r in range(radius, 0, -1):
            f = (1 - r / radius) ** 2.2
            c = (int(color[0] * f), int(color[1] * f), int(color[2] * f))
            pygame.draw.circle(s, c, (radius, radius), r)
        GLOW_CACHE[key] = s
    return GLOW_CACHE[key]


def draw_glow(surf, x, y, radius, color):
    """Dibuja un resplandor aditivo (suma de color) sobre una superficie opaca."""
    g = get_glow(radius, color)
    surf.blit(g, (int(x - g.get_width() // 2), int(y - g.get_height() // 2)), special_flags=pygame.BLEND_RGB_ADD)


def _build_vignette():
    """Viñeta radial suave para dar profundidad y enfocar el centro."""
    small = pygame.Surface((160, 90), pygame.SRCALPHA)
    cx, cy = 80, 45
    maxd = math.hypot(cx, cy)
    for yy in range(90):
        for xx in range(160):
            d = math.hypot(xx - cx, yy - cy) / maxd
            a = int(clamp((d - 0.5) / 0.5, 0, 1) ** 1.7 * 165)
            small.set_at((xx, yy), (8, 6, 16, a))
    return pygame.transform.smoothscale(small, (ANCHO_LOGICO, ALTO_LOGICO))


VIGNETTE = _build_vignette()


class SoundManager:
    def __init__(self):
        self.sounds = {}
        if AUDIO_OK:
            self._create_sounds()

    def _create_wave(self, freq_start, freq_end, duration, volume=0.5, tipo="sine"):
        sample_rate = 44100
        n_samples = int(sample_rate * duration)
        buf = array.array('h')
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
        return pygame.mixer.Sound(buffer=buf)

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
        if nombre in self.sounds:
            self.sounds[nombre].play()

SONIDOS = SoundManager()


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
        return [node for i, node in enumerate(path) if i == 0 or node != path[i-1]]

    @staticmethod
    def generate_random_segment(start, end, keypoints_count=3):
        sx, sy = start
        ex, ey = end
        keypoints = [start]
        for i in range(keypoints_count):
            prog = (i + 1) / (keypoints_count + 1)
            kx = clamp(int(sx + (ex - sx) * prog + random.randint(-5, 5)), 1, GRID_W - 2)
            ky = clamp(int(sy + (ey - sy) * prog + random.randint(-5, 5)), 1, GRID_H - 2)
            keypoints.append((kx, ky))
        keypoints.append(end)
        full = []
        for i in range(len(keypoints) - 1):
            trecho = PathBuilder.connect_grid(keypoints[i], keypoints[i + 1])
            full.extend(trecho[1:] if i > 0 else trecho)
        return full

    @staticmethod
    def generate_infinite_paths(dificultad):
        destino = (GRID_W - 2, GRID_H // 2)
        path1 = PathBuilder.generate_random_segment((0, random.randint(GRID_H // 4, GRID_H * 3 // 4)), destino, keypoints_count=4)
        caminos = [path1]
        if dificultad == "facil":
            return caminos
        if dificultad == "medio":
            m = random.randint(len(path1) // 2, len(path1) - 2)
            tramo = PathBuilder.generate_random_segment((0, random.randint(1, GRID_H - 2)), path1[m], 2)
            caminos.append(tramo + path1[m + 1 :])
        if dificultad == "dificil":
            idx_a, idx_b = random.sample(range(len(path1) // 4, len(path1) - 2), 2)
            camino_a = PathBuilder.generate_random_segment((0, random.randint(1, GRID_H // 3)), path1[idx_a], 2) + path1[idx_a + 1 :]
            camino_b = PathBuilder.generate_random_segment((0, random.randint(GRID_H * 2 // 3, GRID_H - 2)), path1[idx_b], 2) + path1[idx_b + 1 :]
            caminos.extend([camino_a, camino_b])
        return caminos


class Particle:
    def __init__(self, x, y, color, speed=2, size=3, duration=20, gravity=0.0, glow=False, drag=1.0):
        self.x = x
        self.y = y
        self.color = color
        angle = random.uniform(0, math.pi * 2)
        vel = random.uniform(speed * 0.8, speed * 1.4)
        self.vx = math.cos(angle) * vel
        self.vy = math.sin(angle) * vel
        self.size = size
        self.life = duration
        self.max_life = duration
        self.gravity = gravity
        self.glow = glow
        self.drag = drag

    def update(self, mult=1):
        self.vy += self.gravity * mult
        if self.drag != 1.0:
            self.vx *= self.drag
            self.vy *= self.drag
        self.x += self.vx * mult
        self.y += self.vy * mult
        self.life -= 1 * mult

    def draw(self, surf):
        if self.life > 0:
            t = self.life / self.max_life
            radius = int(self.size * t)
            if radius > 0:
                if self.glow:
                    draw_glow(surf, self.x, self.y, radius * 3 + 3, self.color)
                pygame.draw.circle(surf, self.color, (int(self.x), int(self.y)), radius)


class Shockwave:
    """Onda de choque en expansión: anillo que crece y se desvanece."""
    def __init__(self, x, y, color, max_radius=44, duration=18, width=4):
        self.x = int(x)
        self.y = int(y)
        self.color = color
        self.max_radius = max_radius
        self.life = duration
        self.max_life = duration
        self.width = width

    def update(self, mult=1):
        self.life -= 1 * mult

    def draw(self, surf):
        if self.life <= 0:
            return
        t = 1 - self.life / self.max_life
        radius = int(self.max_radius * (1 - (1 - t) ** 2))
        if radius < 2:
            return
        alpha = int(190 * (1 - t))
        w = max(1, int(self.width * (1 - t)) + 1)
        ring = pygame.Surface((radius * 2 + 6, radius * 2 + 6), pygame.SRCALPHA)
        pygame.draw.circle(ring, (*self.color, alpha), (radius + 3, radius + 3), radius, w)
        surf.blit(ring, (self.x - radius - 3, self.y - radius - 3))


class FloatingText:
    def __init__(self, x, y, text, color=(255, 255, 255), crit=False):
        self.x = x
        self.y = y
        self.text = text
        self.color = color
        self.life = 45
        self.vy = -1.7 if crit else -0.9
        self.font = font_lg if crit else font_md

    def update(self, mult=1):
        self.y += self.vy * mult
        self.life -= 1 * mult

    def draw(self, surf):
        if self.life > 0:
            alpha = min(255, int(self.life * 8))
            img = self.font.render(self.text, True, self.color)
            img.set_alpha(alpha)
            surf.blit(img, (int(self.x - img.get_width() // 2), int(self.y)))


# ============ RENDER 3D DE ENEMIGOS ============
def draw_sphere(surf, cx, cy, r, base, light=(-0.45, -0.55), squash=1.0):
    """Esfera sombreada con luz direccional -> volumen 3D."""
    r = max(2, int(r))
    cx, cy = int(cx), int(cy)
    dark = shade(base, -62)
    lite = shade(base, 65)
    rh = max(2, int(r * squash))
    pygame.draw.ellipse(surf, dark, (cx - r, cy - rh, r * 2, rh * 2))
    steps = max(5, r // 2)
    for s in range(1, steps + 1):
        t = s / steps
        rr = r * (1 - t * 0.82)
        rrh = rh * (1 - t * 0.82)
        ox = light[0] * r * 0.42 * t
        oy = light[1] * r * 0.42 * t
        col = mix_color(base, lite, t * t)
        if rr >= 1:
            pygame.draw.ellipse(surf, col, (cx + ox - rr, cy + oy - rrh, rr * 2, rrh * 2))


def draw_capsule(surf, x1, y1, x2, y2, w, base):
    """Extremidad cilíndrica sombreada."""
    x1, y1, x2, y2, w = int(x1), int(y1), int(x2), int(y2), max(2, int(w))
    pygame.draw.line(surf, shade(base, -55), (x1, y1), (x2, y2), w)
    pygame.draw.line(surf, base, (x1, y1), (x2, y2), max(1, w - 2))
    nx, ny = (y2 - y1), -(x2 - x1)
    nl = math.hypot(nx, ny) or 1
    ox, oy = nx / nl * (w * 0.22), ny / nl * (w * 0.22)
    pygame.draw.line(surf, shade(base, 45), (x1 + ox, y1 + oy), (x2 + ox, y2 + oy), max(1, w // 3))
    pygame.draw.circle(surf, base, (x1, y1), w // 2)
    pygame.draw.circle(surf, base, (x2, y2), w // 2)


def draw_claw_hand(surf, x, y, r, base, dir=1, n=3):
    draw_sphere(surf, x, y, r, base)
    for i in range(n):
        a = -0.5 + i * 0.5
        cx = x + math.cos(a) * r * dir
        cy = y + abs(math.sin(a)) * r * 0.6 + r * 0.4
        pygame.draw.line(surf, shade(base, -30), (x, y), (cx, cy + 3), 2)
        pygame.draw.circle(surf, (235, 230, 210), (int(cx), int(cy + 3)), 1)


def draw_goblin(surf, x, y, frame, scale=1.0, face=1):
    s = scale
    walk = frame * 0.32
    swing = math.sin(walk)
    breathe = math.sin(frame * 0.12) * 0.6 * s
    skin = (96, 158, 64)
    skin_d = (60, 110, 44)
    hip = y
    for li, ph in enumerate((swing, -swing)):
        lx = x + (-3 * s if li == 0 else 3 * s)
        kx = lx + ph * 4 * s
        fx = lx + ph * 7 * s
        leg = skin_d if li == 0 else skin
        draw_capsule(surf, lx, hip - 2 * s, kx, hip + 6 * s, 4 * s, leg)
        draw_capsule(surf, kx, hip + 6 * s, fx, hip + 12 * s, 4 * s, leg)
        pygame.draw.ellipse(surf, leg, (fx - 4 * s, hip + 11 * s, 9 * s, 4 * s))
    draw_capsule(surf, x - 6 * s, y - 14 * s, x - 11 * s - swing * 4 * s, y - 4 * s, 3.2 * s, skin_d)
    draw_claw_hand(surf, x - 11 * s - swing * 4 * s, y - 3 * s, 2.6 * s, skin_d, dir=-1)
    draw_sphere(surf, x, y - 8 * s + breathe, 9 * s, skin, squash=0.95)
    draw_sphere(surf, x, y - 14 * s, 7 * s, skin)
    hx, hy = x + 3 * s * face, y - 22 * s
    draw_sphere(surf, hx, hy, 8 * s, skin)
    for ear in (-1, 1):
        ex = hx + ear * 7 * s
        pygame.draw.polygon(surf, skin_d, [(hx + ear * 5 * s, hy - 2 * s), (ex + ear * 6 * s, hy - 6 * s), (hx + ear * 6 * s, hy + 3 * s)])
        pygame.draw.polygon(surf, skin, [(hx + ear * 5 * s, hy - 1 * s), (ex + ear * 4 * s, hy - 4 * s), (hx + ear * 6 * s, hy + 2 * s)])
    pygame.draw.ellipse(surf, skin_d, (hx - 6 * s, hy - 5 * s, 12 * s, 5 * s))
    for ex in (-3, 3):
        pygame.draw.circle(surf, (20, 20, 10), (int(hx + ex * s), int(hy - 1 * s)), int(2.2 * s))
        pygame.draw.circle(surf, (255, 220, 40), (int(hx + ex * s), int(hy - 1 * s)), int(1.4 * s))
        pygame.draw.circle(surf, (255, 80, 20), (int(hx + ex * s), int(hy - 1 * s)), max(1, int(0.6 * s)))
    pygame.draw.polygon(surf, skin_d, [(hx, hy + 1 * s), (hx + 5 * s * face, hy + 3 * s), (hx, hy + 5 * s)])
    pygame.draw.arc(surf, (40, 20, 15), (hx - 5 * s, hy + 3 * s, 10 * s, 6 * s), 3.4, 6.0, max(1, int(2 * s)))
    for tx in (-3, -1, 1, 3):
        pygame.draw.polygon(surf, (240, 235, 215), [(hx + tx * s, hy + 5 * s), (hx + tx * s + 1.2 * s, hy + 5 * s), (hx + tx * s + 0.6 * s, hy + 7.5 * s)])
    ax = x + 7 * s + swing * 4 * s
    draw_capsule(surf, x + 6 * s, y - 14 * s, ax, y - 4 * s, 3.4 * s, skin)
    hand = (ax, y - 3 * s)
    draw_claw_hand(surf, hand[0], hand[1], 2.8 * s, skin, dir=1)
    pygame.draw.line(surf, (90, 60, 40), (hand[0], hand[1]), (hand[0] + 2 * s, hand[1] + 4 * s), int(2 * s))
    pygame.draw.polygon(surf, (180, 185, 195), [(hand[0] + 1 * s, hand[1] - 1 * s), (hand[0] + 3 * s, hand[1] - 1 * s), (hand[0] + 2 * s, hand[1] - 12 * s)])
    pygame.draw.line(surf, (230, 235, 245), (hand[0] + 2 * s, hand[1] - 2 * s), (hand[0] + 2 * s, hand[1] - 11 * s), 1)


def draw_orc(surf, x, y, frame, scale=1.0, face=1):
    s = scale
    walk = frame * 0.26
    swing = math.sin(walk)
    breathe = math.sin(frame * 0.1) * 1.0 * s
    skin = (104, 126, 86)
    skin_d = (66, 86, 56)
    for li, ph in enumerate((swing, -swing)):
        lx = x + (-6 * s if li == 0 else 6 * s)
        fx = lx + ph * 6 * s
        leg = skin_d if li == 0 else skin
        draw_capsule(surf, lx, y - 2 * s, fx, y + 14 * s, 7 * s, leg)
        pygame.draw.ellipse(surf, shade(leg, -20), (fx - 6 * s, y + 12 * s, 12 * s, 5 * s))
    bax = x - 13 * s - swing * 5 * s
    draw_capsule(surf, x - 11 * s, y - 22 * s, bax, y - 2 * s, 6 * s, skin_d)
    draw_sphere(surf, bax, y - 1 * s, 5 * s, skin_d)
    draw_sphere(surf, x, y - 14 * s + breathe, 15 * s, skin, squash=1.05)
    for px in (-6, 6):
        draw_sphere(surf, x + px * s, y - 20 * s, 6 * s, shade(skin, 8))
    pygame.draw.line(surf, skin_d, (x, y - 24 * s), (x, y - 8 * s), int(2 * s))
    for ay in (-8, -3):
        pygame.draw.line(surf, skin_d, (x - 6 * s, y + ay * s), (x + 6 * s, y + ay * s), max(1, int(1.5 * s)))
    for sh in (-1, 1):
        draw_sphere(surf, x + sh * 13 * s, y - 24 * s, 6 * s, skin)
        pygame.draw.polygon(surf, (150, 150, 160), [(x + sh * 13 * s, y - 30 * s), (x + sh * 11 * s, y - 24 * s), (x + sh * 15 * s, y - 24 * s)])
    hx, hy = x + 2 * s * face, y - 32 * s
    draw_capsule(surf, x, y - 26 * s, hx, hy + 4 * s, 7 * s, skin)
    draw_sphere(surf, hx, hy, 9 * s, skin)
    pygame.draw.ellipse(surf, shade(skin, -10), (hx - 8 * s, hy + 1 * s, 16 * s, 9 * s))
    pygame.draw.ellipse(surf, skin_d, (hx - 8 * s, hy - 5 * s, 16 * s, 5 * s))
    for ex in (-4, 4):
        pygame.draw.circle(surf, (20, 15, 10), (int(hx + ex * s), int(hy - 1 * s)), int(2 * s))
        pygame.draw.circle(surf, (235, 50, 30), (int(hx + ex * s), int(hy - 1 * s)), max(1, int(1.1 * s)))
    pygame.draw.ellipse(surf, skin_d, (hx - 2 * s, hy + 1 * s, 4 * s, 3 * s))
    for tx in (-4, 4):
        pygame.draw.polygon(surf, (245, 240, 220), [(hx + tx * s, hy + 7 * s), (hx + tx * s + 1.6 * s, hy + 7 * s), (hx + tx * 1.1 * s, hy + 1 * s)])
    pygame.draw.line(surf, (40, 20, 15), (hx - 5 * s, hy + 6 * s), (hx + 5 * s, hy + 6 * s), max(1, int(1.5 * s)))
    pygame.draw.line(surf, (160, 40, 40), (hx - 6 * s, hy - 6 * s), (hx - 2 * s, hy + 3 * s), max(1, int(1.5 * s)))
    fax = x + 15 * s + swing * 5 * s
    draw_capsule(surf, x + 12 * s, y - 22 * s, fax, y - 2 * s, 7 * s, skin)
    draw_sphere(surf, fax, y - 1 * s, 6 * s, skin)
    pygame.draw.line(surf, (96, 64, 40), (fax, y - 1 * s), (fax + 4 * s, y - 22 * s), int(4 * s))
    draw_sphere(surf, fax + 5 * s, y - 24 * s, 6 * s, (110, 90, 70))
    for sp in range(4):
        a = sp * 1.57
        pygame.draw.line(surf, (70, 60, 50), (fax + 5 * s, y - 24 * s), (fax + 5 * s + math.cos(a) * 7 * s, y - 24 * s + math.sin(a) * 7 * s), 2)


def draw_troll(surf, x, y, frame, scale=1.0, face=1):
    s = scale
    walk = frame * 0.2
    swing = math.sin(walk)
    sway = math.sin(walk * 0.5) * 3 * s
    breathe = math.sin(frame * 0.08) * 1.2 * s
    skin = (118, 132, 104)
    skin_d = (78, 92, 70)
    wart = (96, 110, 82)
    for li, ph in enumerate((swing, -swing)):
        lx = x + (-7 * s if li == 0 else 7 * s)
        fx = lx + ph * 5 * s
        leg = skin_d if li == 0 else skin
        draw_capsule(surf, lx, y, fx, y + 16 * s, 8 * s, leg)
        pygame.draw.ellipse(surf, shade(leg, -18), (fx - 7 * s, y + 14 * s, 14 * s, 6 * s))
        for to in (-4, 0, 4):
            pygame.draw.circle(surf, (210, 205, 180), (int(fx + to * s), int(y + 19 * s)), max(1, int(1.4 * s)))
    bax = x - 16 * s + sway - swing * 4 * s
    draw_capsule(surf, x - 12 * s, y - 26 * s, bax, y + 8 * s, 7 * s, skin_d)
    draw_claw_hand(surf, bax, y + 10 * s, 5 * s, skin_d, dir=-1, n=3)
    draw_sphere(surf, x + sway * 0.3, y - 8 * s + breathe, 17 * s, skin, squash=1.1)
    pygame.draw.ellipse(surf, wart, (x - 4 * s, y - 6 * s, 6 * s, 5 * s))
    for wx, wy in [(-8, -12), (6, -16), (-3, 2), (9, -4)]:
        draw_sphere(surf, x + wx * s, y + wy * s, 2.2 * s, wart)
    draw_sphere(surf, x - 2 * s, y - 22 * s, 11 * s, skin_d, squash=0.9)
    hx, hy = x + 4 * s * face + sway * 0.3, y - 26 * s
    draw_sphere(surf, hx, hy, 7 * s, skin)
    for ear in (-1, 1):
        pygame.draw.circle(surf, skin_d, (int(hx + ear * 7 * s), int(hy)), int(2 * s))
    draw_sphere(surf, hx + 3 * s * face, hy + 3 * s, 4 * s, shade(skin, 6))
    for ex in (-2.5, 2.5):
        pygame.draw.circle(surf, (15, 15, 12), (int(hx + ex * s), int(hy - 2 * s)), max(1, int(1.6 * s)))
        pygame.draw.circle(surf, (250, 220, 120), (int(hx + ex * s), int(hy - 2 * s)), max(1, int(0.8 * s)))
    pygame.draw.line(surf, skin_d, (hx - 5 * s, hy - 4 * s), (hx + 5 * s, hy - 4 * s), max(1, int(2 * s)))
    pygame.draw.arc(surf, (40, 25, 20), (hx - 4 * s, hy + 3 * s, 9 * s, 6 * s), 3.3, 6.1, max(1, int(2 * s)))
    pygame.draw.polygon(surf, (240, 235, 210), [(hx - 2 * s, hy + 6 * s), (hx - 1 * s, hy + 6 * s), (hx - 1.5 * s, hy + 3 * s)])
    fax = x + 17 * s + sway + swing * 4 * s
    draw_capsule(surf, x + 13 * s, y - 24 * s, fax, y + 6 * s, 7.5 * s, skin)
    draw_claw_hand(surf, fax, y + 8 * s, 5.5 * s, skin, dir=1, n=3)
    pygame.draw.line(surf, (92, 66, 44), (fax, y + 8 * s), (fax + 12 * s, y + 16 * s), int(5 * s))
    draw_sphere(surf, fax + 13 * s, y + 16 * s, 6 * s, (104, 84, 62))


def draw_boss(surf, x, y, frame, scale=1.0, face=1):
    s = scale
    walk = frame * 0.16
    swing = math.sin(walk)
    sway = math.sin(walk * 0.5) * 2 * s
    breathe = math.sin(frame * 0.07) * 2 * s
    skin = (120, 58, 52)
    skin_d = (78, 36, 34)
    for li, ph in enumerate((swing, -swing)):
        lx = x + (-12 * s if li == 0 else 12 * s)
        fx = lx + ph * 6 * s
        leg = skin_d if li == 0 else skin
        draw_capsule(surf, lx, y - 4 * s, fx, y + 18 * s, 12 * s, leg)
        pygame.draw.ellipse(surf, shade(leg, -20), (fx - 10 * s, y + 15 * s, 20 * s, 8 * s))
    bax = x - 26 * s + sway
    draw_capsule(surf, x - 20 * s, y - 34 * s, bax, y - 2 * s, 11 * s, skin_d)
    draw_sphere(surf, bax, y, 9 * s, skin_d)
    draw_sphere(surf, x + sway * 0.4, y - 22 * s + breathe, 26 * s, skin, squash=1.08)
    for px in (-10, 10):
        draw_sphere(surf, x + px * s, y - 32 * s, 9 * s, shade(skin, 10))
    pygame.draw.line(surf, skin_d, (x, y - 40 * s), (x, y - 8 * s), int(3 * s))
    for sh in (-1, 1):
        draw_sphere(surf, x + sh * 22 * s, y - 38 * s, 10 * s, skin)
        for k in (-1, 0, 1):
            pygame.draw.polygon(surf, (170, 170, 180), [(x + sh * 22 * s + k * 5 * s, y - 48 * s), (x + sh * 22 * s + k * 5 * s - 3 * s, y - 40 * s), (x + sh * 22 * s + k * 5 * s + 3 * s, y - 40 * s)])
    hx, hy = x + 2 * s * face + sway * 0.5, y - 50 * s + breathe * 0.5
    draw_capsule(surf, x, y - 42 * s, hx, hy + 6 * s, 11 * s, skin)
    draw_sphere(surf, hx, hy, 15 * s, skin)
    pygame.draw.ellipse(surf, shade(skin, -10), (hx - 13 * s, hy + 2 * s, 26 * s, 14 * s))
    pygame.draw.ellipse(surf, skin_d, (hx - 13 * s, hy - 8 * s, 26 * s, 8 * s))
    for ex in (-6, 6):
        pygame.draw.circle(surf, (245, 245, 235), (int(hx + ex * s), int(hy - 2 * s)), int(3 * s))
        pygame.draw.circle(surf, (220, 30, 20), (int(hx + ex * s), int(hy - 2 * s)), int(2.4 * s))
        pygame.draw.circle(surf, (255, 170, 90), (int(hx + ex * s - 1), int(hy - 3 * s)), max(1, int(1 * s)))
    pygame.draw.polygon(surf, skin_d, [(hx, hy), (hx + 4 * s, hy + 5 * s), (hx - 4 * s, hy + 5 * s)])
    for tx in (-7, 7):
        pygame.draw.polygon(surf, (245, 240, 220), [(hx + tx * s, hy + 11 * s), (hx + tx * s + 2.5 * s, hy + 11 * s), (hx + tx * 1.15 * s, hy + 2 * s)])
    for ho in (-1, 1):
        pts = [(hx + ho * 9 * s, hy - 11 * s), (hx + ho * 17 * s, hy - 20 * s), (hx + ho * 21 * s, hy - 14 * s)]
        pygame.draw.lines(surf, (60, 44, 34), False, pts, int(4 * s))
        pygame.draw.circle(surf, (40, 28, 20), (int(hx + ho * 21 * s), int(hy - 14 * s)), int(2 * s))
    cy = hy - 12 * s
    pts = [(hx - 14 * s, cy)]
    for k in range(5):
        pts.append((hx + (-11 + k * 5.5) * s, cy - (9 if k % 2 == 0 else 3) * s))
        pts.append((hx + (-8 + k * 5.5) * s, cy))
    pts.append((hx + 14 * s, cy))
    pygame.draw.polygon(surf, (210, 168, 30), pts)
    pygame.draw.polygon(surf, (150, 116, 16), pts, max(1, int(2 * s)))
    for jx in (-7, 0, 7):
        pygame.draw.circle(surf, (255, 60, 60), (int(hx + jx * s), int(cy - 4 * s)), int(2 * s))
    fax = x + 28 * s + sway + swing * 4 * s
    draw_capsule(surf, x + 20 * s, y - 34 * s, fax, y - 2 * s, 11 * s, skin)
    draw_sphere(surf, fax, y, 9 * s, skin)
    pygame.draw.line(surf, (70, 56, 36), (fax, y + 4 * s), (fax + 6 * s, y - 40 * s), int(4 * s))
    pygame.draw.polygon(surf, (150, 154, 164), [(fax + 6 * s, y - 40 * s), (fax + 22 * s, y - 34 * s), (fax + 22 * s, y - 22 * s), (fax + 6 * s, y - 26 * s)])
    pygame.draw.polygon(surf, (200, 204, 214), [(fax + 6 * s, y - 40 * s), (fax + 14 * s, y - 37 * s), (fax + 14 * s, y - 28 * s), (fax + 6 * s, y - 30 * s)])


def draw_armor_overlay(surf, x, y, frame, scale, face, base):
    """Casco y hombreras de acero para variantes blindadas."""
    s = scale
    steel = (172, 178, 190)
    dark = (70, 76, 90)
    info = {"goblin": (22, 7, 14), "orco": (32, 11, 22), "golem": (26, 9, 18)}
    head_y, sh_dx, ch_y = info.get(base, (24, 8, 16))
    hx, hy = x, y - head_y * s
    pygame.draw.ellipse(surf, steel, (hx - 7 * s, hy - 9 * s, 14 * s, 11 * s))
    pygame.draw.ellipse(surf, dark, (hx - 7 * s, hy - 9 * s, 14 * s, 11 * s), max(1, int(s)))
    pygame.draw.line(surf, shade(steel, 40), (hx - 5 * s, hy - 6 * s), (hx + 4 * s, hy - 7 * s), max(1, int(s)))
    pygame.draw.rect(surf, steel, (hx - 7 * s, hy - 2 * s, 14 * s, 3 * s))
    pygame.draw.line(surf, dark, (hx, hy - 8 * s), (hx, hy + 2 * s), max(1, int(s)))
    for ho in (-1, 1):
        pygame.draw.polygon(surf, steel, [(hx + ho * 6 * s, hy - 7 * s), (hx + ho * 11 * s, hy - 13 * s), (hx + ho * 7 * s, hy - 5 * s)])
    for sh in (-1, 1):
        draw_sphere(surf, x + sh * sh_dx * s, y - ch_y * s, 5 * s, steel)
        pygame.draw.arc(surf, dark, (x + sh * sh_dx * s - 5 * s, y - ch_y * s - 5 * s, 10 * s, 10 * s), 0, 3.14, max(1, int(s)))


ENEMY_DRAWERS = {"goblin": draw_goblin, "orco": draw_orc, "golem": draw_troll, "boss": draw_boss}
ENEMY_SCALES = {"goblin": 1.0, "orco": 1.18, "golem": 1.4, "boss": 2.0}
ENEMY_HP_OFFSET = {"goblin": 36, "orco": 56, "golem": 58, "boss": 80}
ENEMY_CACHE = {}
WALK_BUCKETS = 12


def get_enemy_sprite(base, scale, blindado, face, bucket):
    key = (base, round(scale, 2), blindado, face, bucket)
    if key not in ENEMY_CACHE:
        w = int(130 * scale)
        h = int(170 * scale)
        canvas = pygame.Surface((w, h), pygame.SRCALPHA)
        ox = w // 2
        oy = int(h * 0.82)
        rep_frame = bucket * (2 * math.pi / 0.32) / WALK_BUCKETS
        ENEMY_DRAWERS[base](canvas, ox, oy, rep_frame, scale, 1)
        if blindado and base != "boss":
            draw_armor_overlay(canvas, ox, oy, rep_frame, scale, 1, base)
        if face < 0:
            canvas = pygame.transform.flip(canvas, True, False)
            ox = w - ox
        ENEMY_CACHE[key] = (canvas, ox, oy)
    return ENEMY_CACHE[key]


class Enemy:
    def __init__(self, tipo, oleada, caminos):
        self.tipo = tipo
        self.data = TIPOS_ENEMIGOS[tipo]
        self.path = random.choice(caminos)
        self.waypoint_index = 0
        self.x, self.y = to_pixel(*self.path[0])
        multiplier = 1.0 + oleada * (0.35 if "boss" in tipo else 0.25)
        self.max_health = int(self.data["hp"] * multiplier)
        self.health = self.max_health
        self.speed_base = self.data["vel"]
        self.progress = 0
        self.anim_frame = random.randint(0, 100)
        self.facing = 1
        self.freeze_timer = 0
        self.poison_stacks = 0
        self.poison_timer = 0
        self.fire_timer = 0
        self.damage_tick = 0
        if "boss" in tipo:
            SONIDOS.play("boss_spawn")

    def update(self, mult, session):
        self.anim_frame += 1 * mult
        self.damage_tick += 1 * mult
        if self.damage_tick >= 60:
            self.damage_tick = 0
            if self.poison_timer > 0:
                poison_damage = 2 * self.poison_stacks
                if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 1:
                    poison_damage += 2
                if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 3:
                    poison_damage += 2
                self.health -= poison_damage
                session.texts.append(FloatingText(self.x, self.y - 30, str(poison_damage), (100, 255, 100)))
                self.poison_timer -= 60
                if self.poison_timer <= 0:
                    self.poison_stacks = 0  # el veneno terminó: no acumular para siempre
            if self.fire_timer > 0:
                self.health -= 5
                session.texts.append(FloatingText(self.x, self.y - 30, "5", (255, 150, 0)))
                self.fire_timer -= 60
        speed = self.speed_base * mult
        if self.freeze_timer > 0:
            speed *= 0.45
            self.freeze_timer -= 1 * mult
        if self.waypoint_index < len(self.path) - 1:
            target_x, target_y = to_pixel(*self.path[self.waypoint_index + 1])
            dx = target_x - self.x
            dy = target_y - self.y
            dist_sq = dx * dx + dy * dy
            distance = math.sqrt(dist_sq) if dist_sq > 0 else 0
            self.progress = self.waypoint_index * 1000 + (1000 - distance)
            if abs(dx) > abs(dy) and abs(dx) > 1:
                self.facing = 1 if dx > 0 else -1
            if dist_sq < speed * speed or distance == 0:
                self.x, self.y = target_x, target_y
                self.waypoint_index += 1
            else:
                self.x += dx / distance * speed
                self.y += dy / distance * speed
            return False
        return True

    def draw(self, surf):
        is_boss = "boss" in self.tipo
        base = self.tipo.split("_")[0]
        scale = ENEMY_SCALES.get(base, 1.0)
        radius = int(self.data["radio"] * (1.6 if is_boss else 1.0))
        draw_shadow(surf, self.x, self.y, radius)
        blindado = bool(self.data.get("blindado")) and not is_boss
        bucket = int((self.anim_frame * 0.32) % (2 * math.pi) / (2 * math.pi) * WALK_BUCKETS) % WALK_BUCKETS
        sprite, ox, oy = get_enemy_sprite(base, scale, blindado, self.facing, bucket)
        surf.blit(sprite, (int(self.x - ox), int(self.y - oy)))
        if self.freeze_timer > 0:
            r = int(radius + 5)
            ice = pygame.Surface((r * 2, r * 2), pygame.SRCALPHA)
            pygame.draw.circle(ice, (150, 220, 255, 70), (r, r), r)
            surf.blit(ice, (int(self.x - r), int(self.y - r)), special_flags=pygame.BLEND_RGBA_ADD)
        top = ENEMY_HP_OFFSET.get(base, 40)
        if self.poison_stacks > 0:
            for i in range(min(3, self.poison_stacks)):
                pygame.draw.circle(surf, (60, 230, 60), (int(self.x - 6 + i * 6), int(self.y - top + 8)), 2)
        if self.fire_timer > 0:
            pygame.draw.circle(surf, (255, 130, 0), (int(self.x + random.randint(-5, 5)), int(self.y - top + 2)), random.randint(1, 3))
        if not is_boss and self.health < self.max_health:
            ratio = max(0.0, self.health / self.max_health)
            bw = int(30 * scale)
            bx = int(self.x - bw // 2)
            by = int(self.y - top)
            pygame.draw.rect(surf, (20, 0, 0), (bx - 1, by - 1, bw + 2, 6))
            pygame.draw.rect(surf, (90, 0, 0), (bx, by, bw, 4))
            col = (60, 220, 60) if ratio > 0.5 else (230, 200, 40) if ratio > 0.25 else (230, 60, 40)
            pygame.draw.rect(surf, col, (bx, by, int(bw * ratio), 4))

    def _draw_goblin(self, surf, bounce, scale):
        body_color = (62, 174, 72)
        x = int(self.x)
        y = int(self.y + bounce)
        draw_gloss_ellipse(surf, (54, 58, 46), (x - int(8 * scale), y - int(20 * scale), int(16 * scale), int(19 * scale)), border=max(1, int(scale)))
        pygame.draw.polygon(surf, (42, 125, 50), [(x - int(8 * scale), y - int(15 * scale)), (x - int(17 * scale), y - int(12 * scale)), (x - int(8 * scale), y - int(10 * scale))])
        pygame.draw.polygon(surf, (42, 125, 50), [(x + int(8 * scale), y - int(15 * scale)), (x + int(17 * scale), y - int(12 * scale)), (x + int(8 * scale), y - int(10 * scale))])
        draw_gloss_ellipse(surf, body_color, (x - int(7 * scale), y - int(22 * scale), int(14 * scale), int(13 * scale)), border=max(1, int(scale)))
        pygame.draw.polygon(surf, (45, 145, 60), [(x, y - int(14 * scale)), (x + int(9 * scale), y - int(7 * scale)), (x, y - int(5 * scale))])
        pygame.draw.circle(surf, (20, 20, 18), (x - int(3 * scale), y - int(17 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (20, 20, 18), (x + int(3 * scale), y - int(17 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (240, 255, 180), (x - int(3 * scale), y - int(17 * scale)), max(1, int(scale)))
        pygame.draw.circle(surf, (240, 255, 180), (x + int(3 * scale), y - int(17 * scale)), max(1, int(scale)))
        pygame.draw.line(surf, (95, 58, 28), (x + int(10 * scale), y - int(2 * scale)), (x + int(17 * scale), y - int(23 * scale)), max(2, int(2 * scale)))
        pygame.draw.circle(surf, (110, 245, 255), (x + int(17 * scale), y - int(23 * scale)), int(4 * scale))
        pygame.draw.circle(surf, (245, 255, 255), (x + int(16 * scale), y - int(24 * scale)), max(1, int(scale)))

    def _draw_orc(self, surf, bounce, scale):
        x = int(self.x)
        y = int(self.y + bounce)
        
        # Cuerpo principal - más musculoso y oscuro
        body_color = (110, 70, 50)  # Marrón oscuro menazante
        pygame.draw.ellipse(surf, body_color, (x - int(12 * scale), y - int(26 * scale), int(24 * scale), int(26 * scale)))
        
        # Sombreado del cuerpo para efecto 3D
        pygame.draw.ellipse(surf, (80, 50, 35), (x - int(11 * scale), y - int(25 * scale), int(22 * scale), int(3 * scale)))
        pygame.draw.ellipse(surf, (60, 40, 30), (x - int(12 * scale), y - int(15 * scale), int(24 * scale), int(2 * scale)))
        
        # Músculos del pecho
        pygame.draw.circle(surf, (130, 85, 60), (x - int(6 * scale), y - int(18 * scale)), int(4 * scale))
        pygame.draw.circle(surf, (130, 85, 60), (x + int(6 * scale), y - int(18 * scale)), int(4 * scale))
        
        # Brazos musculosos
        pygame.draw.ellipse(surf, (100, 60, 40), (x - int(14 * scale), y - int(15 * scale), int(5 * scale), int(16 * scale)))
        pygame.draw.ellipse(surf, (100, 60, 40), (x + int(10 * scale), y - int(15 * scale), int(5 * scale), int(16 * scale)))
        
        # Manos/puños
        pygame.draw.circle(surf, (90, 50, 30), (x - int(14 * scale), y - int(2 * scale)), int(3 * scale))
        pygame.draw.circle(surf, (90, 50, 30), (x + int(15 * scale), y - int(2 * scale)), int(3 * scale))
        
        # Cabeza - más grande y amenazante
        head_color = (130, 90, 70)
        pygame.draw.circle(surf, head_color, (x, y - int(32 * scale)), int(8 * scale))
        
        # Sombreado de cabeza
        pygame.draw.ellipse(surf, (100, 70, 55), (x - int(7 * scale), y - int(34 * scale), int(14 * scale), int(3 * scale)))
        
        # Mandíbula pronunciada
        pygame.draw.ellipse(surf, (100, 65, 50), (x - int(7 * scale), y - int(26 * scale), int(14 * scale), int(5 * scale)))
        pygame.draw.line(surf, (70, 45, 35), (x - int(7 * scale), y - int(23 * scale)), (x + int(7 * scale), y - int(23 * scale)), int(2 * scale))
        
        # Ojos malvados - rojizos
        pygame.draw.circle(surf, (50, 30, 20), (x - int(3 * scale), y - int(34 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (50, 30, 20), (x + int(3 * scale), y - int(34 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (220, 50, 50), (x - int(3 * scale), y - int(34 * scale)), int(1 * scale))
        pygame.draw.circle(surf, (220, 50, 50), (x + int(3 * scale), y - int(34 * scale)), int(1 * scale))
        
        # Cuernos - amenazantes
        pygame.draw.line(surf, (80, 60, 40), (x - int(5 * scale), y - int(38 * scale)), (x - int(8 * scale), y - int(45 * scale)), int(2 * scale))
        pygame.draw.line(surf, (80, 60, 40), (x + int(5 * scale), y - int(38 * scale)), (x + int(8 * scale), y - int(45 * scale)), int(2 * scale))
        
        # Púas/espinas en los hombros
        for i in [-1, 1]:
            pygame.draw.polygon(surf, (140, 100, 70), [(x + int(i * 12 * scale), y - int(20 * scale)), (x + int(i * 15 * scale), y - int(22 * scale)), (x + int(i * 12 * scale), y - int(16 * scale))])

    def _draw_golem(self, surf, bounce, scale):
        x = int(self.x)
        y = int(self.y + bounce)
        w = int(24 * scale)
        h = int(28 * scale)
        draw_iso_block(surf, x, y, w, h, int(6 * scale), (145, 148, 154), (98, 100, 108))
        pygame.draw.line(surf, (62, 62, 68), (x - int(10 * scale), y - h + int(5 * scale)), (x + int(9 * scale), y - int(4 * scale)), int(2 * scale))
        pygame.draw.line(surf, (74, 54, 34), (x + int(9 * scale), y - h + int(2 * scale)), (x - int(8 * scale), y - int(8 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (126, 128, 136), (x, y - int(32 * scale)), int(8 * scale))
        pygame.draw.circle(surf, (160, 165, 170), (x - int(2 * scale), y - int(35 * scale)), int(3 * scale))
        pygame.draw.circle(surf, (70, 230, 255), (x - int(3 * scale), y - int(32 * scale)), max(1, int(2 * scale)))
        pygame.draw.circle(surf, (70, 230, 255), (x + int(3 * scale), y - int(32 * scale)), max(1, int(2 * scale)))
        pygame.draw.line(surf, (200, 200, 180), (x - int(3 * scale), y - int(32 * scale)), (x - int(8 * scale), y - int(40 * scale)), int(2 * scale))
        pygame.draw.line(surf, (200, 200, 180), (x + int(3 * scale), y - int(32 * scale)), (x + int(8 * scale), y - int(40 * scale)), int(2 * scale))
        club_x, club_y = x - int(15 * scale), y - int(15 * scale)
        pygame.draw.line(surf, (90, 60, 40), (club_x, club_y), (club_x - int(6 * scale), club_y - int(15 * scale)), int(5 * scale))
        pygame.draw.circle(surf, (150, 150, 150), (club_x - int(6 * scale), club_y - int(15 * scale)), int(4 * scale))

    def _draw_armor_overlay(self, surf, bounce, scale):
        x = int(self.x)
        y = int(self.y + bounce)
        steel = (150, 158, 168)
        dark = (62, 68, 78)
        pygame.draw.arc(surf, shade(steel, 35), (x - int(13 * scale), y - int(31 * scale), int(26 * scale), int(18 * scale)), math.pi, math.pi * 2, max(2, int(2 * scale)))
        pygame.draw.rect(surf, steel, (x - int(9 * scale), y - int(24 * scale), int(18 * scale), int(10 * scale)), border_radius=int(3 * scale))
        pygame.draw.rect(surf, dark, (x - int(9 * scale), y - int(24 * scale), int(18 * scale), int(10 * scale)), max(1, int(scale)), border_radius=int(3 * scale))
        pygame.draw.line(surf, shade(steel, 45), (x - int(7 * scale), y - int(22 * scale)), (x + int(6 * scale), y - int(22 * scale)), max(1, int(scale)))
        pygame.draw.circle(surf, (220, 215, 170), (x, y - int(19 * scale)), max(1, int(2 * scale)))

    def _draw_boss(self, surf, bounce, scale):
        x = int(self.x)
        y = int(self.y + bounce)
        
        # CUERPO PRINCIPAL - Gigante y musculoso
        body_color = (80, 35, 35)  # Rojo sangre oscuro
        pygame.draw.rect(surf, body_color, (x - int(20 * scale), y - int(48 * scale), int(40 * scale), int(50 * scale)), border_radius=int(8 * scale))
        
        # Sombreado gradual del cuerpo
        pygame.draw.rect(surf, (60, 25, 25), (x - int(20 * scale), y - int(48 * scale), int(40 * scale), int(4 * scale)), border_radius=int(8 * scale))
        pygame.draw.rect(surf, (50, 20, 20), (x - int(20 * scale), y - int(30 * scale), int(40 * scale), int(2 * scale)))
        
        # Pecho - músculos definidos
        pygame.draw.circle(surf, (100, 45, 45), (x - int(7 * scale), y - int(30 * scale)), int(6 * scale))
        pygame.draw.circle(surf, (100, 45, 45), (x + int(7 * scale), y - int(30 * scale)), int(6 * scale))
        pygame.draw.line(surf, (60, 25, 25), (x, y - int(36 * scale)), (x, y - int(20 * scale)), int(2 * scale))
        
        # Brazos gigantescos
        pygame.draw.ellipse(surf, (90, 40, 40), (x - int(22 * scale), y - int(25 * scale), int(6 * scale), int(28 * scale)))
        pygame.draw.ellipse(surf, (90, 40, 40), (x + int(17 * scale), y - int(25 * scale), int(6 * scale), int(28 * scale)))
        
        # Puños enormes de guerra
        pygame.draw.circle(surf, (100, 50, 50), (x - int(22 * scale), y + int(2 * scale)), int(5 * scale))
        pygame.draw.circle(surf, (100, 50, 50), (x + int(22 * scale), y + int(2 * scale)), int(5 * scale))
        
        # CABEZA - Enorme y aterradora
        head_color = (110, 55, 55)
        pygame.draw.circle(surf, head_color, (x, y - int(52 * scale)), int(14 * scale))
        
        # Sombreado de cabeza 3D
        pygame.draw.ellipse(surf, (80, 40, 40), (x - int(12 * scale), y - int(56 * scale), int(24 * scale), int(4 * scale)))
        pygame.draw.ellipse(surf, (60, 30, 30), (x - int(10 * scale), y - int(52 * scale), int(20 * scale), int(2 * scale)))
        
        # Mandíbula prominente y amenazante
        pygame.draw.ellipse(surf, (90, 45, 45), (x - int(11 * scale), y - int(42 * scale), int(22 * scale), int(8 * scale)))
        pygame.draw.line(surf, (60, 25, 25), (x - int(11 * scale), y - int(37 * scale)), (x + int(11 * scale), y - int(37 * scale)), int(2 * scale))
        
        # OJOS - Terroríficos con brillo demoníaco
        # Blanco del ojo
        pygame.draw.circle(surf, (255, 255, 255), (x - int(6 * scale), y - int(54 * scale)), int(3 * scale))
        pygame.draw.circle(surf, (255, 255, 255), (x + int(6 * scale), y - int(54 * scale)), int(3 * scale))
        # Pupila roja
        pygame.draw.circle(surf, (200, 20, 20), (x - int(5 * scale), y - int(54 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (200, 20, 20), (x + int(7 * scale), y - int(54 * scale)), int(2 * scale))
        # Brillo mágico
        pygame.draw.circle(surf, (255, 100, 100), (x - int(5 * scale), y - int(55 * scale)), int(1 * scale))
        pygame.draw.circle(surf, (255, 100, 100), (x + int(7 * scale), y - int(55 * scale)), int(1 * scale))
        
        # CUERNOS - Enormes y curvos
        pygame.draw.line(surf, (60, 40, 30), (x - int(8 * scale), y - int(62 * scale)), (x - int(14 * scale), y - int(72 * scale)), int(3 * scale))
        pygame.draw.line(surf, (60, 40, 30), (x + int(8 * scale), y - int(62 * scale)), (x + int(14 * scale), y - int(72 * scale)), int(3 * scale))
        # Tips de cuernos - amenazantes
        pygame.draw.circle(surf, (40, 25, 15), (x - int(14 * scale), y - int(72 * scale)), int(2 * scale))
        pygame.draw.circle(surf, (40, 25, 15), (x + int(14 * scale), y - int(72 * scale)), int(2 * scale))
        
        # CORONA/CORONA DE PODER - Aspecto aterrador
        crown_y = y - int(68 * scale)
        pygame.draw.polygon(surf, (200, 160, 20), [(x - int(16 * scale), crown_y), (x - int(12 * scale), crown_y - int(8 * scale)), (x - int(6 * scale), crown_y), (x, crown_y - int(10 * scale)), (x + int(6 * scale), crown_y), (x + int(12 * scale), crown_y - int(8 * scale)), (x + int(16 * scale), crown_y)])
        pygame.draw.polygon(surf, (150, 120, 10), [(x - int(16 * scale), crown_y), (x - int(12 * scale), crown_y - int(8 * scale)), (x - int(6 * scale), crown_y), (x, crown_y - int(10 * scale)), (x + int(6 * scale), crown_y), (x + int(12 * scale), crown_y - int(8 * scale)), (x + int(16 * scale), crown_y)], 2)
        
        # Joyas en la corona - brillan
        for offset in [-8, 0, 8]:
            pygame.draw.circle(surf, (255, 50, 50), (x + int(offset * scale), crown_y - int(5 * scale)), int(2 * scale))
            pygame.draw.circle(surf, (255, 100, 100), (x + int(offset * scale), crown_y - int(5 * scale)), int(1 * scale))
        
        # PÚAS/ESPINAS - Por todo el cuerpo
        spikes = [(x - int(18 * scale), y - int(20 * scale)), (x + int(18 * scale), y - int(20 * scale)), (x - int(18 * scale), y - int(10 * scale)), (x + int(18 * scale), y - int(10 * scale))]
        for spike_x, spike_y in spikes:
            pygame.draw.polygon(surf, (150, 70, 70), [(spike_x, spike_y), (spike_x - int(2 * scale), spike_y - int(6 * scale)), (spike_x + int(2 * scale), spike_y - int(6 * scale))])
        
        # ARMA - Hacha de poder
        axe_x = x + int(26 * scale)
        axe_y = y - int(10 * scale)
        pygame.draw.line(surf, (60, 50, 30), (axe_x, axe_y + int(20 * scale)), (axe_x, axe_y - int(35 * scale)), int(3 * scale))
        pygame.draw.rect(surf, (150, 100, 50), (axe_x - int(8 * scale), axe_y - int(35 * scale), int(16 * scale), int(8 * scale)), border_radius=int(2 * scale))
        pygame.draw.rect(surf, (200, 150, 70), (axe_x - int(7 * scale), axe_y - int(34 * scale), int(14 * scale), int(2 * scale)))
        pygame.draw.circle(surf, (180, 180, 180), (axe_x, axe_y - int(35 * scale)), int(4 * scale))

    def is_dead(self):
        return self.health <= 0


class Tower:
    def __init__(self, x, y, tipo):
        self.x = x
        self.y = y
        self.tipo = tipo
        self.stats = TIPOS_TORRES[tipo]
        self.level = 1
        self.timer = 0
        self._apply_global_improvements()

    def _apply_global_improvements(self):
        boost = 1.0 + 0.10 * PERFIL_JUGADOR["mejoras"]["dano"]
        if PERFIL_JUGADOR["mejoras"]["dano"] == 3:
            boost = 1.40
        self.damage = int(self.stats["daño"] * boost)
        self.range = self.stats["rango"]
        self.cooldown = self.stats["cooldown"]
        if self.tipo == "fuego":
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 1:
                self.damage += 10
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 2:
                self.range += 20
            if PERFIL_JUGADOR["mejoras"]["upg_fuego"] >= 3:
                self.damage += 20
        elif self.tipo == "magia":
            if PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 1:
                self.damage += 15
            if PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 2:
                self.cooldown = max(5, int(self.cooldown * 0.9))
        self.range_sq = self.range * self.range
        self.rect = pygame.Rect(self.x - 15, self.y - 15, 30, 30)
        SONIDOS.play("build")

    def upgrade_cost(self):
        return int(self.stats["costo"] * (0.8 * self.level))

    def upgrade(self):
        self.level += 1
        self.damage = int(self.damage * 1.25)
        self.cooldown = max(5, int(self.cooldown * 0.95))
        self.range = int(self.range * 1.05)
        self.range_sq = self.range * self.range
        SONIDOS.play("build")

    def can_attack(self, enemy):
        dx = enemy.x - self.x
        dy = enemy.y - self.y
        return dx * dx + dy * dy <= self.range_sq

    def update(self, session):
        if self.timer > 0:
            self.timer -= 1
            return
        targets = [e for e in session.enemies if self.can_attack(e)]
        if not targets:
            return
        target = max(targets, key=lambda enemy: enemy.progress)
        projectile_x = self.x
        projectile_y = self.y - (self.stats["altura"] + self.level * 1.2)
        session.projectiles.append(Projectile(projectile_x, projectile_y, target, self.damage, self.tipo))
        # Fogonazo en la boca de la torre
        flash_color = {
            "canon": (255, 200, 90),
            "fuego": (255, 140, 30),
            "veneno": (120, 255, 120),
            "magia": (220, 130, 255),
            "hielo": (160, 235, 255),
        }.get(self.tipo, (255, 240, 170))
        session.vfx.append(Shockwave(projectile_x, projectile_y, flash_color, max_radius=14, duration=8, width=3))
        for _ in range(3):
            session.vfx.append(Particle(projectile_x, projectile_y, flash_color, speed=2.2, size=2, duration=12, glow=True, drag=0.9))
        if self.tipo == "canon":
            session.add_shake(3)
        self.timer = self.cooldown
        sound = {
            "canon": "canon",
            "veneno": "poison",
            "fuego": "fire",
            "magia": "magia",
        }.get(self.tipo, "shoot")
        SONIDOS.play(sound)

    def draw(self, surf):
        glow_colors = {
            "fuego": (255, 90, 20),
            "magia": (170, 80, 255),
            "hielo": (110, 215, 255),
            "veneno": (80, 235, 80),
        }
        if self.tipo in glow_colors:
            pulse = 0.6 + 0.4 * math.sin(pygame.time.get_ticks() * 0.004 + self.x)
            h = self.stats["altura"] + self.level * 1.5
            draw_glow(surf, self.x, self.y - h - 6, int((11 + self.level * 1.5) * pulse) + 6, glow_colors[self.tipo])
        self._draw_pseudo3d_tower(surf)

    def _draw_pseudo3d_tower(self, surf):
        key = f"{self.tipo}_{self.level}"
        if key not in CACHE_TORRES:
            data = self.stats
            h = int(data["altura"] + self.level * 1.5)
            w = data["ancho"] + 20
            surf_img = pygame.Surface((w + 34, h + 42), pygame.SRCALPHA)
            cx = surf_img.get_width() // 2
            cy = surf_img.get_height() - 8
            pygame.draw.ellipse(surf_img, (0, 0, 0, 85), (cx - w // 2 - 6, cy - 10, w + 12, 14))
            draw_iso_block(surf_img, cx, cy, w + 10, 12, 7, shade(data["color_side"], 22), shade(data["color_side"], -24))
            draw_iso_block(surf_img, cx, cy - 8, w, h, 8, shade(data["color_top"], 10), data["color_side"])
            for stripe in range(3):
                sx = cx - w // 2 + 7 + stripe * max(7, w // 4)
                pygame.draw.line(surf_img, shade(data["color_side"], -35), (sx, cy - h + 7), (sx, cy - 11), 1)
                pygame.draw.line(surf_img, shade(data["color_side"], 38), (sx + 1, cy - h + 7), (sx + 1, cy - 11), 1)
            top = pygame.Rect(cx - w // 2 + 3, cy - h - 19, w - 6, 14)
            pygame.draw.ellipse(surf_img, shade(data["color_top"], -25), top.move(0, 4))
            pygame.draw.ellipse(surf_img, data["color_top"], top)
            pygame.draw.ellipse(surf_img, shade(data["color_top"], 60), (top.x + 5, top.y + 2, max(8, top.w // 2), 4))
            pygame.draw.ellipse(surf_img, (20, 20, 20), top, 1)
            if self.tipo == "arquera":
                pygame.draw.polygon(surf_img, (124, 72, 42), [(cx - 14, cy - h - 16), (cx + 6, cy - h - 34), (cx + 24, cy - h - 16)])
                pygame.draw.polygon(surf_img, (214, 186, 94), [(cx - 9, cy - h - 17), (cx + 6, cy - h - 29), (cx + 19, cy - h - 17)])
                pygame.draw.line(surf_img, (70, 42, 24), (cx + 6, cy - h - 32), (cx + 6, cy - h - 17), 2)
            elif self.tipo == "canon":
                pygame.draw.rect(surf_img, (42, 42, 48), (cx - 6, cy - h - 18, 24, 10), border_radius=4)
                pygame.draw.circle(surf_img, (16, 16, 18), (cx + 18, cy - h - 13), 6)
                pygame.draw.line(surf_img, (130, 130, 140), (cx - 3, cy - h - 16), (cx + 15, cy - h - 16), 2)
            elif self.tipo == "hielo":
                pygame.draw.polygon(surf_img, (220, 255, 255), [(cx, cy - h - 30), (cx - 12, cy - h - 10), (cx + 12, cy - h - 10)])
                pygame.draw.polygon(surf_img, (105, 210, 255), [(cx, cy - h - 30), (cx + 12, cy - h - 10), (cx + 1, cy - h - 14)])
                pygame.draw.line(surf_img, (255, 255, 255), (cx - 3, cy - h - 25), (cx - 9, cy - h - 12), 2)
            elif self.tipo == "veneno":
                pygame.draw.rect(surf_img, (22, 72, 30), (cx - 8, cy - h - 19, 16, 14), border_radius=5)
                pygame.draw.circle(surf_img, (70, 255, 110), (cx, cy - h - 22), 6)
                pygame.draw.circle(surf_img, (210, 255, 190), (cx - 2, cy - h - 24), 2)
                pygame.draw.circle(surf_img, (95, 205, 70), (cx + 9, cy - h - 11), 3)
            elif self.tipo == "fuego":
                pygame.draw.polygon(surf_img, (255, 90, 25), [(cx - 11, cy - h - 14), (cx + 10, cy - h - 14), (cx + 3, cy - h - 38), (cx - 3, cy - h - 26)])
                pygame.draw.polygon(surf_img, (255, 220, 80), [(cx - 5, cy - h - 15), (cx + 5, cy - h - 15), (cx, cy - h - 30)])
                pygame.draw.circle(surf_img, (255, 140, 0), (cx, cy - h - 20), 5)
            elif self.tipo == "magia":
                pygame.draw.circle(surf_img, (120, 60, 170), (cx, cy - h - 18), 13)
                pygame.draw.circle(surf_img, (220, 140, 255), (cx, cy - h - 20), 9)
                pygame.draw.circle(surf_img, (255, 255, 255), (cx - 3, cy - h - 23), 3)
                pygame.draw.arc(surf_img, (255, 210, 255), (cx - 15, cy - h - 34, 30, 30), 0.1, 2.9, 1)
            for i in range(self.level):
                pygame.draw.circle(surf_img, (255, 225, 70), (cx - 8 + i * 6, cy - h + 8), 2)
                pygame.draw.circle(surf_img, (120, 82, 18), (cx - 8 + i * 6, cy - h + 8), 2, 1)
            CACHE_TORRES[key] = (surf_img, cx, cy)
        image, anc_x, anc_y = CACHE_TORRES[key]
        surf.blit(image, (int(self.x - anc_x), int(self.y - anc_y)))


class Projectile:
    def __init__(self, x, y, target, damage, tipo):
        self.x = x
        self.y = y
        self.target = target
        self.damage = damage
        self.tipo = tipo
        self.active = True
        self.speed = 16 if tipo == "magia" else 12
        self.trail = []

    def update(self, session, mult=1):
        if not self.active or self.target.is_dead():
            self.active = False
            return None
        self.trail.append((self.x, self.y))
        if len(self.trail) > 7:
            self.trail.pop(0)
        tx = self.target.x
        ty = self.target.y - 10
        dx = tx - self.x
        dy = ty - self.y
        dist_sq = dx * dx + dy * dy
        step = self.speed * mult
        if dist_sq < step * step or dist_sq == 0:
            self._hit(session)
            self.active = False
            return "hit"
        distance = math.sqrt(dist_sq)
        self.x += dx / distance * step
        self.y += dy / distance * step
        return None

    def _hit(self, session):
        self.target.health -= self.damage
        color = {
            "fuego": (255, 100, 0),
            "hielo": (100, 200, 255),
            "canon": (255, 80, 80),
            "magia": (255, 120, 255),
        }.get(self.tipo, (255, 255, 255))
        heavy = self.tipo in ["canon", "magia"]
        session.texts.append(FloatingText(self.target.x, self.target.y - 15, str(self.damage), color, crit=heavy))
        # Destello + onda de choque en el impacto
        draw_color = color if color != (255, 255, 255) else (255, 240, 180)
        session.vfx.append(Shockwave(self.target.x, self.target.y - 10, draw_color,
                                     max_radius=34 if heavy else 20,
                                     duration=18 if heavy else 12,
                                     width=4 if heavy else 3))
        for _ in range(10 if heavy else 5):
            session.vfx.append(Particle(self.target.x, self.target.y, color,
                                        speed=3.4 if heavy else 1.8, size=3 if heavy else 2,
                                        duration=24, gravity=0.12, glow=heavy, drag=0.92))
        session.add_shake(6 if heavy else 1.8)
        if self.tipo == "hielo":
            self.target.freeze_timer = 90
        elif self.tipo == "veneno":
            self.target.poison_stacks += 1
            self.target.poison_timer = 300 + (120 if PERFIL_JUGADOR["mejoras"]["upg_veneno"] >= 2 else 0)
        elif self.tipo == "fuego":
            self.target.fire_timer = 180
        if self.tipo == "magia" and PERFIL_JUGADOR["mejoras"]["upg_arcana"] >= 3:
            for enemy in session.enemies:
                if enemy is not self.target:
                    if (enemy.x - self.target.x) ** 2 + (enemy.y - self.target.y) ** 2 < 80 ** 2:
                        splash = int(self.damage * 0.5)
                        enemy.health -= splash
                        session.texts.append(FloatingText(enemy.x, enemy.y - 15, str(splash), (200, 50, 200)))
                        for _ in range(4):
                            session.vfx.append(Particle(enemy.x, enemy.y, (255, 120, 255), speed=2))
        SONIDOS.play("hit")

    def draw(self, surf):
        color = {
            "hielo": (140, 230, 255),
            "veneno": (100, 255, 100),
            "fuego": (255, 130, 0),
            "magia": (255, 100, 255),
        }.get(self.tipo, (255, 255, 180))
        head = 4 if self.tipo == "magia" else 3
        n = len(self.trail)
        for i, (tx, ty) in enumerate(self.trail):
            f = (i + 1) / max(1, n)
            r = head * f
            if r >= 1:
                draw_glow(surf, tx, ty, int(r * 2.2) + 1, color)
        draw_glow(surf, self.x, self.y, head * 3, color)
        pygame.draw.circle(surf, color, (int(self.x), int(self.y)), head)
        pygame.draw.circle(surf, (255, 255, 255), (int(self.x), int(self.y)), max(1, head - 2))


class GameSession:
    def __init__(self, modo, max_waves=None, nivel=1, dificultad_infinita="facil"):
        self.modo = modo
        self.max_waves = max_waves
        self.nivel = nivel
        self.dificultad = dificultad_infinita
        self.selected_tower = None
        self._build_map()
        self._reset_state()
        self._create_ui_buttons()
        self._render_background()
        self.start_wave()

    def _build_map(self):
        self.es_desierto = self.modo == "campana" and self.nivel == 5
        if self.modo == "infinito":
            self.paths = PathBuilder.generate_infinite_paths(self.dificultad)
            self.bg_color = COLORS["grass_light"]
            self.grid_color = COLORS["grass_dark"]
            self.path_color = COLORS["path_bosque"]
        elif self.es_desierto:
            self.paths = [RUTA_1, RUTA_2, RUTA_3]
            self.bg_color = COLORS["desert_light"]
            self.grid_color = COLORS["desert_dark"]
            self.path_color = COLORS["sand_path"]
        else:
            self.paths = niveles.construir_caminos(self.nivel, PathBuilder.connect_grid)
            self.bg_color, self.grid_color, self.path_color = niveles.NIVELES[self.nivel]["paleta"]
        self.path_cells = {cell for path in self.paths for cell in path}
        self.path_pixels = [[to_pixel(*cell) for cell in path] for path in self.paths]
        self.decorations = []
        goal = self.paths[0][-1]
        for _ in range(40):
            dx = random.randint(1, GRID_W - 2)
            dy = random.randint(1, GRID_H - 2)
            if (dx, dy) not in self.path_cells and abs(dx - goal[0]) >= 3 and abs(dy - goal[1]) >= 3:
                self.decorations.append(to_pixel(dx, dy))

    def _reset_state(self):
        datos = niveles.NIVELES.get(self.nivel) if self.modo == "campana" else None
        self.money = datos["oro_inicial"] if datos else 450
        self.lives = 20
        self.wave = 1
        self.gold_earned = 0
        self.enemies = []
        self.towers = []
        self.projectiles = []
        self.vfx = []
        self.texts = []
        self.spawn_timer = 0
        self.enemies_remaining = 0
        self.boss_target = None
        self.state = "JUGANDO"
        self.paused = False
        self.speed = 1
        self.tower_choice = "arquera"
        self.shake = 0.0
        self.frame = 0
        self.world_surf = pygame.Surface((ANCHO_LOGICO, ALTO_LOGICO))
        self.ambient = [{
            "x": random.uniform(0, ANCHO_LOGICO),
            "y": random.uniform(0, ALTO_LOGICO - 100),
            "ph": random.uniform(0, 6.28),
            "sp": random.uniform(0.15, 0.5),
        } for _ in range(26)]

    def add_shake(self, amount):
        self.shake = min(20.0, self.shake + amount)

    def _create_ui_buttons(self):
        # Botón unificado de menú/salida - más grande para móvil
        self.btn_menu = pygame.Rect(10, 10, 120, 40)
        self.btn_speed = pygame.Rect(ANCHO_LOGICO - 180, 10, 60, 25)
        self.btn_pause = pygame.Rect(ANCHO_LOGICO - 100, 10, 60, 25)
        self.btn_upgrade = pygame.Rect(ANCHO_LOGICO // 2 - 70, ALTO_LOGICO - 70, 140, 45)
        unlocked = PERFIL_JUGADOR["mejoras"]["torres"]
        available = ["arquera", "canon", "hielo"]
        if unlocked >= 1:
            available.append("veneno")
        if unlocked >= 2:
            available.append("fuego")
        if unlocked >= 3:
            available.append("magia")
        self.tower_buttons = []
        start_x = (ANCHO_LOGICO - (len(available) * 110 - 10)) // 2
        for i, tipo in enumerate(available):
            self.tower_buttons.append({"rect": pygame.Rect(start_x + i * 110, ALTO_LOGICO - 80, 100, 65), "tipo": tipo})

    def _render_background(self):
        self.background = pygame.Surface((ANCHO_LOGICO, ALTO_LOGICO))
        # Degradado vertical de base para dar profundidad (claro arriba, oscuro abajo)
        top_tone = shade(self.bg_color, 22)
        bot_tone = shade(self.bg_color, -34)
        for y in range(ALTO_LOGICO):
            f = y / (ALTO_LOGICO - 1)
            pygame.draw.line(self.background, mix_color(top_tone, bot_tone, f), (0, y), (ANCHO_LOGICO, y))
        for gx in range(GRID_W):
            for gy in range(GRID_H):
                cell = (gx, gy)
                rect = get_rect(gx, gy)
                depth = gy / (GRID_H - 1)  # 0 arriba, 1 abajo
                if cell in self.path_cells:
                    pcol = mix_color(shade(self.path_color, 14), shade(self.path_color, -22), depth)
                    pygame.draw.rect(self.background, pcol, rect)
                    # Núcleo central más claro (sendero gastado)
                    core = rect.inflate(-10, -10)
                    pygame.draw.rect(self.background, shade(pcol, 16), core, border_radius=5)
                    edge_color = shade(pcol, -34)
                    glow_edge = shade(pcol, 26)
                    if (gx - 1, gy) not in self.path_cells:
                        pygame.draw.line(self.background, edge_color, rect.topleft, rect.bottomleft, 2)
                    if (gx + 1, gy) not in self.path_cells:
                        pygame.draw.line(self.background, edge_color, rect.topright, rect.bottomright, 2)
                    if (gx, gy - 1) not in self.path_cells:
                        pygame.draw.line(self.background, glow_edge, rect.topleft, rect.topright, 2)
                    if (gx, gy + 1) not in self.path_cells:
                        pygame.draw.line(self.background, edge_color, rect.bottomleft, rect.bottomright, 2)
                    for k in range(3):
                        px = rect.x + ((gx * 17 + gy * 29 + k * 11) % GRID_SIZE)
                        py = rect.y + ((gx * 31 + gy * 13 + k * 7) % GRID_SIZE)
                        pebble = shade(pcol, -22 if k % 2 else 26)
                        pygame.draw.circle(self.background, pebble, (px, py), 1)
                else:
                    base0 = self.grid_color if (gx + gy) % 2 == 0 else self.bg_color
                    base = mix_color(shade(base0, 18), shade(base0, -30), depth)
                    pygame.draw.rect(self.background, base, rect)
                    tint = shade(base, 18 if (gx * 3 + gy * 5) % 4 == 0 else -12)
                    if self.es_desierto:
                        pygame.draw.line(self.background, tint, (rect.x + 4, rect.y + 8), (rect.x + 26, rect.y + 4), 1)
                        pygame.draw.line(self.background, shade(base, -18), (rect.x + 7, rect.y + 24), (rect.x + 28, rect.y + 28), 1)
                    else:
                        for k in range(3):
                            bx = rect.x + ((gx * 19 + gy * 7 + k * 14) % GRID_SIZE)
                            by = rect.y + ((gx * 11 + gy * 23 + k * 9) % GRID_SIZE)
                            blade = shade(base, 30) if k == 0 else tint
                            pygame.draw.line(self.background, blade, (bx, by), (bx + 2, by - 6), 1)
        for px, py in self.decorations:
            if self.es_desierto:
                self._draw_cactus(self.background, px, py)
            else:
                self._draw_tree(self.background, px, py)
        castle_x, castle_y = to_pixel(*self.paths[0][-1])
        draw_shadow(self.background, castle_x, castle_y + 10, 70)
        self._draw_castle(self.background, castle_x, castle_y)

    def start_wave(self):
        self.boss_target = None
        if self.modo == "campana" and self.wave > self.max_waves:
            self.state = "VICTORIA"
            if self.nivel == PERFIL_JUGADOR["niveles_desbloqueados"]:
                PERFIL_JUGADOR["niveles_desbloqueados"] += 1
            PERFIL_JUGADOR["oro_global"] += self.gold_earned
            guardar_perfil()
            return
        self.enemies_remaining = 1 if self.wave % 5 == 0 else round((5 + self.wave * 2) * self._datos_nivel("enemigos_x", 1.0))

    def _datos_nivel(self, clave, defecto):
        if self.modo == "campana" and self.nivel in niveles.NIVELES:
            return niveles.NIVELES[self.nivel][clave]
        return defecto

    def update(self):
        if self.state != "JUGANDO" or self.paused:
            return
        for _ in range(1 if self.speed == 1 else 2):
            if self.state != "JUGANDO":
                break
            if self.enemies_remaining > 0:
                self.spawn_timer += 1
                if self.spawn_timer > 60:
                    self.spawn_timer = 0
                    enemy_type = self._choose_enemy_type()
                    enemy = Enemy(enemy_type, self.wave, self.paths)
                    self.enemies.append(enemy)
                    if "boss" in enemy_type:
                        self.boss_target = enemy
                    self.enemies_remaining -= 1
            elif not self.enemies:
                self.wave += 1
                self.start_wave()
            for tower in self.towers:
                tower.update(self)
            for projectile in self.projectiles[:]:
                projectile.update(self)
                if not projectile.active:
                    self.projectiles.remove(projectile)
            for enemy in self.enemies[:]:
                if enemy.is_dead():
                    self._handle_enemy_killed(enemy)
                    continue
                arrived = enemy.update(1, self)
                if arrived:
                    self.enemies.remove(enemy)
                    if enemy is self.boss_target:
                        self.boss_target = None
                    self.lives -= 5 if "boss" in enemy.tipo else 1
                    if self.lives <= 0:
                        self.lives = 0
                        self.state = "DERROTA"
                        PERFIL_JUGADOR["oro_global"] += self.gold_earned
                        guardar_perfil()
                        break
            for v in self.vfx[:]:
                v.update(1)
                if v.life <= 0:
                    self.vfx.remove(v)
            for text in self.texts[:]:
                text.update(1)
                if text.life <= 0:
                    self.texts.remove(text)
        if self.shake > 0.1:
            self.shake *= 0.86
        else:
            self.shake = 0.0

    def _choose_enemy_type(self):
        if self.wave % 5 == 0:
            return "boss"
        w = self.wave + self._datos_nivel("adelanto", 0)
        if w < 3:
            return "goblin"
        probability = random.random()
        if w < 6:
            return "goblin" if probability < 0.7 else "orco"
        if probability < 0.4:
            return "goblin"
        if probability < 0.8:
            return "orco"
        return "golem"

    def _gold_multiplier(self):
        level = PERFIL_JUGADOR["mejoras"]["oro"]
        return 1.0 + (0.2 * level if level < 3 else 0.7)

    def _handle_enemy_killed(self, enemy):
        reward = int(enemy.data["reward"] * self._gold_multiplier())
        self.money += reward
        self.gold_earned += reward
        SONIDOS.play("gold")
        self.texts.append(FloatingText(enemy.x, enemy.y, f"+${reward}", (255, 215, 0)))
        is_boss = "boss" in enemy.tipo
        # Explosión de muerte
        self.vfx.append(Shockwave(enemy.x, enemy.y - 8, (255, 230, 120),
                                  max_radius=70 if is_boss else 30,
                                  duration=26 if is_boss else 16, width=5 if is_boss else 3))
        burst = 26 if is_boss else 12
        for _ in range(burst):
            self.vfx.append(Particle(enemy.x, enemy.y - 6, (255, 220, 0),
                                     speed=4.2 if is_boss else 2.4, size=4 if is_boss else 2.6,
                                     duration=30, gravity=0.16, glow=True, drag=0.93))
        # Restos oscuros del enemigo
        for _ in range(6 if is_boss else 3):
            self.vfx.append(Particle(enemy.x, enemy.y - 6, (90, 70, 60),
                                     speed=2.6, size=3, duration=26, gravity=0.22, drag=0.95))
        self.add_shake(16 if is_boss else 2.5)
        if enemy is self.boss_target:
            self.boss_target = None
        if enemy in self.enemies:
            self.enemies.remove(enemy)

    def draw(self):
        self.frame += 1
        world = self.world_surf
        world.blit(self.background, (0, 0))
        self._draw_path_flow(world)
        self._draw_ambient(world)
        if self.selected_tower:
            rng = self.selected_tower.range
            overlay = pygame.Surface((rng * 2, rng * 2), pygame.SRCALPHA)
            pulse = 60 + int(30 * math.sin(self.frame * 0.12))
            pygame.draw.circle(overlay, (255, 255, 255, 28), (rng, rng), rng)
            pygame.draw.circle(overlay, (255, 230, 120, pulse), (rng, rng), rng, 2)
            world.blit(overlay, (self.selected_tower.x - rng, self.selected_tower.y - rng))
        for obj in sorted(self.enemies + self.towers, key=lambda item: getattr(item, "y", 0)):
            obj.draw(world)
        for projectile in self.projectiles:
            projectile.draw(world)
        for v in self.vfx:
            v.draw(world)
        for text in self.texts:
            text.draw(world)
        world.blit(VIGNETTE, (0, 0))
        # Sacudida de cámara
        if self.shake > 0.5:
            s = self.shake
            ox = random.uniform(-s, s)
            oy = random.uniform(-s, s)
            VENTANA.fill((6, 5, 12))
            VENTANA.blit(world, (int(ox), int(oy)))
        else:
            VENTANA.blit(world, (0, 0))
        if self.boss_target:
            self._draw_boss_bar()
        self._draw_ui()
        if self.state != "JUGANDO":
            self._draw_end_overlay()

    def _draw_path_flow(self, surf):
        """Pulsos de energía que recorren el camino hacia el castillo."""
        t = self.frame
        for pts in self.path_pixels:
            n = len(pts)
            if n < 2:
                continue
            for k in range(0, n, 4):
                idx = (k + int(t * 0.35)) % n
                x, y = pts[idx]
                pulse = 0.55 + 0.45 * math.sin(t * 0.12 + k * 0.5)
                draw_glow(surf, x, y, 4 + int(3 * pulse), (255, 224, 140))

    def _draw_ambient(self, surf):
        """Motas de luz flotantes: luciérnagas en bosque, brasas en desierto."""
        desert = self.es_desierto
        col = (255, 170, 70) if desert else (190, 255, 150)
        limit = ALTO_LOGICO - 95
        for m in self.ambient:
            m["x"] += math.sin(self.frame * 0.01 + m["ph"]) * 0.3 + (0.35 if desert else 0.0)
            m["y"] += (m["sp"] * 0.4) if desert else (-m["sp"])
            if m["y"] < -5:
                m["y"] = limit
            elif m["y"] > limit:
                m["y"] = 0
            if m["x"] < 0:
                m["x"] = ANCHO_LOGICO
            elif m["x"] > ANCHO_LOGICO:
                m["x"] = 0
            tw = 0.4 + 0.6 * (0.5 + 0.5 * math.sin(self.frame * 0.06 + m["ph"]))
            draw_glow(surf, m["x"], m["y"], 2 + int(2.5 * tw), col)

    def _draw_ui(self):
        pygame.draw.rect(VENTANA, COLORS["ui_bg"], (0, ALTO_LOGICO - 90, ANCHO_LOGICO, 90))
        pygame.draw.line(VENTANA, COLORS["ui_border"], (0, ALTO_LOGICO - 90), (ANCHO_LOGICO, ALTO_LOGICO - 90), 3)
        mx, my = pygame.mouse.get_pos()
        
        # Botón unificado de MENU/SALIR arriba a la izquierda (mejorado)
        btn_color = COLORS["btn_hover"] if self.btn_menu.collidepoint(mx, my) else (150, 50, 50)
        pygame.draw.rect(VENTANA, btn_color, self.btn_menu, border_radius=5)
        pygame.draw.rect(VENTANA, (200, 100, 100), self.btn_menu, 2, border_radius=5)
        menu_text = font_md.render("MENU/X", True, COLORS["text"])
        VENTANA.blit(menu_text, (self.btn_menu.centerx - menu_text.get_width() // 2, self.btn_menu.centery - menu_text.get_height() // 2))
        
        if self.selected_tower:
            tower = self.selected_tower
            cost = tower.upgrade_cost()
            pygame.draw.rect(VENTANA, COLORS["btn_normal"], self.btn_upgrade, border_radius=8)
            pygame.draw.rect(VENTANA, COLORS["ui_border"], self.btn_upgrade, 2, border_radius=8)
            label = font_lg.render(f"{TIPOS_TORRES[tower.tipo]['nombre']} Lv{tower.level}", True, COLORS["text"])
            VENTANA.blit(label, (50, ALTO_LOGICO - 65))
            color = COLORS["btn_upgrade"] if self.money >= cost else (100, 100, 100)
            pygame.draw.rect(VENTANA, color, self.btn_upgrade, border_radius=8)
            pygame.draw.rect(VENTANA, COLORS["ui_border"], self.btn_upgrade, 2, border_radius=8)
            txt = font_md.render(f"UPGRADE ${cost}", True, COLORS["text"])
            VENTANA.blit(txt, (self.btn_upgrade.centerx - txt.get_width() // 2, self.btn_upgrade.centery - txt.get_height() // 2))
            VENTANA.blit(font_ui.render("Click fuera para cancelar", True, (170, 170, 170)), (self.btn_upgrade.right + 10, ALTO_LOGICO - 50))
        else:
            for btn in self.tower_buttons:
                rect = btn["rect"]
                tipo = btn["tipo"]
                data = TIPOS_TORRES[tipo]
                active = self.tower_choice == tipo
                color = COLORS["btn_hover"] if rect.collidepoint(mx, my) else COLORS["btn_normal"]
                pygame.draw.rect(VENTANA, color, rect, border_radius=5)
                if active:
                    pygame.draw.rect(VENTANA, COLORS["ui_border"], (rect.x - 2, rect.y - 2, rect.w + 4, rect.h + 4), border_radius=5)
                pygame.draw.rect(VENTANA, COLORS["ui_border"], rect, 2, border_radius=5)
                pygame.draw.circle(VENTANA, data["color_top"], (rect.x + 20, rect.centery), 10)
                VENTANA.blit(font_ui.render(data["nombre"], True, COLORS["text"]), (rect.x + 35, rect.y + 12))
                VENTANA.blit(font_ui.render(f"${data['costo']}", True, (255, 215, 0)), (rect.x + 35, rect.y + 30))
        pygame.draw.rect(VENTANA, COLORS["btn_normal"], self.btn_pause, border_radius=5)
        VENTANA.blit(font_ui.render("PAUSA", True, COLORS["text"]), (self.btn_pause.x + 10, self.btn_pause.y + 5))
        pygame.draw.rect(VENTANA, COLORS["btn_normal"], self.btn_speed, border_radius=5)
        VENTANA.blit(font_ui.render(f"x{self.speed}", True, COLORS["text"]), (self.btn_speed.x + 20, self.btn_speed.y + 5))
        status = font_lg.render(f"Oro {self.money}   Vida {self.lives}   Oleada {self.wave}", True, COLORS["text"])
        VENTANA.blit(status, (120, 10))

    def _draw_end_overlay(self):
        overlay = pygame.Surface((ANCHO_LOGICO, ALTO_LOGICO), pygame.SRCALPHA)
        overlay.fill((0, 0, 0, 200))
        VENTANA.blit(overlay, (0, 0))
        title = font_xl.render(self.state, True, (255, 255, 255))
        VENTANA.blit(title, (ANCHO_LOGICO // 2 - title.get_width() // 2, ALTO_LOGICO // 2 - 60))
        earned = font_md.render(f"Oro conseguido: {self.gold_earned}", True, (255, 215, 0))
        continue_text = font_md.render("Click para volver al menú", True, (210, 210, 210))
        VENTANA.blit(earned, (ANCHO_LOGICO // 2 - earned.get_width() // 2, ALTO_LOGICO // 2))
        VENTANA.blit(continue_text, (ANCHO_LOGICO // 2 - continue_text.get_width() // 2, ALTO_LOGICO // 2 + 40))

    def _draw_boss_bar(self):
        bar_width = 400
        bar_height = 20
        x = ANCHO_LOGICO // 2 - bar_width // 2
        y = 110
        pygame.draw.rect(VENTANA, (50, 0, 0), (x, y, bar_width, bar_height))
        ratio = max(0.0, self.boss_target.health / self.boss_target.max_health)
        pygame.draw.rect(VENTANA, (200, 0, 0), (x, y, int(bar_width * ratio), bar_height))
        pygame.draw.rect(VENTANA, (255, 255, 255), (x, y, bar_width, bar_height), 2)
        title = font_lg.render("¡¡REY OGRO!!", True, (200, 50, 50))
        VENTANA.blit(title, (ANCHO_LOGICO // 2 - title.get_width() // 2, 80))

    def click(self, mx, my):
        if self.state != "JUGANDO":
            SONIDOS.play("click")
            return "salir"
        if self.btn_menu.collidepoint(mx, my):
            SONIDOS.play("click")
            PERFIL_JUGADOR["oro_global"] += self.gold_earned
            guardar_perfil()
            return "salir"
        if self.btn_pause.collidepoint(mx, my):
            SONIDOS.play("click")
            self.paused = not self.paused
            return
        if self.btn_speed.collidepoint(mx, my):
            SONIDOS.play("click")
            self.speed = 2 if self.speed == 1 else 1
            return
        if my > ALTO_LOGICO - 90:
            SONIDOS.play("click")
            if self.selected_tower:
                if self.btn_upgrade.collidepoint(mx, my):
                    cost = self.selected_tower.upgrade_cost()
                    if self.money >= cost:
                        self.money -= cost
                        self.selected_tower.upgrade()
                return
            for btn in self.tower_buttons:
                if btn["rect"].collidepoint(mx, my):
                    self.tower_choice = btn["tipo"]
                    return
            return
        tower_hit = next((tower for tower in self.towers if tower.rect.collidepoint(mx, my)), None)
        if tower_hit:
            SONIDOS.play("click")
            self.selected_tower = tower_hit
            return
        self.selected_tower = None
        gx, gy = to_grid(mx, my)
        if self.money >= TIPOS_TORRES[self.tower_choice]["costo"]:
            if (gx, gy) not in self.path_cells and not any(to_grid(t.x, t.y) == (gx, gy) for t in self.towers):
                self.towers.append(Tower(*to_pixel(gx, gy), self.tower_choice))
                self.money -= TIPOS_TORRES[self.tower_choice]["costo"]
                SONIDOS.play("build")

    def _draw_tree(self, surf, x, y):
        draw_shadow(surf, x, y + 2, 14)
        pygame.draw.rect(surf, shade(COLORS["tree_trunk"], -22), (x - 5, y - 12, 10, 23), border_radius=2)
        pygame.draw.rect(surf, COLORS["tree_trunk"], (x - 4, y - 13, 7, 22), border_radius=2)
        pygame.draw.line(surf, shade(COLORS["tree_trunk"], 32), (x - 1, y - 11), (x - 1, y + 7), 1)
        pygame.draw.circle(surf, shade(COLORS["tree_leaves"], -22), (x, y - 17), 14)
        pygame.draw.circle(surf, COLORS["tree_leaves"], (x - 5, y - 20), 11)
        pygame.draw.circle(surf, (41, 122, 45), (x - 11, y - 11), 10)
        pygame.draw.circle(surf, (48, 136, 50), (x + 8, y - 11), 11)
        pygame.draw.circle(surf, (74, 166, 68), (x - 4, y - 24), 4)

    def _draw_cactus(self, surf, x, y):
        draw_shadow(surf, x, y + 18, 13)
        dark = shade(COLORS["cactus"], -28)
        light = shade(COLORS["cactus"], 36)
        pygame.draw.rect(surf, dark, (x - 6, y - 21, 12, 42), border_radius=6)
        pygame.draw.rect(surf, COLORS["cactus"], (x - 4, y - 22, 9, 41), border_radius=5)
        pygame.draw.line(surf, light, (x - 1, y - 18), (x - 1, y + 16), 1)
        pygame.draw.rect(surf, dark, (x - 13, y - 10, 9, 6), border_radius=3)
        pygame.draw.rect(surf, COLORS["cactus"], (x - 13, y - 20, 6, 16), border_radius=3)
        pygame.draw.line(surf, light, (x - 10, y - 17), (x - 10, y - 7), 1)
        pygame.draw.rect(surf, dark, (x + 4, y + 5, 10, 6), border_radius=3)
        pygame.draw.rect(surf, COLORS["cactus"], (x + 8, y - 6, 6, 17), border_radius=3)
        pygame.draw.line(surf, light, (x + 11, y - 3), (x + 11, y + 8), 1)
        for sy in range(y - 14, y + 16, 8):
            pygame.draw.circle(surf, (235, 225, 190), (x + 5, sy), 1)

    def _draw_castle(self, surf, cx, cy):
        def block(x, y, w, h, c1, c2):
            pygame.draw.rect(surf, c1, (x - w // 2, y - h, w, h))
            pygame.draw.rect(surf, COLORS["stone_dark"], (x - w // 2, y - h, w, h), 1)
            pygame.draw.rect(surf, c2, (x - w // 2, y - h - 5, w, 5))
            pygame.draw.rect(surf, COLORS["stone_dark"], (x - w // 2, y - h - 5, w, 5), 1)
        off_x = 50
        h_tower = 50
        h_wall = 30
        h_center = 40
        w_tower = 25
        block(cx - off_x, cy - 10 - 30, w_tower, h_tower, COLORS["stone_mid"], COLORS["stone_light"])
        block(cx + off_x, cy - 10 - 30, w_tower, h_tower, COLORS["stone_mid"], COLORS["stone_light"])
        pygame.draw.rect(surf, COLORS["stone_dark"], (cx - off_x + 10, cy - 10 - h_wall, off_x * 2 - 20, h_wall))
        pygame.draw.rect(surf, COLORS["stone_mid"], (cx - off_x + 10, cy - 10 - h_wall - 5, off_x * 2 - 20, 5))
        block(cx, cy - 15, 50, h_center, COLORS["stone_mid"], COLORS["stone_light"])
        pygame.draw.polygon(surf, COLORS["stone_dark"], [(cx - 25, cy - 15 - h_center), (cx + 25, cy - 15 - h_center), (cx, cy - 35 - h_center)])
        pygame.draw.rect(surf, COLORS["wood_door"], (cx - 15, cy + 10, 30, h_wall - 5))
        pygame.draw.line(surf, COLORS["wood_detail"], (cx, cy + 10), (cx, cy + h_wall + 5), 2)
        pygame.draw.rect(surf, (50, 50, 50), (cx - 15, cy + 15, 30, 5))
        pygame.draw.rect(surf, (50, 50, 50), (cx - 15, cy + h_wall - 5, 30, 5))
        for tx in [cx - off_x, cx + off_x]:
            pygame.draw.line(surf, COLORS["wood_detail"], (tx, cy + 10 - h_tower - 10), (tx, cy + 10 - h_tower - 35), 2)
            pygame.draw.polygon(surf, COLORS["banner"], [(tx, cy + 10 - h_tower - 35), (tx + 15, cy + 10 - h_tower - 30), (tx, cy + 10 - h_tower - 25)])


class SkillMenu:
    def __init__(self):
        self.btn_back = pygame.Rect(ANCHO_LOGICO // 2 - 150, ALTO_LOGICO - 70, 300, 50)
        self.titles = {
            "dano": "Poder Global",
            "oro": "Riqueza Global",
            "torres": "Ingeniería",
            "upg_veneno": "Maestría Tóxica",
            "upg_fuego": "Maestría Infernal",
            "upg_arcana": "Maestría Arcana",
        }

    def draw(self):
        VENTANA.fill(COLORS["ui_bg"])
        pygame.draw.rect(VENTANA, COLORS["ui_border"], (20, 20, ANCHO_LOGICO - 40, ALTO_LOGICO - 40), 3)
        title = font_xl.render("ÁRBOL DE HABILIDADES", True, COLORS["ui_border"])
        VENTANA.blit(title, (ANCHO_LOGICO // 2 - title.get_width() // 2, 30))
        gold = font_md.render(f"Oro: {PERFIL_JUGADOR['oro_global']}", True, (255, 215, 0))
        VENTANA.blit(gold, (ANCHO_LOGICO // 2 - gold.get_width() // 2, 65))
        mx, my = pygame.mouse.get_pos()
        rows = ["dano", "oro", "torres", "upg_veneno", "upg_fuego", "upg_arcana"]
        for row_index, key in enumerate(rows):
            y_base = 105 + row_index * 90
            locked = False
            if key == "upg_veneno" and PERFIL_JUGADOR["mejoras"]["torres"] < 1:
                locked = True
            elif key == "upg_fuego" and PERFIL_JUGADOR["mejoras"]["torres"] < 2:
                locked = True
            elif key == "upg_arcana" and PERFIL_JUGADOR["mejoras"]["torres"] < 3:
                locked = True
            color = COLORS["text"] if not locked else (140, 140, 140)
            VENTANA.blit(font_md.render(self.titles[key], True, color), (50, y_base))
            level = PERFIL_JUGADOR["mejoras"][key]
            for col_index, node in enumerate(ARBOLES_MEJORAS[key]):
                x_base = 320 + col_index * 300
                rect = pygame.Rect(x_base, y_base - 10, 220, 60)
                if locked:
                    state = "BLOQUEADO"
                elif col_index < level:
                    state = "COMPRADO"
                elif col_index == level:
                    state = "DISPONIBLE"
                else:
                    state = "BLOQUEADO"
                if col_index < len(ARBOLES_MEJORAS[key]) - 1:
                    line_color = (100, 255, 100) if state == "COMPRADO" else (100, 100, 100)
                    pygame.draw.line(VENTANA, line_color, (rect.right, rect.centery), (x_base + 300, rect.centery), 3)
                can_buy = PERFIL_JUGADOR["oro_global"] >= node["costo"]
                bg_color = (30, 80, 30) if state == "COMPRADO" else COLORS["btn_normal"]
                border_color = (100, 255, 100) if state == "COMPRADO" else COLORS["ui_border"]
                if state == "BLOQUEADO":
                    bg_color = (30, 20, 20)
                    border_color = (80, 80, 80)
                elif state == "DISPONIBLE":
                    if rect.collidepoint(mx, my) and can_buy:
                        bg_color = COLORS["btn_hover"]
                    border_color = (255, 215, 0)
                pygame.draw.rect(VENTANA, bg_color, rect, border_radius=6)
                pygame.draw.rect(VENTANA, border_color, rect, 2, border_radius=6)
                VENTANA.blit(font_md.render(node["nombre"], True, COLORS["text"] if state != "BLOQUEADO" else (160, 160, 160)), (rect.x + 8, rect.y + 5))
                VENTANA.blit(font_ui.render(node["desc"], True, (220, 220, 220) if state != "BLOQUEADO" else (120, 120, 120)), (rect.x + 8, rect.y + 25))
                if state == "COMPRADO":
                    VENTANA.blit(font_md.render("?", True, (100, 255, 100)), (rect.right - 25, rect.centery - 10))
                elif state == "DISPONIBLE":
                    cost_color = (255, 215, 0) if can_buy else (255, 100, 100)
                    VENTANA.blit(font_md.render(f"${node['costo']}", True, cost_color), (rect.x + 8, rect.bottom - 20))
        hover = COLORS["btn_hover"] if self.btn_back.collidepoint(mx, my) else COLORS["btn_normal"]
        pygame.draw.rect(VENTANA, hover, self.btn_back, border_radius=8)
        pygame.draw.rect(VENTANA, COLORS["ui_border"], self.btn_back, 2, border_radius=8)
        back_text = font_md.render("VOLVER AL MENÚ", True, COLORS["text"])
        VENTANA.blit(back_text, (self.btn_back.centerx - back_text.get_width() // 2, self.btn_back.centery - back_text.get_height() // 2))

    def click(self, mx, my):
        SONIDOS.play("click")
        if self.btn_back.collidepoint(mx, my):
            return "volver"
        rows = ["dano", "oro", "torres", "upg_veneno", "upg_fuego", "upg_arcana"]
        for row_index, key in enumerate(rows):
            locked = False
            if key == "upg_veneno" and PERFIL_JUGADOR["mejoras"]["torres"] < 1:
                locked = True
            elif key == "upg_fuego" and PERFIL_JUGADOR["mejoras"]["torres"] < 2:
                locked = True
            elif key == "upg_arcana" and PERFIL_JUGADOR["mejoras"]["torres"] < 3:
                locked = True
            if locked:
                continue
            level = PERFIL_JUGADOR["mejoras"][key]
            if level < len(ARBOLES_MEJORAS[key]):
                node = ARBOLES_MEJORAS[key][level]
                x_base = 320 + level * 300
                rect = pygame.Rect(x_base, 105 + row_index * 90 - 10, 220, 60)
                if rect.collidepoint(mx, my) and PERFIL_JUGADOR["oro_global"] >= node["costo"]:
                    PERFIL_JUGADOR["oro_global"] -= node["costo"]
                    PERFIL_JUGADOR["mejoras"][key] += 1
                    guardar_perfil()
                    SONIDOS.play("buy_upgrade")
        return None


class MenuPrincipal:
    def __init__(self):
        self._load_background_image()
        self.btn_infinite = pygame.Rect(ANCHO_LOGICO // 2 - 150, 150, 300, 50)
        self.btn_campaign = pygame.Rect(ANCHO_LOGICO // 2 - 150, 220, 300, 50)
        self.btn_skills = pygame.Rect(ANCHO_LOGICO // 2 - 150, 290, 300, 50)
        self.btn_exit = pygame.Rect(ANCHO_LOGICO // 2 - 150, 600, 300, 50)
        self.campaign_mode = False
        self.difficulty_mode = False
        self.level_buttons = [
            {"rect": pygame.Rect(ANCHO_LOGICO // 2 - 200, 280 + i * 60, 400, 50), "id": i + 1, "text": f"Nivel {i + 1}: {niveles.nombre_nivel(i + 1)}"}
            for i in range(5)
        ]
        self.btn_diff_easy = pygame.Rect(ANCHO_LOGICO // 2 - 150, 250, 300, 60)
        self.btn_diff_medium = pygame.Rect(ANCHO_LOGICO // 2 - 150, 330, 300, 60)
        self.btn_diff_hard = pygame.Rect(ANCHO_LOGICO // 2 - 150, 410, 300, 60)
        self.btn_back = pygame.Rect(ANCHO_LOGICO // 2 - 150, 600, 300, 50)

    def _load_background_image(self):
        base_dir = getattr(sys, '_MEIPASS', os.path.dirname(os.path.abspath(__file__)))
        menu_image = None
        for name in os.listdir(base_dir):
            if name.startswith("menu."):
                menu_image = os.path.join(base_dir, name)
                break
        self.bg_image = None
        if menu_image:
            try:
                self.bg_image = pygame.image.load(menu_image).convert()
                self.bg_image = pygame.transform.scale(self.bg_image, (ANCHO_LOGICO, ALTO_LOGICO))
            except Exception:
                self.bg_image = None

    def _draw_button(self, rect, text, active=True):
        mx, my = pygame.mouse.get_pos()
        col = COLORS["btn_hover"] if rect.collidepoint(mx, my) and active else COLORS["btn_normal"]
        if not active:
            col = (30, 20, 10)
        pygame.draw.rect(VENTANA, COLORS["ui_border"], (rect.x - 2, rect.y - 2, rect.w + 4, rect.h + 4), border_radius=8)
        pygame.draw.rect(VENTANA, col, rect, border_radius=8)
        text_img = font_lg.render(text, True, COLORS["text"] if active else (120, 120, 120))
        VENTANA.blit(text_img, (rect.centerx - text_img.get_width() // 2, rect.centery - text_img.get_height() // 2))

    def draw(self):
        if self.bg_image:
            VENTANA.blit(self.bg_image, (0, 0))
            fade = pygame.Surface((ANCHO_LOGICO, ALTO_LOGICO), pygame.SRCALPHA)
            fade.fill((0, 0, 0, 100))
            VENTANA.blit(fade, (0, 0))
        else:
            VENTANA.fill(COLORS["ui_bg"])
        pygame.draw.rect(VENTANA, COLORS["ui_border"], (40, 40, ANCHO_LOGICO - 80, ALTO_LOGICO - 80), 3)
        title_shadow = font_xl.render("ROGUE TOWER: GRID EDITION", True, (0, 0, 0))
        VENTANA.blit(title_shadow, (ANCHO_LOGICO // 2 - title_shadow.get_width() // 2 + 2, 52))
        title = font_xl.render("ROGUE TOWER: GRID EDITION", True, COLORS["ui_border"])
        VENTANA.blit(title, (ANCHO_LOGICO // 2 - title.get_width() // 2, 50))
        gold = font_lg.render(f"Oro Global: {PERFIL_JUGADOR['oro_global']}", True, (255, 215, 0))
        VENTANA.blit(gold, (50, 50))
        if self.difficulty_mode:
            label = font_lg.render("SELECCIONA DIFICULTAD", True, COLORS["text"])
            VENTANA.blit(label, (ANCHO_LOGICO // 2 - label.get_width() // 2, 150))
            self._draw_button(self.btn_diff_easy, "FÁCIL")
            self._draw_button(self.btn_diff_medium, "MEDIO")
            self._draw_button(self.btn_diff_hard, "DIFÍCIL")
            self._draw_button(self.btn_back, "VOLVER")
        elif not self.campaign_mode:
            self._draw_button(self.btn_infinite, "MODO INFINITO")
            self._draw_button(self.btn_campaign, "CAMPAÑA")
            self._draw_button(self.btn_skills, "SKILL TREE")
            self._draw_button(self.btn_exit, "SALIR")
        else:
            for button in self.level_buttons:
                unlocked = button["id"] <= PERFIL_JUGADOR["niveles_desbloqueados"]
                self._draw_button(button["rect"], button["text"] if unlocked else "BLOQUEADO", unlocked)
            self._draw_button(self.btn_back, "VOLVER")

    def click(self, mx, my):
        SONIDOS.play("click")
        if self.difficulty_mode:
            if self.btn_diff_easy.collidepoint(mx, my):
                return "inf_facil"
            if self.btn_diff_medium.collidepoint(mx, my):
                return "inf_medio"
            if self.btn_diff_hard.collidepoint(mx, my):
                return "inf_dificil"
            if self.btn_back.collidepoint(mx, my):
                self.difficulty_mode = False
            return None
        if not self.campaign_mode:
            if self.btn_infinite.collidepoint(mx, my):
                self.difficulty_mode = True
            elif self.btn_campaign.collidepoint(mx, my):
                self.campaign_mode = True
            elif self.btn_skills.collidepoint(mx, my):
                return "abrir_mejoras"
            elif self.btn_exit.collidepoint(mx, my):
                sys.exit()
            return None
        if self.btn_back.collidepoint(mx, my):
            self.campaign_mode = False
            return None
        for button in self.level_buttons:
            if button["rect"].collidepoint(mx, my) and button["id"] <= PERFIL_JUGADOR["niveles_desbloqueados"]:
                return f"lvl_{button['id']}"
        return None


def create_predefined_paths():
    def connect(a, b):
        return PathBuilder.connect_grid(a, b)
    final_pt = (GRID_W - 2, GRID_H // 2)
    mid_pt = (GRID_W // 2 + 5, GRID_H // 2)
    ruta1 = []
    for p1, p2 in zip([(0, 4), (10, 4), (15, 8), mid_pt], [(10, 4), (15, 8), mid_pt, final_pt]):
        tramo = connect(p1, p2)
        ruta1.extend(tramo[:-1])
    ruta1.append(final_pt)
    ruta2 = []
    for p1, p2 in zip([(0, GRID_H // 2), (10, GRID_H // 2), mid_pt], [(10, GRID_H // 2), mid_pt, final_pt]):
        tramo = connect(p1, p2)
        ruta2.extend(tramo[:-1])
    ruta2.append(final_pt)
    ruta3 = []
    for p1, p2 in zip([(0, GRID_H - 5), (10, GRID_H - 5), (15, GRID_H - 8), mid_pt], [(10, GRID_H - 5), (15, GRID_H - 8), mid_pt, final_pt]):
        tramo = connect(p1, p2)
        ruta3.extend(tramo[:-1])
    ruta3.append(final_pt)
    return ruta1, ruta2, ruta3

RUTA_1, RUTA_2, RUTA_3 = create_predefined_paths()


def main():
    reloj = pygame.time.Clock()
    estado = "MENU"
    menu = MenuPrincipal()
    skills = SkillMenu()
    partida = None
    # Tecla de volver: ESC en PC y botón "atrás" en Android
    teclas_volver = {pygame.K_ESCAPE, getattr(pygame, "K_AC_BACK", pygame.K_ESCAPE)}
    while True:
        reloj.tick(60)
        for evento in pygame.event.get():
            if evento.type == pygame.QUIT:
                guardar_perfil()
                sys.exit()
            if evento.type == pygame.KEYDOWN and evento.key in teclas_volver:
                if estado == "JUEGO":
                    if partida.state == "JUGANDO":
                        PERFIL_JUGADOR["oro_global"] += partida.gold_earned
                        guardar_perfil()
                    estado = "MENU"
                    partida = None
                elif estado == "MEJORAS":
                    estado = "MENU"
                else:
                    guardar_perfil()
                    sys.exit()
            # Clic de ratón. En móvil, SDL convierte cada toque en un clic (ya escalado
            # por SCALED), así que NO se procesa también FINGERDOWN: contaría doble.
            if evento.type == pygame.MOUSEBUTTONDOWN and evento.button == 1:
                mx, my = evento.pos
                if estado == "MENU":
                    resultado = menu.click(mx, my)
                    if resultado == "abrir_mejoras":
                        estado = "MEJORAS"
                    elif resultado and resultado.startswith("inf_"):
                        dificultad = resultado.split("_")[1]
                        partida = GameSession("infinito", dificultad_infinita=dificultad)
                        estado = "JUEGO"
                        menu.difficulty_mode = False
                    elif resultado and resultado.startswith("lvl_"):
                        nivel = int(resultado.split("_")[1])
                        partida = GameSession("campana", max_waves=niveles.oleadas_nivel(nivel), nivel=nivel)
                        estado = "JUEGO"
                elif estado == "MEJORAS":
                    if skills.click(mx, my) == "volver":
                        estado = "MENU"
                elif estado == "JUEGO":
                    if partida.click(mx, my) == "salir":
                        estado = "MENU"
                        partida = None
        if estado == "MENU":
            menu.draw()
        elif estado == "MEJORAS":
            skills.draw()
        elif estado == "JUEGO":
            partida.update()
            partida.draw()
        pygame.display.flip()


if __name__ == "__main__":
    main()
# fin
