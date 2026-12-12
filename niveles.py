"""Mapas y oleadas de los niveles 1 a 4 de la campaña.

Compartido por juego.py (2D) y juego3d.py (3D). Las coordenadas están en la
rejilla original de 40x22 celdas; la versión 3D las escala x3.
El nivel 5 (desierto) sigue definido en cada juego.

Cada nivel tiene:
- nombre: texto del menú de campaña.
- caminos: lista de rutas; cada ruta es una lista de puntos clave que se unen
  con tramos rectos (primero en horizontal y luego en vertical). Todas las
  rutas terminan en el castillo, que es el último punto de la primera ruta.
- oleadas: número de oleadas para ganar el nivel.
- enemigos_x: multiplicador del número de enemigos por oleada.
- adelanto: oleadas que se adelantan (o retrasan, si es negativo) los
  enemigos duros. El jefe sigue saliendo cada 5 oleadas.
- oro_inicial: oro al empezar.
- paleta: colores (suelo claro, suelo oscuro, camino) para variar el bosque.
"""

NIVELES = {
    # Un solo camino largo en S: nivel de aprendizaje.
    1: {
        "nombre": "Claro del Bosque",
        "caminos": [
            [(0, 11), (9, 11), (9, 4), (21, 4), (21, 17), (31, 17), (31, 11), (38, 11)],
        ],
        "oleadas": 10,
        "enemigos_x": 0.9,
        "adelanto": -2,
        "oro_inicial": 450,
        "paleta": ((70, 175, 75), (55, 148, 62), (204, 186, 132)),
    },
    # Serpiente de tres pasadas: camino muy largo, pero con muchos huecos
    # entre pasadas donde una torre cubre dos tramos a la vez.
    2: {
        "nombre": "Sendero Serpiente",
        "caminos": [
            [(0, 3), (33, 3), (33, 9), (6, 9), (6, 15), (38, 15)],
        ],
        "oleadas": 15,
        "enemigos_x": 1.0,
        "adelanto": 0,
        "oro_inicial": 450,
        "paleta": ((52, 150, 80), (40, 124, 66), (176, 160, 118)),
    },
    # Dos entradas (arriba y abajo) que se juntan en el centro.
    # Nota: las filas 19-21 quedan tapadas por la barra de torres en 2D.
    3: {
        "nombre": "Encrucijada Otoñal",
        "caminos": [
            [(0, 2), (10, 2), (10, 7), (20, 7), (20, 11), (30, 11), (30, 5), (38, 5)],
            [(0, 17), (10, 17), (10, 14), (20, 14), (20, 11), (30, 11), (30, 5), (38, 5)],
        ],
        "oleadas": 20,
        "enemigos_x": 1.1,
        "adelanto": 1,
        "oro_inicial": 500,
        "paleta": ((178, 128, 56), (156, 106, 44), (206, 182, 136)),
    },
    # Tres entradas que confluyen cerca del castillo: el tramo común es corto.
    4: {
        "nombre": "Corazón Sombrío",
        "caminos": [
            [(0, 3), (18, 3), (18, 8), (30, 8), (30, 11), (38, 11)],
            [(0, 16), (18, 16), (18, 14), (30, 14), (30, 11), (38, 11)],
            [(0, 11), (30, 11), (38, 11)],
        ],
        "oleadas": 20,
        "enemigos_x": 1.2,
        "adelanto": 3,
        "oro_inicial": 550,
        "paleta": ((40, 110, 58), (30, 90, 48), (150, 136, 104)),
    },
}

NOMBRE_DESIERTO = "DESIERTO (Final)"
OLEADAS_DESIERTO = 20


def nombre_nivel(nivel):
    if nivel in NIVELES:
        return NIVELES[nivel]["nombre"]
    return NOMBRE_DESIERTO


def oleadas_nivel(nivel):
    return NIVELES[nivel]["oleadas"] if nivel in NIVELES else OLEADAS_DESIERTO


def construir_caminos(nivel, connect, escala=1):
    """Devuelve las rutas del nivel como listas de celdas (gx, gy).

    connect(a, b) debe devolver las celdas entre a y b, ambos incluidos.
    """
    rutas = []
    for kps in NIVELES[nivel]["caminos"]:
        kps = [(x * escala, y * escala) for x, y in kps]
        ruta = []
        for a, b in zip(kps[:-1], kps[1:]):
            ruta.extend(connect(a, b)[:-1])
        ruta.append(kps[-1])
        rutas.append(ruta)
    return rutas
