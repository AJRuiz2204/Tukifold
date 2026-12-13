# PRD — Tukifold

> Fuente: plan del proyecto (2026-11-02). Nombre comercial: Tukifold (ADR 0012).


Una utilidad para Windows 11 que convierte un ícono del escritorio en una carpeta estilo Android: al abrirla se despliega un panel alineado a la cuadrícula invisible del escritorio, crece hacia donde hay espacio y muestra las apps agrupadas. Se publicará en Microsoft Store como app empaquetada MSIX.

**Corrección importante sobre el stack:** .NET 8 deja de recibir soporte el 10 de noviembre de 2026, dentro de 8 días. El proyecto se apunta a **.NET 10 (LTS, soporte hasta noviembre de 2028)**. El código C# es el mismo; solo cambia el `TargetFramework`.

## Decisiones tomadas

| Tema | Decisión | Origen |
| --- | --- | --- |
| Ubicación | Escritorio, no Inicio ni barra de tareas | Alejandro |
| Lenguaje y runtime | C# sobre .NET 10 LTS (pedido original: .NET 8) | Alejandro + corrección por fin de soporte |
| Distribución | Microsoft Store (MSIX) | Alejandro |
| Forma del despliegue | Panel que crece desde la carpeta hacia la esquina libre, celdas alineadas a la cuadrícula | Boceto de Alejandro |

## Decisiones asumidas por defecto (cambiables)

| Tema | Valor por defecto | Alternativa |
| --- | --- | --- |
| Tamaño de celda | Igual al del escritorio (lectura en vivo con `IFolderView::GetSpacing`) | Tamaño propio por carpeta |
| Apertura | Doble clic (comportamiento nativo del escritorio) | Un clic mediante hook global de mouse, como opción avanzada en v1.x |
| Íconos tapados por el panel | El panel los cubre temporalmente | Buscar otra dirección con menos colisiones |
| Tamaño N×M | Automático según cantidad de apps, máximo 5×4; editable por carpeta | Fijo siempre |
| Origen de las apps | Los `.lnk` se mueven a la carpeta de datos de la app, el escritorio queda limpio | Solo referenciarlos |
| Carpetas anidadas | No | — |
| Nombre comercial | Tukifold (ADR 0012); ver sección de marca | — |



El producto resuelve un escritorio saturado sin sacar al usuario de él: agrupa accesos directos en carpetas que viven en la cuadrícula nativa y se despliegan en el mismo sitio, como en Android.

## Problema

- Los escritorios con 30 a 60 accesos directos son difíciles de escanear; la captura de referencia tiene 49 íconos en 5 columnas.
- Las carpetas nativas del escritorio abren el Explorador en una ventana nueva, lo que rompe el flujo.
- Las alternativas existentes son paneles grandes (Fences, de pago) o launchers en la barra de tareas; ninguno se comporta como una celda más del escritorio.

## Usuarios objetivo

| Perfil | Necesidad principal |
| --- | --- |
| Gamer con varios launchers (Steam, Epic, Riot, EA) | Agrupar launchers y juegos sin perder acceso de un gesto |
| Desarrollador | Agrupar IDEs, herramientas de red, bases de datos |
| Usuario general | Un escritorio limpio con lo mismo de siempre a mano |

## Objetivos de la v1.0

1. Crear una carpeta en el escritorio y agregarle apps arrastrándolas encima.
2. Abrir la carpeta y ver sus apps en un panel alineado a la cuadrícula en menos de 150 ms.
3. Publicar en Microsoft Store con calificación de edad para todos.

## Requisitos funcionales

| ID | Requisito | Prioridad |
| --- | --- | --- |
| RF-01 | Crear carpeta desde la app de configuración o desde la bandeja del sistema | Must |
| RF-02 | La carpeta es un `.lnk` real del escritorio con ícono compuesto 2×2 de sus primeras apps | Must |
| RF-03 | Doble clic en la carpeta despliega el panel anclado a la celda de la carpeta | Must |
| RF-04 | El panel crece hacia la esquina con espacio (derecha/abajo por defecto; izquierda/arriba si no cabe) | Must |
| RF-05 | Celdas del panel con el mismo tamaño que la cuadrícula del escritorio, leído en vivo | Must |
| RF-06 | Clic en una app la lanza y cierra el panel | Must |
| RF-07 | Esc, clic fuera o pérdida de foco cierran el panel | Must |
| RF-08 | Soltar un acceso directo sobre la carpeta lo agrega | Must |
| RF-09 | Arrastrar una app fuera del panel la devuelve al escritorio | Should |
| RF-10 | Renombrar carpeta y reordenar apps dentro del panel | Should |
| RF-11 | Soporte de apps de Microsoft Store (lanzamiento por AUMID) | Must |
| RF-12 | Tema claro/oscuro siguiendo Windows; fondo Acrylic | Should |
| RF-13 | Inicio automático con Windows (opcional, activado por defecto) | Must |
| RF-14 | Exportar e importar la configuración en JSON | Could |
| RF-15 | Apertura con un clic (hook global) | Could, v1.x |
| RF-16 | Teclas 1–9 lanzan la app en esa posición del panel | Could |

## Requisitos no funcionales

| ID | Requisito | Meta |
| --- | --- | --- |
| RNF-01 | Latencia doble clic → panel visible | < 150 ms con el proceso residente |
| RNF-02 | Memoria del proceso residente en reposo | < 60 MB |
| RNF-03 | CPU en reposo | 0 % (sin polling) |
| RNF-04 | Escalado DPI | Correcto a 100, 125, 150, 175 y 200 %, por monitor |
| RNF-05 | Multi-monitor | El panel aparece en el monitor de la carpeta y nunca se corta |
| RNF-06 | Robustez | Si Explorer se reinicia, el proceso se recupera sin intervención |
| RNF-07 | Privacidad | Sin telemetría en v1.0; ningún dato sale del equipo |
| RNF-08 | Accesibilidad | Navegación completa por teclado y nombres accesibles en el panel |

## Fuera de alcance en v1.0

- Carpetas dentro de carpetas.
- Carpetas en el menú Inicio o la barra de tareas.
- Sincronización en la nube entre equipos.
- Widgets o contenido vivo dentro del panel.
- Windows 10 (fin de soporte de Microsoft en octubre de 2025).

## Métricas de éxito

- Calificación media en Store ≥ 4.3 tras los primeros 100 reseñas.
- Tasa de fallos (crashes reportados en Partner Center) < 0.5 % de sesiones.
- Retención: carpetas creadas siguen existiendo a los 30 días en ≥ 60 % de instalaciones (medido solo si se agrega telemetría opt-in en v1.x).


## Plan por fases

Seis fases; cada una termina con un criterio verificable y la fase 0 decide si el proyecto sigue. Las fases no llevan fechas porque es un proyecto paralelo; se agregan cuando haya una cadencia semanal definida.

### F0 — Prueba de concepto de la cuadrícula (decide viabilidad)

- [ ] `tools/GridProbe`: obtener `IFolderView` del escritorio y listar nombre, posición y espaciado de cada ícono
- [ ] Dibujar un rectángulo de 5×3 celdas anclado a un ícono elegido, como el boceto rojo
- [ ] Validar a 100, 125, 150 y 200 % y con un segundo monitor a la izquierda
- [ ] Crear un `.lnk` hacia un alias de ejecución y comprobar si soltar archivos sobre él pasa las rutas (R3)
- [ ] Medir arranque de un ejecutable NativeAOT que abre un named pipe

**Criterio de salida:** el rectángulo cae exactamente sobre las celdas en todos los escalados probados. Si no, se replantea el anclaje antes de seguir.

### F1 — Panel funcional

- [ ] Solución con los cinco proyectos, `Directory.Build.props` y CI
- [ ] `PanelLayoutCalculator` con pruebas para las cuatro esquinas, bordes y monitor pequeño
- [ ] `IpcServer` + `Launcher` con `AllowSetForegroundWindow`
- [ ] `PanelWindow` con Acrylic, cierre por Esc, clic fuera y pérdida de foco
- [ ] Lanzar apps Win32 y de Store desde un `folders.json` escrito a mano

**Criterio de salida:** doble clic → panel visible en menos de 150 ms con el proceso residente activo.

### F2 — Carpetas reales

- [ ] Crear y renombrar carpetas desde la bandeja
- [ ] `IconComposer` con `.ico` multi-resolución y refresco de caché (R8)
- [ ] Escritorio resuelto con `FOLDERID_Desktop` (R9) y mapeo por GUID (R12)

**Criterio de salida:** crear una carpeta deja un ícono 2×2 correcto en el escritorio y sobrevive a un reinicio de Explorer.

### F3 — Gestión de apps

- [ ] Agregar soltando sobre la carpeta o sobre el panel abierto
- [ ] Sacar arrastrando fuera del panel
- [ ] Reordenar dentro del panel
- [ ] Accesos del escritorio público (R10) y "Restaurar escritorio" (R11)

**Criterio de salida:** se puede vaciar el escritorio de la captura de referencia en carpetas y restaurarlo sin perder ningún acceso.

### F4 — Pulido

- [ ] Animación de apertura desde la celda de la carpeta
- [ ] Tema claro/oscuro y acento de Windows
- [ ] Teclado: flechas, Enter, teclas 1–9
- [ ] Ventana de Ajustes con WPF-UI e inicio con Windows
- [ ] Nombres accesibles para lectores de pantalla

**Criterio de salida:** prueba de uso de una semana en el equipo propio sin errores en el log.

### F5 — Publicación en Microsoft Store

- [ ] Reservar el nombre en Partner Center
- [x] Cuenta de desarrollador (individual, 2026-11-10): la cuenta individual es gratuita desde septiembre de 2025 con verificación por documento y selfie ([Microsoft](https://blogs.windows.com/windowsdeveloper/2025/09/10/free-developer-registration-for-individual-developers-on-microsoft-store/)); [las cuentas de empresa también son gratuitas desde mayo de 2026](https://blogs.windows.com/windowsdeveloper/2026/05/07/publish-to-microsoft-store-as-a-company-now-with-free-registration-and-faster-onboarding/), opción si se publica como Tukicoders
- [ ] Política de privacidad publicada y justificación de `runFullTrust`
- [ ] Ficha en español e inglés, capturas, cuestionario de clasificación por edad
- [ ] Windows App Certification Kit sin errores
- [ ] Envío y corrección de observaciones de certificación

**Criterio de salida:** la app está disponible públicamente en la Store.


## Nombre de marca

Nombre elegido: **Tukifold** (ADR 0012), con subtítulo descriptivo en la Store ("Tukifold: carpetas de escritorio"). El nombre de trabajo, Deskfold, ya estaba tomado en Partner Center el 2026-11-10; Tukifold estaba disponible, une la familia de marcas Tukicoders con "fold" y sigue describiendo la función.

| Nombre | Resultado de la búsqueda | Valoración |
| --- | --- | --- |
| Tukifold | Disponible en Partner Center (2026-11-10) | **Elegido** |
| Deskfold | Sin coincidencia en la búsqueda web; similares: Deskflow, paquete Linux `desktopfolder`. Ya reservado en Partner Center | Descartado |
| Foldie | Sin coincidencia exacta; similar: Foldify (manualidades 3D en iPad) | Alternativa con tono más amigable |
| Tuki Folders | Sin resultados | Alternativa si se quiere en la familia de marcas Tukicoders; menos descriptivo fuera de El Salvador |
| Pocketa | Sin coincidencia exacta; similares de finanzas (Pockit, Pockett) | Dudoso |
| DeskPods | Deskpod es mobiliario de Honeywell | Descartado |
| Clusterly | Similar a Cluster (app de fotos) | Descartado |
| Nestly | Varias apps ya publicadas | Descartado |
| Stackr | App de inversión y marca registrada STACKR | Descartado |
| Tuckly | App iOS con ese nombre | Descartado |
| Grovy | Empresa Grovy Tech; casi igual a Groovy (lenguaje Apache) | Descartado |

La búsqueda fue web general; no incluyó bases de marcas (USPTO, EUIPO) ni dominios.

- [x] Disponibilidad comprobada en Partner Center (2026-11-10)
- [ ] Revisar USPTO y EUIPO en la clase 9 (software)
- [ ] Comprobar dominio `.app` o `.com`
- [ ] Reservar el nombre en Partner Center

