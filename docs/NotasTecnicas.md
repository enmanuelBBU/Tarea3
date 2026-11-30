# Boca del Valle — notas técnicas (base para el informe)

## Historia
Una mañana apareció un agujero hambriento en medio del valle. **Tomás, el recolector**, vive en una casa junto a él y debe alimentarlo cada día: si al dormir no puede pagar la cuota de monedas, el agujero despierta furioso y se traga el valle entero.

## Modos
| Modo | Días | Duración del día | Cuotas | Fin |
|---|---|---|---|---|
| Demo | 3 | 1:00 a 2:30 (mejora) | 5 / 15 / 35 | **Victoria** al pagar el día 3 |
| Normal | infinito | 1:00 a 3:30 (mejora) | 5 / 15 / 40 / 80 / 150 y luego ×1,5 por día (día 8: 506, día 10: 1139) | Solo derrota; se guarda el récord |

Derrota: al dormir, si las monedas no alcanzan la cuota del día.

## Mecánica
- La **fruta** (baya 1, manzana 3, calabaza 8; dorada ×5) cae al agujero y este **escupe una moneda física** que hay que recoger. El color de la moneda depende de su valor: bronce (1–2), plata (3–7), oro (8–24) y gema morada (25 o más). La de fruta dorada además brilla con destellos.
- Cada zona tiene 6 arbustos de fruta.
- **Reaparición de objetos** (`ObjectRespawner.cs`): cada mañana vuelve a aparecer la mitad de lo que el agujero se comió (mínimo 6), en su lugar original si está libre. Así los puntos no se acaban y nunca se queda trabado sin poder pagar *Romper muro*.
- **Reloj** en el HUD: la aguja sale de las 12, da una vuelta completa y vuelve a las 12 al terminar el día; al lado se muestra el tiempo que queda.
- Al dormir, la aspiradora se vacía: lo guardado queda frente a la puerta de la casa.
- La casa se puede mudar cualquier noche; si se abrió una zona nueva, el resumen lo avisa.
- **Ajustes** (en el menú principal y en la pausa, guardados con PlayerPrefs): *Aspiradora: solo frutas* hace que la aspiradora no atraiga objetos (las monedas sí); *Mano: solo frutas* hace que la mano solo agarre fruta. **Sonido**: encender/apagar la música y los efectos, y una barra de volumen para cada uno (0–100%; con gamepad se ajusta con izquierda/derecha). Incluye el zumbido de la aspiradora (`GameSettings.cs`).
- La tienda no deja gastar las monedas reservadas para la cuota de hoy: una compra con monedas solo se permite si después queda al menos la cuota.
- Aspiradora: si se mantiene presionado *Lanzar*, dispara en ráfaga y cada disparo sale antes que el anterior (de 0,4 s a 0,06 s entre disparos).
- Los **objetos** (piedras, sillas, mesas, rocas, árboles…) dan **puntos ≈ tamaño²**. El agujero solo come objetos de tamaño ≤ su nivel.
- **Día**: los arbustos producen fruta y el agujero come. **Noche**: se detiene la producción, el agujero se cierra y solo se pueden recoger monedas; hay que ir a la cama.
- **Casa**: mesa de mejoras (tienda) y cama (terminar el día, se cobra la cuota).
- **Mudanza**: cada muro derrumbado da una mudanza. Al dormir, el resumen ofrece *Mover la casa*: con una vista desde arriba se lleva la casa (con cama, mesa y faroles) a cualquier lugar de las zonas abiertas y se gira de a 90°. Un contorno verde o rojo indica si el lugar sirve, porque debe estar en una zona abierta, sobre terreno plano y con espacio para el agujero. El agujero se muda con la casa y su lugar nuevo pasa a ser el centro de su alcance. Lo que quede debajo de la casa nueva se corre hacia afuera. Si se cancela, la mudanza queda guardada para otra noche (`HouseMover.cs`).
- **Duración del día**: empieza en 1 minuto; la mejora *Días más largos* (monedas, 6 niveles: 20/45/90/170/320/600) la sube en partes iguales hasta la duración completa del modo (Normal 3:30, Demo 2:30).
- **Mejoras con monedas**: Días más largos, Botas ligeras, Abono, Fruta dorada, Aspiradora, Depósito más grande, Correa del agujero.
- **Mejoras con puntos**: Mejores semillas, Agujero más grande, Motor de aspiradora, Romper muro (3 muros → 4 zonas en este orden: Pradera, Cantera, Bosque, Granja).

## Controles
| Acción | Gamepad | Teclado/mouse | Táctil |
|---|---|---|---|
| Mover | Stick izquierdo | WASD / flechas | Joystick flotante: tocar y arrastrar en la parte izquierda (aparece bajo el dedo y lo sigue; `FloatingJoystick.cs`) |
| Cámara / apuntar con la mira | Stick derecho | Mouse | Arrastrar en la mitad derecha |
| Saltar | A | Espacio | Botón *Saltar* |
| Agarrar / soltar / usar (cama, mesa) | X | E | Botón *Agarrar* |
| Lanzar / disparar aspiradora | RB | Clic izquierdo | Botón *Lanzar* |
| Aspirar (mantener) | RT | Clic derecho | Botón *Aspirar* |
| Llamar al agujero | Y | Q | Botón *Llamar agujero* |
| Pausa / cerrar tienda | Start / B | Esc | Botón II |

La cámara va sobre el hombro derecho (el personaje queda a la izquierda de la pantalla) y el personaje mira siempre hacia donde apunta la cámara. La mira del centro marca el punto al que se lanza y se dispara. El salto tiene tiempo de gracia (*coyote time*) y búfer de entrada; en pendientes de más de 45° el personaje resbala y no puede saltar, así que no se pueden escalar los cerros.

Todos los esquemas usan el mismo asset de Input System (`Assets/Input/GameControls.inputactions`). Los controles táctiles son `OnScreenStick` / `OnScreenButton`, que simulan un gamepad virtual, así que la lógica de juego es una sola.

## Requisitos técnicos → implementación
| Requisito | Dónde / cómo |
|---|---|
| Terreno | `Terreno_Valle`: Unity Terrain 90×90 m generado desde un **heightmap propio** (`Assets/Art/Generated/Terrain/Valley_Heightmap.raw/.png`, creado por `GameBuilder.ValleyHeight`). 4 Terrain Layers con albedo + normal map (pasto, tierra, roca, pasto seco), pintados por zona, pendiente y camino. |
| Skybox | Panorámicas propias de día y de noche (`Sky_Day.png`, `Sky_Night.png`, generadas por código) con `Skybox/Panoramic`. `DayNightCycle` mueve el sol y ajusta la luz ambiental (Trilight) y la niebla; de noche cambia al cielo nocturno. |
| Entidades (≥8 prefabs) | `Assets/Prefabs`: 17 objetos (piedra, hongo, silla, cerca, caja, barril, tocón, tronco, mesa, cristal, roca grande, carreta, 2 árboles…), arbusto, casa, cama, mesa de mejoras, farol, bloque de muro y moneda. En la escena hay unos 470 objetos comestibles, más arboledas y rocas de decorado en las laderas. |
| Modelos animados (≥3) | FBX hechos en Blender (`ArtSource/Blender/build_models.py`): **granjero** (Idle/Walk/HoldIdle/HoldWalk), **conejo** (Idle/Hop) y **cuervo** (Idle/Fly), con Animator Controllers en `Assets/Art/Generated/Animators`. |
| Texturizado + normal map | Material de paleta (BaseColor + Metallic/Smoothness + Emission). **Normal map** en los bloques de los muros (`M_StoneBlocks`) y en las 4 capas del terreno. |
| Partículas (2+) | `FX_Swallow` (el agujero traga algo), `FX_WallDust` (derrumbe de muro), `FX_CoinCollect` (recoger moneda), `FX_GoldenGlow` (fruta y moneda dorada), `FX_VacuumSuction` (aspirar) y `FX_HoleMotes` (ambiente). |
| GUI | HUD con día, barra de tiempo, monedas/cuota (barra), puntos, aspiradora y avisos; menú, tienda, resumen, derrota, victoria, pausa y **Reiniciar**. Canvas Scaler 1920×1080 (match 0,5) + `SafeArea`. |
| Colisiones | **Físicas**: fruta y objetos con Rigidbody, lanzados y aspirados; muros que se derrumban con `AddExplosionForce`; el agujero usa `Physics.IgnoreCollision` y un anillo de colisión para que las cosas caigan de verdad. **Triggers**: sensor del agujero (`OnTriggerEnter/Exit`). |
| Audio | Música de día y de noche, y 18 efectos sintetizados por código (`GenAudio.cs`): tragar, moneda, comprar, derrumbe, aspirar, disparar, dormir, victoria, derrota… |
| Controles | Ver la tabla de controles. |
| Multiplataforma | Mismo proyecto. URP con perfiles PC y Mobile; Android IL2CPP ARM64, horizontal; builds con `Boca del Valle > 3/4`. |

## Adaptaciones para Android
- Controles táctiles que solo aparecen en móviles (F1 los muestra en PC). Arrastrar la pantalla mueve la cámara.
- Interfaz escalable con área segura.
- Rendimiento: modelos low poly con un solo material de paleta (instancing), objetos grandes *kinematic* hasta que se mueven, una sola luz dinámica de noche (farol), URP Mobile con render scale 0,8 y 60 FPS objetivo.

## Cómo regenerar todo
1. Modelos: `python ~/.claude/skills/blender-lpm-skill/scripts/bl.py --script ArtSource/Blender/build_models.py -- --out ArtSource/Blender/out` y copiar los `.fbx` a `Assets/Art/Models`.
2. En Unity: **Boca del Valle > 1. Generar texturas y audio** y luego **2. Construir todo**. Esto crea la escena `Assets/Scenes/Main.unity`.
3. **Boca del Valle > 3. Compilar Windows** / **4. Compilar Android (APK)** → carpeta `Builds/`.

## Créditos
Todos los modelos, texturas, cielos, música y efectos fueron creados para el proyecto: los modelos en Blender por script y el resto por código. La única excepción es la fuente LegacyRuntime, que viene incluida en Unity. Se usó IA (Claude) como apoyo para programar, y eso debe declararse en el informe.
