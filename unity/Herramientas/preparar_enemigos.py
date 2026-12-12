"""Convierte modelos de enemigos (glTF/GLB/FBX de Quaternius, KayKit...) al formato que usa el juego.

Para cada modelo:
  - deja solo el esqueleto y sus mallas (y, si se pide, un arma pegada a un hueso),
  - lo escala a 1 m de alto, con los pies en el suelo y mirando hacia -Y de Blender (+Z en Unity),
  - se queda solo con 4 animaciones y les pone nombre fijo: idle, andar, golpe, muerte,
  - lo exporta a FBX (texturas incrustadas) en Assets/RogueTower/Art/Enemigos/Resources/Enemigos/.

Uso (Blender 4.2+ o el módulo bpy de pip):
    blender -b -P preparar_enemigos.py -- <carpeta_origen>
    ENEMIGOS_ORIGEN=<carpeta_origen> python preparar_enemigos.py      # con `pip install bpy`

<carpeta_origen> contiene los archivos con las rutas relativas de la tabla MODELOS.
Si falta alguno, se salta y el juego usa el modelo hecho por código para ese enemigo.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

AQUI = os.path.dirname(os.path.abspath(__file__))
DESTINO = os.path.join(AQUI, "..", "Assets", "RogueTower", "Art", "Enemigos", "Resources", "Enemigos")

KK = "kaykit_skeletons/"
# nombre -> (archivo, {clip_final: [acciones candidatas]}, arma opcional (archivo, hueso))
HUMANO_KK = {"idle": ["Idle"], "andar": ["Walking_A", "Walking_B", "Running_A"], "golpe": ["Hit_A", "Hit_B"],
             "muerte": ["Death_A", "Death_B"]}
MONSTRUO_Q = {"idle": ["Idle"], "andar": ["Walk", "Run"], "golpe": ["HitReact", "HitRecieve"], "muerte": ["Death"]}
VOLADOR_Q = {"idle": ["Flying_Idle"], "andar": ["Fast_Flying", "Flying_Idle"], "golpe": ["HitReact"], "muerte": ["Death"]}
UM = "quaternius_ultimate_monsters/"   # zip "Ultimate Monsters Bundle-glb" de poly.pizza (Quaternius, CC0)
MODELOS = {
    "orco":           (UM + "Orc.glb", MONSTRUO_Q, None),
    "duende":         (UM + "Blue Demon.glb", MONSTRUO_Q, None),
    "yeti":           (UM + "Yeti-ceRHrn8HHE.glb", MONSTRUO_Q, None),
    "demonio":        (UM + "Demon.glb", VOLADOR_Q, None),
    "tribal":         (UM + "Tribal.glb", VOLADOR_Q, None),
    "dragon":         (UM + "Dragon.glb", VOLADOR_Q, None),
    "fantasma":       (UM + "Ghost Skull.glb", VOLADOR_Q, None),
    "rey":            (UM + "Goleling Evolved.glb", VOLADOR_Q, None),
    "golem":          (UM + "Goleling.glb", VOLADOR_Q, None),
    "lobo":           ("quaternius_animals/Wolf.glb",
                       {"idle": ["Idle"], "andar": ["Gallop", "Walk"], "golpe": ["Idle_HitReact_Left"], "muerte": ["Death"]}, None),
    "esqueleto_mago": (KK + "Skeleton_Mage.glb", HUMANO_KK, None),
}


def importar(ruta):
    antes = set(bpy.data.objects)
    if ruta.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=ruta)
    else:
        bpy.ops.import_scene.gltf(filepath=ruta)
    return [o for o in bpy.data.objects if o not in antes]


def limpiar():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)


def descendientes(o):
    r = [o]
    for c in o.children:
        r += descendientes(c)
    return r


def accion_de(nombre_buscado):
    for a in bpy.data.actions:
        corto = a.name.split("|")[-1]
        if corto == nombre_buscado:
            return a
    return None


def procesar(nombre, origen, archivo, clips, arma):
    limpiar()
    ruta = os.path.join(origen, archivo)
    if not os.path.exists(ruta):
        print(f"[saltado] {nombre}: no existe {ruta}")
        return False
    nuevos = importar(ruta)
    arm = next(o for o in nuevos if o.type == "ARMATURE")
    # Quita padres vacíos (RootNode) conservando la transformación
    if arm.parent is not None:
        mw = arm.matrix_world.copy()
        arm.parent = None
        arm.matrix_world = mw
    quedan = set(descendientes(arm))
    if arma:
        piezas = importar(os.path.join(origen, arma[0]))
        hueso = arma[1]
        for p in piezas:
            if p.type != "MESH":
                continue
            p.parent = arm
            p.parent_type = "BONE"
            p.parent_bone = hueso
            p.matrix_parent_inverse = Matrix.Identity(4)
            # El arma de KayKit está modelada en el origen: hay que llevarla al hueso (Y del hueso a lo largo)
            p.location = (0, -arm.data.bones[hueso].length, 0)
            p.rotation_euler = (0, 0, 0)
            # El arma usa la misma textura que el personaje: se reutiliza su material
            for slot in p.material_slots:
                if slot.material is None:
                    continue
                base = bpy.data.materials.get(slot.material.name.split(".")[0])
                if base is not None:
                    slot.material = base
            quedan.add(p)
    for o in list(bpy.data.objects):
        if o not in quedan or o.type not in ("ARMATURE", "MESH"):
            bpy.data.objects.remove(o, do_unlink=True)

    # Acciones: solo las 4 que usa el juego, con nombre fijo
    elegidas = {}
    for final, candidatas in clips.items():
        for c in candidatas:
            a = accion_de(c)
            if a is not None:
                elegidas[final] = a
                break
    for a in list(bpy.data.actions):
        if a not in elegidas.values():
            bpy.data.actions.remove(a)
    for final, a in elegidas.items():
        a.name = final
        a.use_fake_user = True

    # Pose de reposo para medir
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = elegidas.get("idle")
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    # Orientación: la cabeza (o el hueso más adelantado) debe quedar hacia -Y
    huesos = {b.name.lower(): b for b in arm.pose.bones}
    cab = next((huesos[k] for k in huesos if k == "head"), None)
    cuerpo = next((huesos[k] for k in huesos if k in ("hips", "body", "torso")), None)
    if cab is not None and cuerpo is not None and nombre == "lobo":
        d = (arm.matrix_world @ cab.head) - (arm.matrix_world @ cuerpo.head)
        ang = math.atan2(d.x, -d.y)  # cuánto hay que girar para que mire a -Y
        arm.matrix_world = Matrix.Rotation(-ang, 4, "Z") @ arm.matrix_world
        bpy.context.view_layer.update()

    # Medir la caja de las mallas (pose idle) y normalizar: 1 m de alto, pies en z=0, centrado en XY
    pts = []
    deps = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        pts += [ev.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    alto = mx.z - mn.z
    esc = 1.0 / alto
    centro = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    arm.matrix_world = Matrix.Scale(esc, 4) @ Matrix.Translation(-centro) @ arm.matrix_world
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # Las acciones guardan posiciones del hueso raíz en unidades antiguas: se escalan también
    for a in elegidas.values():
        for fc in _fcurves(a):
            if fc.data_path.endswith("location"):
                for k in fc.keyframe_points:
                    k.co.y *= esc
                    k.handle_left.y *= esc
                    k.handle_right.y *= esc

    # Texturas: las del glTF vienen dentro del archivo; se guardan en disco para poder incrustarlas en el FBX
    tmp = os.path.join(DESTINO, "..", "..", "_tmp_texturas")
    os.makedirs(tmp, exist_ok=True)
    for img in bpy.data.images:
        if img.size[0] == 0:
            continue
        ruta_img = os.path.join(tmp, bpy.path.clean_name(img.name) + ".png")
        img.filepath_raw = ruta_img
        img.file_format = "PNG"
        img.save()

    os.makedirs(DESTINO, exist_ok=True)
    salida = os.path.join(DESTINO, nombre + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=salida, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.5, path_mode="COPY", embed_textures=True,
        mesh_smooth_type="FACE")
    print(f"[ok] {nombre}: {salida} ({os.path.getsize(salida) // 1024} KB) clips={sorted(elegidas)} alto_original={alto:.2f}")
    for f in os.listdir(tmp):
        os.remove(os.path.join(tmp, f))
    os.rmdir(tmp)
    return True


def _fcurves(accion):
    # Blender 4.4+ guarda las curvas en capas/tiras/canales; antes, en accion.fcurves
    if hasattr(accion, "layers") and len(accion.layers):
        for capa in accion.layers:
            for tira in capa.strips:
                for bolsa in tira.channelbags:
                    yield from bolsa.fcurves
    elif hasattr(accion, "fcurves"):
        yield from accion.fcurves


def main():
    origen = os.environ.get("ENEMIGOS_ORIGEN")
    if "--" in sys.argv:
        resto = sys.argv[sys.argv.index("--") + 1:]
        if resto:
            origen = resto[0]
    if not origen:
        print(__doc__)
        return
    solo = os.environ.get("ENEMIGOS_SOLO")
    for nombre, (archivo, clips, arma) in MODELOS.items():
        if solo and nombre not in solo.split(","):
            continue
        procesar(nombre, origen, archivo, clips, arma)


if __name__ == "__main__":
    main()
