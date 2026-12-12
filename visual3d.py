# -*- coding: utf-8 -*-
"""
Aspecto visual de la versión 3D (solo juego3d.py, PC).

- SHADER_MUNDO: iluminación propia, más rica que la de serie de Ursina y que
  funciona también en GPUs/drivers modestos (GLSL 1.40, sin mapas de sombras):
    * luz de cielo/suelo (hemisférica) + sol con luz envolvente suave
    * brillo especular leve y luz de contorno (silueta)
    * sombreado facetado automático en modelos sin normales (conos, cilindros,
      mallas combinadas), que da el estilo "low-poly"
    * niebla por distancia del color del cielo
    * "emisivo": las piezas con unlit=True brillan con su color (orbes, llamas, ojos...)
- activar(): engancha unlit=True al modo emisivo del shader.
"""
from ursina import Entity, Vec2, Vec3, color
from ursina.shader import Shader

_VERTEX = """
#version 140
uniform mat4 p3d_ModelViewProjectionMatrix;
uniform mat4 p3d_ModelMatrix;
uniform vec2 texture_scale;
uniform vec2 texture_offset;

in vec4 p3d_Vertex;
in vec3 p3d_Normal;
in vec4 p3d_Color;
in vec2 p3d_MultiTexCoord0;

out vec2 uv;
out vec4 vcol;
out vec3 wpos;
out vec3 wnorm;

void main() {
    gl_Position = p3d_ModelViewProjectionMatrix * p3d_Vertex;
    wpos = (p3d_ModelMatrix * p3d_Vertex).xyz;
    // Matriz normal (inversa traspuesta) para que las escalas no uniformes no deformen la luz
    wnorm = transpose(inverse(mat3(p3d_ModelMatrix))) * p3d_Normal;
    uv = p3d_MultiTexCoord0 * texture_scale + texture_offset;
    vcol = p3d_Color;
}
"""

_FRAGMENT = """
#version 140
uniform sampler2D p3d_Texture0;
uniform vec4 p3d_ColorScale;
uniform vec3 camera_world_position;
uniform vec3 sol_dir;
uniform vec4 sol_color;
uniform vec4 cielo_color;
uniform vec4 suelo_color;
uniform vec4 niebla_color;
uniform float niebla_ini;
uniform float niebla_fin;
uniform float emisivo;

in vec2 uv;
in vec4 vcol;
in vec3 wpos;
in vec3 wnorm;
out vec4 frag;

void main() {
    vec4 base = texture(p3d_Texture0, uv) * p3d_ColorScale * vcol;
    if (base.a < 0.02) discard;
    vec3 V = normalize(camera_world_position - wpos);

    vec3 N;
    if (dot(wnorm, wnorm) > 0.0001) {
        N = normalize(wnorm);
    } else {
        // Modelo sin normales: normal plana de la cara (aspecto facetado low-poly)
        N = normalize(cross(dFdx(wpos), dFdy(wpos)));
        if (dot(N, V) < 0.0) N = -N;
    }

    vec3 L = normalize(sol_dir);
    float ndl = dot(N, L);
    float dif = clamp(ndl * 0.75 + 0.25, 0.0, 1.0);          // luz envolvente suave
    dif = dif * dif * (3.0 - 2.0 * dif);                       // contraste tipo "toon" suave
    vec3 amb = mix(suelo_color.rgb, cielo_color.rgb, N.y * 0.5 + 0.5);
    vec3 H = normalize(L + V);
    float spec = pow(max(dot(N, H), 0.0), 28.0) * 0.18 * step(0.0, ndl);
    float rim = pow(1.0 - clamp(dot(N, V), 0.0, 1.0), 3.0) * 0.35;

    vec3 luz = base.rgb * (amb + sol_color.rgb * dif) + spec * sol_color.rgb + rim * cielo_color.rgb * 0.5;
    vec3 col = mix(luz, base.rgb * 1.08, emisivo);

    float d = length(camera_world_position - wpos);
    float f = clamp((d - niebla_ini) / max(niebla_fin - niebla_ini, 0.001), 0.0, 1.0);
    f = f * f * (1.0 - 0.6 * emisivo);
    col = mix(col, niebla_color.rgb, f);
    frag = vec4(col, base.a);
}
"""

SHADER_MUNDO = Shader(
    name="shader_mundo_torretas", language=Shader.GLSL, vertex=_VERTEX, fragment=_FRAGMENT,
    # La luz y la niebla se añaden con ambiente(). La posición de la cámara se fija cada
    # frame solo en las raíces (actualizar_camara) y todas las piezas la heredan.
    default_input={"texture_scale": Vec2(1, 1), "texture_offset": Vec2(0, 0), "emisivo": 0.0},
)

AMBIENTE_BOSQUE = {
    "sol_dir": Vec3(-0.45, 0.8, -0.4),
    "sol_color": color.Color(0.74, 0.69, 0.60, 1),
    "cielo_color": color.Color(0.36, 0.41, 0.50, 1),
    "suelo_color": color.Color(0.22, 0.19, 0.16, 1),
    "niebla_color": color.Color(0.62, 0.76, 0.92, 1),
    "niebla_ini": 55.0,
    "niebla_fin": 190.0,
}
AMBIENTE_DESIERTO = dict(AMBIENTE_BOSQUE, **{
    "sol_color": color.Color(0.80, 0.71, 0.58, 1),
    "cielo_color": color.Color(0.40, 0.40, 0.44, 1),
    "suelo_color": color.Color(0.30, 0.24, 0.17, 1),
    "niebla_color": color.Color(0.90, 0.83, 0.70, 1),
})


def activar():
    """Prepara el shader: ambiente por defecto y unlit=True -> modo emisivo."""
    ambiente(AMBIENTE_BOSQUE)
    actualizar_camara()
    if getattr(Entity, "_emisivo_enganchado", False):
        return
    # Ursina convierte los *_setter en propiedades al crear la clase: hay que reemplazar la propiedad
    prop = Entity.unlit

    def unlit_setter(self, value):
        prop.fset(self, value)
        if getattr(self, "_shader", None) is SHADER_MUNDO:
            self.set_shader_input("emisivo", 1.0 if value else 0.0)

    Entity.unlit = property(prop.fget, unlit_setter)

    # La interfaz (hijos de camera.ui) no debe recibir luz ni niebla del mundo 3D
    prop_shader = Entity.shader

    def shader_setter(self, value):
        if value is SHADER_MUNDO:
            from ursina import camera
            ui = getattr(camera, "ui", None)
            if ui is not None and (self.parent is ui or self.has_ancestor(ui)):
                from ursina.shaders import unlit_shader
                value = unlit_shader
        prop_shader.fset(self, value)

    Entity.shader = property(prop_shader.fget, shader_setter)
    Entity._emisivo_enganchado = True


def _raices():
    """Raíces de la escena 3D y de la interfaz (las piezas de la UI también usan este shader)."""
    from ursina import camera, scene
    raices = [scene]
    try:
        raices.append(camera.ui.getTop())
    except Exception:
        pass
    return raices


def ambiente(valores):
    """Fija luz y niebla para todo el mundo 3D (piezas nuevas y existentes)."""
    SHADER_MUNDO.default_input.update(valores)
    for raiz in _raices():
        for nombre, valor in valores.items():
            raiz.setShaderInput(nombre, valor)


def actualizar_camara():
    """Llamar cada frame: posición de la cámara para la niebla y los brillos."""
    from ursina import camera
    pos = camera.world_position
    for raiz in _raices():
        raiz.setShaderInput("camera_world_position", pos)
