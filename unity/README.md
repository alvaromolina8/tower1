# Rogue Tower 3D en Unity

Versión en Unity (C#) del tower defense de `juego3d.py`. Tiene la misma jugabilidad y los mismos
datos que la versión Python: 6 torres de combate y 4 de recursos, maná, los 17 enemigos con jefes,
oleadas, el árbol de habilidades, la campaña de 5 niveles y el modo infinito con 3 dificultades.

Todo se genera por código (mapa, modelos, sonidos, menús), así que no hay escenas ni prefabs que montar:
al pulsar Play el juego arranca solo.

## Abrirlo por primera vez (Windows, todo en el disco D)

1. **Unity Hub**: descárgalo de <https://unity.com/download> e instálalo en `D:\Unity\Hub`
   (el instalador deja elegir la carpeta).
2. En Unity Hub, antes de instalar nada: **Preferences > Installs** y pon
   **Installs location** = `D:\Unity\Editors` y **Downloads location** = `D:\Unity\Downloads`.
3. **Installs > Install Editor** y elige **Unity 6.7 LTS** (vale cualquier Unity 6). Basta con el módulo
   *Windows Build Support (Mono)*, que ya viene por defecto.
4. **Projects > Add > Add project from disk** y elige la carpeta `D:\proyectos\tower1\unity`.
   Si Hub pregunta por la versión, elige la que instalaste.
5. Al abrirse, el proyecto se configura solo (tarda unos minutos la primera vez):
   instala URP, crea la escena `Assets/RogueTower/Escenas/Juego.unity` y los materiales.
   En la consola sale *"[Rogue Tower] Proyecto listo"*.
6. Pulsa **Play** (▶). Si en algún momento algo no se ve bien, usa el menú
   **Rogue Tower > Configurar proyecto** y vuelve a pulsar Play.

Para que Unity no llene el disco C con su caché de paquetes, crea antes de abrir el proyecto
la variable de entorno de usuario `UPM_CACHE_ROOT` = `D:\Unity\Cache\upm`
(Inicio > "variables de entorno" > Variables de usuario > Nueva) y reinicia Unity Hub.

## Crear el .exe

**File > Build Profiles** (o *Build Settings*), plataforma **Windows**, y **Build**. Elige una carpeta
en D, por ejemplo `D:\proyectos\RogueTowerBuild`. La escena `Juego` ya está en la lista.

## Controles

WASD o flechas mueven la cámara (Shift más rápido), clic derecho la rota e inclina, la rueda hace zoom
(Q/E también rotan, R/F zoom). ESPACIO pausa. ESC abre el menú de pausa (continuar, opciones,
reiniciar, volver al menú o salir); si tienes una torre elegida o seleccionada, ESC primero la suelta.

En **Opciones** (desde el menú principal o el de pausa) se ajustan el volumen general y el de efectos,
la calidad gráfica, la pantalla completa y si se ve la ayuda de controles. Se guardan solas.

## Guardado

Usa el **mismo archivo** que la versión Python (`%APPDATA%\RogueTower\partida_3d.json`), así que el oro
global, los niveles desbloqueados y el árbol de habilidades se comparten entre las dos versiones.

## Archivos

| Archivo | Qué es | En Python |
|---------|--------|-----------|
| `Scripts/Datos.cs` | Torres, enemigos, árbol de mejoras y fórmulas | `nucleo.py` + datos de `juego3d.py` |
| `Scripts/Caminos.cs` | Niveles de campaña y generador de caminos | `niveles.py` + `PathBuilder` |
| `Scripts/Perfil.cs` | Progreso del jugador (JSON) | `guardado.py` |
| `Scripts/Partida.cs` | Oleadas, economía y colocación de torres | `GameSession` |
| `Scripts/Interfaz/HudPartida.cs` | HUD de la partida, pantalla de fin y menú de pausa (ESC) | `GameUI` |
| `Scripts/Interfaz/Opciones.cs` | Opciones (volumen, calidad, pantalla completa) y su ventana | — |
| `Scripts/Mapa.cs` | Alturas, terreno, decoración, castillo y portales | `_build_map` y ayudantes |
| `Scripts/Torre.cs` | Torres: disparo, producción, mejoras y modelos | `Tower` |
| `Scripts/Enemigo.cs` | Enemigos: movimiento, estados, curación y modelos | `Enemy` |
| `Scripts/ModeloEnemigo.cs` | Modelos 3D animados de los enemigos (andar, golpe, muerte) y qué modelo usa cada uno | — |
| `Scripts/Proyectil.cs` | Proyectiles y efectos al impactar | `Projectile` |
| `Scripts/Efectos.cs` | Textos flotantes y partículas | `FloatingText3D`, `add_burst` |
| `Scripts/Entorno/MapaEntorno.cs` | Suelo, desniveles, decoración, playa, agua, islotes y nubes | `_build_map` y ayudantes |
| `Scripts/Entorno/TexturasEntorno.cs` | Texturas generadas: suelo con el camino, roca, arena y agua | — |
| `Scripts/Entorno/ModelosEntorno.cs` | Carga los modelos KayKit del escenario (con respaldo por código) | — |
| `Scripts/Entorno/Ambiente.cs` | Sol, niebla, cielo y post-procesado de cada bioma | `visual3d.py` |
| `Art/Entorno/` | Modelos KayKit (CC0) del escenario; créditos en `CREDITOS.md` | — |
| `Scripts/CamaraRTS.cs` | Cámara libre | `CamaraRTS` |
| `Scripts/Juego.cs` | Arranque, menús, árbol de habilidades y luz | `MenuPrincipal`, `SkillMenu`, `visual3d.py` |
| `Scripts/UI.cs` | Estilo y piezas de la interfaz (uGUI) por código: paneles, botones animados, deslizadores, diálogos | — |
| `Scripts/Graficos.cs` | Mallas procedurales y materiales | modelos de Ursina |
| `Scripts/Sonidos.cs` | Sonidos sintetizados | `SoundManager` |
| `Scripts/Entrada.cs` | Teclado y ratón (Input System nuevo o clásico) | — |
| `Editor/ConfiguracionInicial.cs` | Configura URP, escena y materiales al abrir | — |
| `Art/Enemigos/` | FBX de los enemigos (Quaternius y KayKit, CC0), sus créditos y ajustes de importación | — |
| `../Herramientas/preparar_enemigos.py` | Script de Blender que genera esos FBX desde los packs originales | — |
| `Editor/ConfiguracionEntorno.cs` | Cielo, agua transparente, sombras y SSAO de URP; importación de `Art/Entorno` | — |

## Cambios respecto a la versión Python

Mejoras que no cambian la jugabilidad:

- Sombras reales del sol (URP) y luces de color en antorchas, portales y torres Infernal y Arcana.
- Los enemigos giran suavemente en las curvas en vez de dar un salto.
- Los sonidos no "chirrían" en los barridos de frecuencia, no se saturan cuando disparan muchas
  torres a la vez y varían un poco de tono.
- El anillo de alcance de las torres tiene un borde marcado y el panel de la torre seleccionada muestra el daño.
- El HUD muestra la oleada actual sobre el total en la campaña ("Oleada 3/10").

## Escenario

- El suelo es una sola malla con una textura generada al empezar la partida: el camino va pintado con bordes
  suaves y piedrecitas, la hierba tiene manchas y briznas, y al pie de cada desnivel hay una sombra de contacto.
  Los desniveles son paredes de roca con estratos y un borde de hierba.
- Árboles, tocones, rocas, nubes, nenúfares e islotes con montañas son modelos de
  [KayKit Medieval Hexagon Pack](https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0) (CC0).
  Si faltan, se usan los modelos hechos por código de antes.
- Cada nivel tiene su ambiente: *Claro del Bosque* (mañana luminosa), *Sendero Serpiente* y modo infinito
  (día), *Encrucijada Otoñal* (tarde dorada, árboles naranjas), *Corazón Sombrío* (anochecer con niebla) y
  el desierto (sol alto, rocas de arenisca).
- Con URP hay cielo procedural, agua transparente animada con espuma en la orilla, bloom, ajuste de color,
  viñeta y oclusión ambiental (SSAO). Si algo de eso no aparece, usa el menú
  **Rogue Tower > Configurar entorno (cielo, agua, SSAO)**.

## Torres y castillo

Las 10 torres y el castillo usan modelos del pack **KayKit Medieval Hexagon** (CC0, el mismo estilo que el
escenario) combinados con piezas propias: cañón con cureña, arquero, cristales de hielo, caldero de veneno,
brasero con llamas y orbes de maná. Están en `Art/Torres/Resources/ArteTorres/` (un `.bytes` por modelo y
`paleta.png`); los genera `unity/Blender/arte_torres.py` con Blender (ver `Art/Torres/CREDITOS.md`).

- La parte de arriba de las torres de combate gira hacia el enemigo; el cañón retrocede y echa chispas al disparar.
- Banderas que ondean, llamas que parpadean, cristales y orbes que giran y flotan, burbujas en el caldero.
- Al mejorar, a nivel 2 y 3 aparecen adornos nuevos (escudos, banderas, barriles, cristales, aros dorados).
- El castillo tiene muralla hexagonal con torres y la puerta con antorchas mirando al oeste.

Si faltan esos archivos, el juego vuelve a los modelos generados por código de antes.
