# Herramientas

## preparar_enemigos.py

Convierte los modelos originales (glTF/GLB/FBX) a los FBX que usa el juego en
`Assets/RogueTower/Art/Enemigos/Resources/Enemigos/`: deja solo 4 animaciones (idle, andar, golpe, muerte),
los escala a 1 m, pies en el suelo, mirando hacia +Z en Unity, con las texturas incrustadas.

Con Blender instalado:

    blender -b -P preparar_enemigos.py -- D:\ruta\a\originales

O sin abrir Blender (`pip install bpy`, necesita Python 3.13):

    set ENEMIGOS_ORIGEN=D:\ruta\a\originales
    python preparar_enemigos.py

La carpeta de originales tiene esta estructura (los nombres de archivo vienen de los packs):

    quaternius_ultimate_monsters/   <- zip "Ultimate Monsters Bundle-glb" de poly.pizza
    quaternius_animals/Wolf.glb     <- Ultimate Animated Animal Pack
    kaykit_skeletons/Skeleton_Mage.glb

Para cambiar qué modelo usa un enemigo: añade el modelo a `MODELOS` en el script, genera el FBX
y pon su nombre en `ModeloEnemigo.Tabla` (`Assets/RogueTower/Scripts/ModeloEnemigo.cs`).
`ENEMIGOS_SOLO=orco,lobo` regenera solo esos.
