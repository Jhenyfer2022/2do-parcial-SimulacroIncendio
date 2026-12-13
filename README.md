# Simulacro de incendio en la FICCT (Unity)

Segundo parcial. Simulacro de incendio jugable en primera persona dentro de la FICCT: el jugador debe evacuar el edificio, ayudar a otras personas y llegar al punto de encuentro del patio antes de que el fuego y el humo se lo impidan.

- Unity 6 (6000.4.9f1), Universal Render Pipeline, Input System, AI Navigation (NavMesh).
- Escena principal: `Assets/Scenes/Escenario.unity`.
- Ejecutable para Windows: `Builds/Windows/SimulacroFICCT.exe` (la carpeta `Builds/` no se sube al repositorio; se entrega aparte).

## Video

- [Partida ganada](Videos/Simulacro_FICCT_ganar.mp4) (1:50): pulsador de alarma, extintor, puerta antihumo, rescate de la estudiante, la docente herida y el docente del Aula 221, salida de emergencia y llegada al patio. **Simulacro exitoso**, 120 puntos.
- [Partida perdida](Videos/Simulacro_FICCT_perder.mp4) (1:29): sin activar la alarma, sube por el Decano e intenta apagar un fuego grande; el fuego lo alcanza. **Simulacro fallido**.

## Controles

| Tecla | Acción |
|---|---|
| `W A S D` | Caminar |
| `Shift` | Correr |
| `Ctrl izquierdo` (mantener) | Agacharse: se pierde menos vida en el humo |
| Ratón | Mirar |
| `E` | Interactuar: ayudar a personas, guiar a la persona desorientada, pulsador de alarma, puerta antihumo, recoger el extintor |
| Clic izquierdo (mantener) | Usar el extintor |
| `Q` | Soltar el extintor (se recoge de nuevo con `E`) |
| `R` | Reiniciar desde la pantalla de resultados |

## Cómo se juega

1. Empiezas en el **Aula 320 (Piso 3)** en un día normal de clases: las personas caminan por los pasillos y entran y salen de las aulas.
2. Tras 12 segundos aparece fuego en el **Laboratorio de Redes** (Piso 3). El humo empieza a llenar el edificio.
3. Activa la alarma con el **pulsador rojo** del pasillo. Si no lo haces, el detector la activa solo a los 60 s.
4. Con la alarma se cortan las luces normales y quedan solo las de emergencia. Suena la sirena, las señales de salida parpadean y las 22 personas evacúan hacia el patio.
5. El fuego se propaga con más tiempo entre zonas y pisos. Unos 60 s después de la alarma hay un **derrumbe** que bloquea la salida principal: usa la **salida de emergencia** (lado este).
6. Llega al **punto de encuentro del patio** (cuadro verde, al oeste del edificio). Se muestra la pantalla de resultados.

## Misiones

| Misión | Detalle |
|---|---|
| Salvar personas | Hay 6 personas atrapadas o heridas que piden **¡AYUDA!**, cada una con su puntaje (ver la tabla de abajo). Pulsa `E` y te siguen hasta el patio. |
| Rescatar al Decano | El **Decano** (moreno, cabello negro, camisa blanca y pantalón gris) está atrapado en la **Oficina del Decano** (Decanato, Piso 4, puerta del medio del lado norte). Vale **100 puntos**. |
| Guiar a personas desorientadas | Hay 2 personas (amarillas, con **?**) que al sonar la alarma se quedan quietas. Con `E` te siguen. Valen 10 puntos cada una. |
| Activar el pulsador de alarma | En el pasillo del Piso 3, junto al Aula 320. Solo cuenta si lo haces antes de que salte la alarma automática. |
| Cerrar la puerta antihumo | Pulsador amarillo junto a la puerta del Laboratorio de Redes (Piso 3). Frena el avance del humo. |
| Extintor | Junto a la puerta del Aula 320. Apaga los fuegos **pequeños**; los grandes no se apagan y obligan a evacuar. Si dejas crecer un fuego pequeño, se vuelve grande. |

### Puntaje

Cada persona que rescatas suma sus puntos cuando llega contigo al patio. El HUD muestra el puntaje en curso y la pantalla de resultados el puntaje final.

| Personaje | Dónde está | Rasgos | Puntos |
|---|---|---|---|
| **Decano** | Oficina del Decano (Piso 4) | Moreno, cabello negro corto, camisa blanca y pantalón gris | **100** |
| Docente del Aula 221 | Aula 221 (Piso 2), junto a su escritorio | **Moreno**, cabello negro corto, camisa y pantalón azul oscuro (sin corbata) | 50 |
| Docente herida | Laboratorio de Computación (Piso 2) | Ropa naranja | 40 |
| Secretaria del Decanato | Oficina del Decano (Piso 4), junto a la puerta | Ropa granate, cabello recogido | 30 |
| Estudiante atrapado | Aula 420 (Piso 4) | Ropa naranja | 20 |
| Estudiante atrapada | Aula 311 (Piso 3) | Ropa naranja | 20 |
| Personas desorientadas (2) | Piso 2 y Piso 4 | Amarillas, con **?** | 10 c/u |

Puntaje máximo: **280 puntos**.

**Resultado:** el simulacro es un **éxito** si llegas vivo al patio con al menos 3 personas salvadas. La pantalla de resultados muestra el tiempo de evacuación, las personas salvadas, el **puntaje** (y si salvaste al Decano), las personas evacuadas, las misiones cumplidas y si fue éxito o fracaso, con un botón para reiniciar (o la tecla `R`). Si el fuego o el humo acaban con tu vida, el simulacro es un fracaso.

## Dónde está implementado cada requerimiento

| Requerimiento | Implementación |
|---|---|
| **1. Ambiente de la FICCT**: edificio de 4 pisos, aulas, laboratorio, escalera y patio | `Assets/Editor/ConstruirFICCT.cs` (`ConstruirPiso`, `SalasDelPiso`, `Amueblar`, `Tramo`, `ConstruirExterior`). 4 pisos con 5 salas cada uno: 17 aulas, el Laboratorio de Computación (Piso 2), el Laboratorio de Redes (Piso 3) y la **Oficina del Decano** (Piso 4, `AmueblarOficinaDecano`: escritorio, sillón, libreros, sofá, bandera y cuadro). Escalera en zigzag con descansos y barandas, y patio con punto de encuentro (`PuntoEncuentro.cs`). |
| Dos salidas, una de emergencia | Salida principal (fachada oeste) y salida de emergencia (fachada este), en `ConstruirPiso` y `CrearSenales`. |
| Colisiones coherentes | Muros, losas y rampas con colliders, y barandas en los huecos de la escalera. Cerco perimetral en `ConstruirExterior`, más `LimiteEscenario.cs` como red de seguridad. |
| **2. 20+ personas con NavMesh** en distintas aulas y pisos | 22 personas en `ConstruirFICCT.cs` (`CrearPersonas`), con lógica en `PersonaEvacuando.cs` y NavMesh horneado con `NavMeshSurface` (`HornearNavMesh`). |
| Actividad propia antes de la alarma | `PersonaEvacuando.Actividad()`: recorren puntos del pasillo y de las aulas de su piso, con pausas. |
| Evacuación al sonar la alarma | `GestorEmergencia.IniciarEmergencia()` llama a `PersonaEvacuando.Evacuar()`. |
| Comportamientos distintos | Cada persona tiene su propia velocidad de paseo y de evacuación y su tiempo de reacción. Además prefiere una ruta: unas van por la salida principal y otras por la de emergencia (`rutaEvacuacion`). |
| Persona desorientada que espera al jugador | `PersonaEvacuando` con `desorientada = true` (Persona_07 y Persona_18): se queda quieta hasta que el jugador la guía (`Guiar`). |
| **3. Salvar a 3 personas** (tecla E, te siguen) | `PersonaRescatable.cs` (te siguen con NavMesh) y `JugadorInteraccion.cs`. Seis personas en `CrearRescatables`, con sus rasgos físicos en `Accesorios`. |
| Puntaje (Decano 100 pts) | Campos `puntos`, `rol` y `esDecano` de `PersonaRescatable.cs`. Cálculo en `GestorEmergencia.Puntaje()` y `PuntajeMaximo()`, mostrado en `ResumenHUD()` y `Terminar()`. |
| Misión extra | Pulsador de alarma (`PulsadorAlarma.cs`) y puerta antihumo (`PuertaHumo.cs`, que llama a `HumoAmbiente.Contener()`). |
| Pantalla de resultados y reinicio | `GestorEmergencia.Terminar()`, y el panel `HUD/PanelResultados` con su botón **Reiniciar** (también la tecla `R`). HUD de misiones en `HUDSimulacro.cs`. |
| **4.1 Extintor** con raycast y partículas | `ExtintorJugador.cs` (SphereCast y partículas de espuma) y `Fuego.AplicarAgua()`. Los fuegos grandes (`esGrande`) no se apagan. |
| **4.2 Propagación del fuego y del humo** | `PropagadorFuego.cs` enciende fuegos nuevos en otras zonas con una corrutina. `Fuego.Crecer()` los hace crecer con otra corrutina; un fuego pequeño que crece se vuelve grande. El humo (`HumoAmbiente.cs`) se densifica con el tiempo, y en él el jugador pierde 3 de vida por segundo de pie y 0.8 agachado (`SaludJugador.cs`). |
| **4.3 Ruta bloqueada** | `BloqueoRuta.cs`: un derrumbe con fuego bloquea el pasillo de la salida principal. Usa un `NavMeshObstacle` con **carve** y las personas recalculan su ruta hacia la salida de emergencia (`PersonaEvacuando.ReemplazarSalida`). |
| **4.4 Señalización con Shader Graph** | `Assets/Shaders/SenalSalida.shadergraph`: color × max(\|sin(tiempo × velocidad)\|, mínimo). Lo controla `SenalSalida.cs` según el estado: **normal** (verde fija), **emergencia** (verde que parpadea) o **bloqueada** (roja con parpadeo rápido y el texto "SALIDA BLOQUEADA"). |
| Iluminación de emergencia | `LucesAlarma.cs`: al empezar la emergencia apaga las 40 luces normales y sus lámparas, baja el sol y el ambiente, y enciende las balizas rojas que parpadean y las luces verdes de las salidas. |

## Estructura

```
Assets/
  Editor/ConstruirFICCT.cs        Genera todo el escenario (menú Herramientas > FICCT)
  Scripts/ControladorPrimeraPersona.cs, LimiteEscenario.cs
  Scripts/Emergencia/             Gestor, personas, fuego, humo, luces, señales, misiones, HUD
  Shaders/SenalSalida.shadergraph Material de las señales de salida
  Materiales/FICCT/               Materiales del edificio
  Scenes/Escenario.unity          Escena final (con el NavMesh horneado)
```

## Regenerar el escenario

La escena ya viene construida. Para volver a generarla tras cambiar `ConstruirFICCT.cs`: abrir `Escenario.unity` y ejecutar **Herramientas > FICCT > Construir escenario completo**, que también hornea el NavMesh. Después hay que guardar la escena.

## Build

`File > Build Profiles > Windows > Build`, con `Escenario.unity` como única escena.
