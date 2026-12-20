# Changelog

Todos los cambios relevantes de este proyecto se documentan aquí.
Formato: Keep a Changelog. Versionado: SemVer.

## [Unreleased]

### Added
- Prueba F6 con el escritorio redirigido a OneDrive (R9, #6): procedimiento paso a paso y plantilla de reporte en el README (ruta real con `GetFolderPath('Desktop')`, el `.lnk` debe aparecer ahí y no en el perfil, agregar/sacar/restaurar de F3 con lista antes/después, y revisión de `[ERR]`/`[WRN]` en el log) y en la matriz de pruebas. La auditoría confirma que no hacía falta código productivo: todo el escritorio se resuelve ya con `SHGetKnownFolderPath(FOLDERID_Desktop)`. Sonda de integración manual `FolderShortcut_CreatesAndRemovesOnTheRedirectedDesktop` en `Tukifold.Shell.Tests` (crea y borra un `.lnk` de sonda en el escritorio real; se salta si no hay redirección) y prueba en Core de que, con el escritorio en OneDrive, un acceso del antiguo `Desktop` del perfil se clasifica como `Other` (se copia, no se mueve).
- El ejemplo de `GridProbe` para crear un `.lnk` en el escritorio usa ahora la ruta real (`GetFolderPath('Desktop')`) en vez de `%USERPROFILE%\Desktop`.

## [0.5.0-alpha.1] - 2026-12-12

Primera versión pública del código. F0–F4 escritas y compilando, sin validar todavía en Windows; F5 (Store) pendiente.

### Added
- Documentación inicial: PRD, arquitectura, riesgos, ADR 0001–0010.
- Estructura de solución con Core, Shell, App, Launcher y Package.
- Core: modelo de `folders.json` con validación, `PanelLayoutCalculator` (dirección de crecimiento, límite al área de trabajo, scroll), protocolo IPC versionado y parser de argumentos del lanzador, con pruebas.
- Launcher (NativeAOT): reenvía `--open`/`--add` al proceso residente por named pipe, lo arranca si no está corriendo y le cede el primer plano (R4, R13). Transporte IPC con límite de tamaño por mensaje y pruebas de punta a punta.
- ADR 0011: el lanzador usa CsWin32 propio solo para `AllowSetForegroundWindow`.
- Shell (F1): lectura de posición y espaciado del escritorio vía `IFolderView` sin cachear COM, monitor y DPI, carpetas conocidas y alias de ejecución, lectura/escritura de `.lnk` de carpeta con identificación por GUID, lanzamiento de apps (`.lnk`/`.url` y AUMID), Acrylic y primer plano; pruebas de integración manuales.
- App (F1): proceso residente de instancia única con bandeja, logs diarios y servidor IPC que valida el GUID; panel con Acrylic alineado a la celda de la carpeta (px físicos, DPI por monitor, scroll si no cabe) que se cierra con Esc, clic fuera o al lanzar, y lanza apps Win32 y de Store desde un `folders.json` escrito a mano (ejemplo en `docs/samples`); registra la latencia de apertura (RNF-01).
- GridProbe (F0): lista posición y espaciado de los íconos del escritorio vía IFolderView y dibuja la cuadrícula anclada a un ícono; prueba R3 con .lnk a alias de ejecución.

- App (F2): menú de bandeja "Nueva carpeta…" y "Carpetas → Renombrar…" con diálogo de nombre (RF-01, RF-10). Crear deja un `.lnk` en el escritorio real (`FOLDERID_Desktop`, R9) con nombre único ("Juegos (2).lnk"), apuntando al alias de ejecución `tukifold.exe` o, en desarrollo, a `Launcher.exe` junto a App o a `TUKIFOLD_LAUNCHER` (R2); crea `Documentos\Tukifold\<Carpeta>` (ADR 0008). Renombrar mueve el `.lnk` y la carpeta de almacenamiento sin pisar nada.
- Ícono compuesto 2×2 de las primeras cuatro apps en `.ico` multi-resolución (16–256 px, R15) con nombre versionado `{id}-{hash}.ico`, asignado al `.lnk` y notificado a Explorer con `SHChangeNotify` (R8); se regenera al iniciar si falta.
- Al iniciar y al recargar, cada carpeta se reencuentra por el GUID de su `.lnk` si el usuario lo renombró (R12); si el `.lnk` no aparece, la carpeta se conserva y se registra en el log.
- Core: `IcoWriter`, `IconFileName`, nombres únicos de `.lnk`/directorios y `LauncherLocator`, con pruebas. Shell: `IconExtractor` (`IShellItemImageFactory`), `ShortcutService.SetIcon` y `ShellNotify`, con pruebas de integración manuales.
- `folders.json`: campo opcional `storageDirectory` por carpeta, para que dos carpetas con el mismo nombre no compartan directorio; los archivos sin él siguen usando el nombre.

- App (F3): agregar soltando accesos directos sobre el `.lnk` de la carpeta (orden `add` del lanzador, varias por conexión) o sobre el panel abierto, con una sola ruta de validación (RF-08, R3, R14): GUID existente, archivo `.lnk`/`.url` real (no directorio, enlace simbólico ni flujo alternativo, máx. 1 MB), que no sea una carpeta de Tukifold ni esté ya en `Documentos\Tukifold`. Del escritorio del usuario se mueve; del escritorio público se copia y se avisa con una notificación de la bandeja (R10); de cualquier otro sitio se copia. Si `folders.json` no se puede guardar, se deshace el movimiento. Errores por IPC: `UnknownFolder`, `NotAShortcut`, `NestedFolder`, `AlreadyInFolder`, `DocumentReadOnly`, `StorageUnavailable`, `MoveFailed`, `SaveFailed`.
- Sacar una app arrastrándola fuera del panel (RF-09): se ofrece su `.lnk`/`.url` guardado; el ítem solo se quita si el archivo ya no está en `Documentos\Tukifold`. Las apps de Store no salen arrastrando (se recuperan con "Eliminar carpeta").
- Reordenar arrastrando una app a otra celda del panel (RF-10). El ícono 2×2 se regenera cuando cambian las cuatro primeras apps y el panel abierto se actualiza en el sitio.
- Bandeja: "Carpetas → <carpeta> → Eliminar carpeta…" y "Restaurar escritorio…" con confirmación (R11). Devuelven los accesos al escritorio con nombre único y crean un `.lnk` a `shell:AppsFolder\<AUMID>` para las apps de Store; si algún acceso no se puede mover, la carpeta se conserva con él y no se borra nada. Las copias del escritorio público cuyo original sigue ahí se quedan en `Documentos\Tukifold` para no duplicar íconos.
- Core: `ShortcutDrop` (origen escritorio/público/otro, rutas aceptables, nombre guardado), `WindowsPath`, `FolderItemIds`, `PanelReorder` y `RestorePlanner`, con pruebas. Shell: `ShortcutService.CreateAppsFolderShortcut` (con prueba de integración manual) y `MouseButtons`.

- App (F4): animación de apertura del panel (≈140 ms, escala y opacidad con easing) desde la esquina de la celda de la carpeta según la dirección de crecimiento; empieza después de mostrar la ventana, así que no retrasa el primer cuadro (RNF-01), y no se reproduce si "Efectos de animación" de Windows está desactivado.
- Íconos reales de las apps en el panel: se cargan en un hilo STA de fondo después del primer cuadro, con la inicial como marcador mientras llegan, y quedan en una caché LRU de 2 MB como máximo (RNF-02) para que al reabrir la carpeta aparezcan desde el primer cuadro. "Recargar carpetas" vacía la caché.
- Tema claro/oscuro y color de acento de Windows en vivo, sin sondeo (`SystemEvents.UserPreferenceChanged`, RNF-03), en el panel (Acrylic incluido) y en Ajustes; `settings.theme` (system/light/dark) se respeta; con un tema de contraste el panel usa los colores del sistema (RF-12). El foco usa el acento con contraste mínimo de 3:1.
- Teclado en el panel (RNF-08, RF-16): flechas que conocen la celda de la carpeta, las celdas vacías y el scroll; Inicio/Fin, RePág/AvPág, Enter/Espacio, Tab en orden, teclas 1–9 (también del teclado numérico) que lanzan la app en esa posición, y Esc. Foco visible con borde y relleno de acento; tras soltar un acceso sobre el panel abierto el foco se queda en la misma app.
- Ventana de Ajustes con WPF-UI y Mica: General (inicio con Windows y tema), Carpetas (nueva, renombrar, eliminar, tamaño automático o fijo columnas × filas), Datos (exportar e importar la configuración, restaurar escritorio) y Acerca de (versión, ruta de datos y de los accesos en Documentos). Se abre desde la bandeja ("Ajustes…" o doble clic en el ícono) y al arrancar App sin `--background`. Los cambios se guardan en `folders.json` al momento.
- Exportar e importar la configuración en JSON (RF-14): exportar escribe un `folders.json` validado; importar valida con las mismas reglas que la carga, muestra un resumen (y qué carpetas dejarían de verse), pide confirmación, guarda antes `folders.json.backup-AAAAMMDDhhmmss` y recrea en el escritorio los `.lnk` de carpeta que falten. También sirve para salir de un `folders.json` dañado sin perderlo.
- Inicio con Windows (RF-13) con la `StartupTask` del paquete (`TukifoldStartup`), con los estados "desactivado por el usuario" y "por directiva" reflejados en Ajustes. Sin identidad de paquete (desarrollo) la opción se muestra deshabilitada con su explicación y no se escribe en el registro.
- Si una app no se puede abrir, una notificación de la bandeja explica por qué (acceso borrado, app desinstalada o error de Windows); cancelar UAC no se trata como error.
- Nombres accesibles (RNF-08): panel con nombre y ayuda, cada app con su posición ("Steam, 1 de 7", `PositionInSet`/`SizeOfSet`), Ajustes con nombres y encabezados de sección, diálogo y bandeja con texto descriptivo.
- Core: `PanelNavigation`, `PanelOpening`, `AccentPalette`/`Rgba` (contraste WCAG), `ConfigurationTransfer` y `StartupOption`, con pruebas. Shell: `PackageIdentity`, `AppLauncher.TryLaunch` con resultado (`AppLaunchResult`) y `Backdrop.SetDarkMode`, con pruebas.
- Paquete MSIX (F5, preparado, sin validar en Windows): `Package.appxmanifest` con identidad provisional, Windows 11, `runFullTrust` como única capacidad, alias de ejecución `tukifold.exe` para el Launcher (aplicación con `AppListEntry="none"`) y `StartupTask` `TukifoldStartup`; proyecto `Tukifold.Package.wapproj` (x64 y ARM64, bundle `.msixupload`, Launcher publicado como NativeAOT en el paso de empaquetado) y logos provisionales. App se compila autocontenida solo al empaquetar.
- Ícono provisional de la app (`Tukifold.ico`, cuadrícula 2×2) como ícono del ejecutable y de la bandeja, en lugar de la letra generada; `tools/assets/generate_provisional_assets.py` regenera logos e ícono.
- Material de Store en `docs/store`: ficha en español e inglés, política de privacidad, justificación de `runFullTrust`, respuestas del cuestionario de edad y checklist de envío ampliada.
- Core: `PackageManifestNames` y pruebas que leen `Package.appxmanifest` y comprueban alias, `TaskId`, capacidades y logos contra el código.
- `docs/test-matrix.md`: matriz de pruebas del MVP (P0–P2) con los resultados de la pasada del 2026-11-10 y las pruebas manuales pendientes.
- Panel: la celda de la carpeta muestra una X (y el tooltip "Cerrar") para indicar que al pulsarla se cierra.
- Preparación para código abierto: `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, plantillas de issues y PR, `CODEOWNERS`, Dependabot (NuGet y Actions contra `dev`) y nota de marca en el README. La CI corre con permisos de solo lectura.

### Changed
- El producto pasa a llamarse **Tukifold** (antes Deskfold, que ya estaba tomado en la Store; ADR 0012): textos, manifiesto, ficha, política de privacidad, proyectos `Tukifold.*`, namespaces, `Tukifold.slnx`, `Documentos\Tukifold`, alias `tukifold.exe`, pipe, tarea de inicio y `TUKIFOLD_LAUNCHER`. Los íconos compuestos cambian de nombre y se regeneran.
- Runtime objetivo de .NET 8 a .NET 10 LTS por fin de soporte de .NET 8 (10/11/2026).
- Panel (F4): la barra de scroll pasa de oculta a una barra fina superpuesta con el color de acento, que no le quita ancho a la última columna; el tema ya no se lee del registro en cada apertura sino de la caché que mantiene `ThemeService`.
- Bandeja (F4): "Ajustes…" es la primera entrada del menú; crear, renombrar, eliminar y restaurar comparten el mismo flujo con la ventana de Ajustes.
- `dotnet test` usa Microsoft.Testing.Platform (`global.json`), requerido por xUnit v3 con el SDK de .NET 10; el comando pasa a `dotnet test --project tests/Tukifold.Core.Tests`.
- El log de cada apertura incluye cuánto tardó la lectura del escritorio y la búsqueda de la celda de la carpeta, para seguir RNF-01 por tramos (#12).
- Abrir una carpeta ya no recorre todos los íconos del escritorio: se localiza su `.lnk` en disco (por GUID, R12) y se le pide a Explorer solo la posición de ese ícono; el recorrido completo queda como respaldo. Se quitó también la lectura del nombre visible de cada ícono, que nadie usaba (#12). El log de apertura pasa a "Folder shortcut found in … ms, desktop read in … ms".
- `--background` vive en `LaunchArguments.BackgroundSwitch` (Core), compartido por App y Launcher; el prefijo `shell:AppsFolder\` queda solo en `AppLauncher`.
- Mover o copiar un acceso a la carpeta, guardar y deshacer si falla el guardado pasa a `StoredFileTransfer` (Core), con pruebas sobre archivos reales (ADR 0008).
- Código: nunca `var` (IDE0008 como error, `EnforceCodeStyleInBuild`) y sin comentarios `//`: su contenido pasó a los `<remarks>` de cada miembro.

### Fixed
- Sacar una app del panel al escritorio la duplicaba cuando Documentos está en OneDrive: Explorer elegía Copiar. Ahora el arrastre solo ofrece Mover (#13).
- Un acceso cuyo programa ya no existe no daba ningún aviso al abrirlo; Windows lo reportaba como "cancelado" y se confundía con un UAC rechazado. Ahora sale la notificación de acceso roto (#14).
- Los accesos rechazados al soltarlos sobre el `.lnk` de la carpeta (carpeta de Tukifold dentro de otra, acceso ya agregado…) solo quedaban en el log; ahora se avisa con una notificación, una por cada soltado. Abrir una carpeta que ya no existe en Tukifold, o con `folders.json` ilegible, también avisa (#15).
- El escritorio quitaba o mostraba tarde los accesos que Tukifold mueve; ahora se notifica a Explorer al moverlos a la carpeta y al restaurarlos (#16).
- Con Documentos en OneDrive, eliminar o restaurar una carpeta dejaba su directorio vacío en `Documentos\Tukifold` (OneDrive lo marca de solo lectura) (#17).
- Justo después de actualizar el paquete, Ajustes podía decir "No se pudo leer el estado del inicio automático"; ahora se reintenta una vez (#17).
- "Acerca de" y el log muestran la versión del paquete instalado en lugar de la del ensamblado (#17).
- Plurales en los textos de importar, eliminar, restaurar y del panel ("1 carpeta con 1 app") (#17).
- Los diálogos de Exportar e Importar se abrían en `C:\Windows\System32`; ahora empiezan en Documentos (#17).
- Dos carpetas creadas con el mismo nombre se veían iguales en Ajustes, la bandeja y el panel; la segunda toma el nombre de su acceso ("Juegos (2)") (#17).
- El aviso de `folders.json` ilegible en Ajustes ahora es legible por lectores de pantalla (título y mensaje) (#18).
- Soltar varios accesos sobre el `.lnk` de la carpeta daba un aviso por archivo (rechazados o copiados del escritorio público) en lugar de uno por soltado: el Launcher los envía de uno en uno y el aviso salía en cada pausa. Ahora se agrupan hasta medio segundo sin resultados nuevos.
- Política de privacidad: los datos de la app están en la carpeta del paquete (`LocalState`), que Windows borra al desinstalar, no en `%LOCALAPPDATA%\Tukifold`; solo `Documentos\Tukifold` queda para borrar a mano.
- El comentario "Non-recursive on purpose" había quedado sobre `DistinctName`; vuelve a `TryDeleteEmptyDirectory`.

## [0.1.0] - pendiente (F0)
### Added
- GridProbe: lectura de posición y espaciado del escritorio.

## [0.2.0] - pendiente (F1)
### Added
- Panel desplegable alineado a la cuadrícula y lanzamiento de apps.

## [0.3.0] - pendiente (F2)
### Added
- Creación de carpetas e ícono compuesto 2×2.

## [0.4.0] - pendiente (F3)
### Added
- Agregar, sacar y reordenar apps; restaurar escritorio.

## [0.5.0] - pendiente (F4)
### Added
- Animación, temas, teclado, Ajustes e inicio con Windows.

## [1.0.0] - pendiente (F5)
### Added
- Primera versión pública en Microsoft Store.
