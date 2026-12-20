# Tukifold

Carpetas de escritorio estilo Android para Windows 11. Un ícono del escritorio se convierte en carpeta: al abrirla se despliega un panel alineado a la cuadrícula del escritorio con las apps agrupadas.

> Estado: código de F0–F4 escrito y compilando, pendiente de validación en Windows; F5 (publicación en Microsoft Store) pendiente. Ninguna fase está cerrada todavía. Nombre provisional.

## Requisitos

- Windows 11
- .NET SDK 10.0.x (`global.json`)
- Visual Studio 2026 con carga "Desarrollo de escritorio .NET" y herramientas MSIX (solo para empaquetar)

## Estructura

| Ruta | Qué es |
| --- | --- |
| `src/Tukifold.Core` | Modelo, layout, persistencia, protocolo IPC. Sin Windows |
| `src/Tukifold.Shell` | Interop Win32/COM con CsWin32 |
| `src/Tukifold.App` | Proceso residente WPF (panel, ajustes, bandeja) |
| `src/Tukifold.Launcher` | Lanzador NativeAOT al que apuntan los `.lnk` |
| `src/Tukifold.Package` | Empaquetado MSIX |
| `tests/` | Pruebas de Core (CI) y de Shell (manuales) |
| `tools/GridProbe` | Prueba de concepto F0 |
| `docs/` | [PRD](docs/PRD.md), [Arquitectura](docs/ARCHITECTURE.md), [Riesgos](docs/RISKS.md), [ADRs](docs/adr/README.md), material de Store |

## Probar F1 en Windows

Sin instalador ni MSIX todavía: el `folders.json` y los accesos directos se crean a mano.

1. **Compilar** App y Launcher (en Windows, desde la raíz del repo):

   ```powershell
   dotnet build src/Tukifold.App
   dotnet build src/Tukifold.Launcher
   ```

2. **Crear los datos de prueba** con PowerShell desde la raíz del repo. Copia el ejemplo [`docs/samples/folders.sample.json`](docs/samples/folders.sample.json) a `%LOCALAPPDATA%\Tukifold\folders.json`, crea el acceso de la app Win32 en `Documentos\Tukifold\Pruebas` (carpeta de almacenamiento, ADR 0008) y el `.lnk` de la carpeta en el escritorio, con destino al Launcher y argumentos `--open {guid}`:

   ```powershell
   $guid     = '{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}'   # el "id" de la carpeta en folders.json
   $launcher = (Resolve-Path .\src\Tukifold.Launcher\bin\Debug\net10.0-windows10.0.22621.0\Launcher.exe).Path
   $shell    = New-Object -ComObject WScript.Shell

   New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\Tukifold" | Out-Null
   Copy-Item .\docs\samples\folders.sample.json "$env:LOCALAPPDATA\Tukifold\folders.json"

   $storage = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Tukifold\Pruebas'
   New-Item -ItemType Directory -Force $storage | Out-Null
   $app = $shell.CreateShortcut((Join-Path $storage 'Consola.lnk'))
   $app.TargetPath = "$env:WINDIR\System32\cmd.exe"
   $app.Save()

   # GetFolderPath('Desktop') resuelve el escritorio real, también si está en OneDrive (R9)
   $folder = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Pruebas.lnk'))
   $folder.TargetPath = $launcher
   $folder.Arguments  = "--open $guid"
   $folder.Save()
   ```

   El nombre del `.lnk` puede cambiarse: la carpeta se encuentra por el GUID de sus argumentos (R12). Con MSIX el destino será el alias de ejecución (R2); en desarrollo apunta al `Launcher.exe` compilado.

3. **Arrancar el proceso residente** y dejarlo en la bandeja (ícono "D"):

   ```powershell
   dotnet run --project src/Tukifold.App -- --background
   ```

   En desarrollo el Launcher no puede arrancar App por su cuenta (busca `App.exe` junto a sí mismo, como quedará en el paquete), así que App debe estar corriendo antes del doble clic.

4. **Doble clic en `Pruebas`** del escritorio: el panel aparece sobre la celda de la carpeta con Consola, Calculadora y Bloc de notas. Clic, Enter o Espacio lanzan la app; Esc, clic fuera o cambiar de ventana lo cierran.

5. **Revisar el log** en `%LOCALAPPDATA%\Tukifold\logs\tukifold-AAAAMMDD.log`. La línea `Panel Pruebas rendered N ms after the open request` es la medición de RNF-01 (meta < 150 ms); cuenta desde que la orden llega al pipe, así que no incluye el arranque del Launcher. Tras editar `folders.json`, usa "Recargar carpetas" en el menú de la bandeja; si el archivo tiene errores se registran en el log y el archivo no se toca.

## Probar F2 en Windows

Ya no hace falta escribir `folders.json` ni el `.lnk` a mano.

1. **Compilar** App y Launcher como en F1. Sin MSIX no existe el alias `tukifold.exe`, así que indica a App dónde está el Launcher compilado (si `Launcher.exe` está junto a `App.exe`, no hace falta):

   ```powershell
   $env:TUKIFOLD_LAUNCHER = (Resolve-Path .\src\Tukifold.Launcher\bin\Debug\net10.0-windows10.0.22621.0\Launcher.exe).Path
   dotnet run --project src/Tukifold.App -- --background
   ```

   La variable debe estar en la misma consola desde la que arranca App. Si no se encuentra ningún Launcher, "Nueva carpeta…" muestra un error y no crea nada.

2. **Crear**: clic derecho en el ícono "D" de la bandeja → "Nueva carpeta…" → escribe "Juegos" → Aceptar. Debe aparecer `Juegos.lnk` en el escritorio con un ícono de cuadro redondeado translúcido y cuatro celdas vacías; repetirlo crea "Juegos (2)". También se crea `Documentos\Tukifold\Juegos` y el ícono en `%LOCALAPPDATA%\Tukifold\icons\{id}-{hash}.ico`. Doble clic en la carpeta abre su panel (vacío hasta agregarle apps, ver F3).

3. **Renombrar**: bandeja → "Carpetas" → "Juegos" → "Renombrar…". Cambian el `.lnk` del escritorio, la carpeta en Documentos y `folders.json`. Renombrar el `.lnk` a mano desde el escritorio también funciona: al reiniciar App o con "Recargar carpetas" se reencuentra por GUID (R12).

4. **Verificar el ícono tras reiniciar Explorer**: Administrador de tareas → "Explorador de Windows" → Reiniciar. El ícono 2×2 debe seguir en el escritorio y el doble clic debe seguir abriendo el panel sin reiniciar App (R5). Para probar la regeneración, cierra App, borra `%LOCALAPPDATA%\Tukifold\icons` y arranca App: el log registra `Composed icon …` y el `.lnk` vuelve a mostrar el ícono (R8).

5. Para ver el 2×2 con apps, agrega ítems a mano a la carpeta en `folders.json` (formato del ejemplo de F1, con el `.lnk` copiado en su carpeta de Documentos), y usa "Recargar carpetas": como el nombre del `.ico` depende de las primeras cuatro apps, se genera uno nuevo, el `.lnk` pasa a usarlo y el anterior se borra.

## Probar F3 en Windows

Arranca App como en F2 (con `TUKIFOLD_LAUNCHER` en desarrollo) y crea una carpeta "Juegos". Ten a mano el log (`%LOCALAPPDATA%\Tukifold\logs`) y `Documentos\Tukifold\Juegos`.

> **R3 sin validar todavía.** La casilla de F0 "soltar archivos sobre un `.lnk` cuyo destino es un alias pasa las rutas" no está hecha. El código ya acepta esas rutas (`--open {guid} <ruta>…` se convierte en órdenes `add`), pero si Explorer no las pasa con el alias de ejecución, la alternativa que funciona siempre es soltar sobre el panel abierto (paso 2).

1. **Agregar soltando sobre la carpeta**: arrastra un acceso directo de tu escritorio sobre el ícono "Juegos" y suéltalo. Desaparece del escritorio, aparece en `Documentos\Tukifold\Juegos` y el ícono 2×2 se actualiza en unos segundos. Prueba también varios a la vez (una sola conexión con varias órdenes `add`), un `.url`, un archivo que no sea acceso directo (se rechaza: `NotAShortcut` en el log) y el propio `.lnk` de otra carpeta de Tukifold (`NestedFolder`).
2. **Agregar soltando sobre el panel abierto**: abre "Juegos" con doble clic, luego arrastra un acceso directo del escritorio al panel. El panel no se cierra al empezar el arrastre (espera a que sueltes el botón); al soltar, la app aparece en el panel y este queda abierto para soltar más. Como el panel ya no es la ventana activa, se cierra con un clic en la celda de la carpeta, o con un clic en el panel y luego fuera o `Esc`. Un clic fuera sin arrastrar lo sigue cerrando.
3. **Escritorio público (R10)**: copia un acceso a `C:\Users\Public\Desktop` (pide permisos de administrador) y arrástralo a la carpeta. Debe **copiarse**: el original sigue en el escritorio y sale una notificación de la bandeja explicándolo.
4. **Sacar**: abre el panel y arrastra una app al escritorio. Vuelve al escritorio, sale del panel y del `folders.json`. Si la sueltas en una ventana que la copia (Ctrl al soltar), la app se queda en la carpeta. Una app de Store no se puede arrastrar fuera.
5. **Reordenar**: arrastra una app a otra celda del panel. El orden se guarda; si cambia alguna de las cuatro primeras, cambia el ícono 2×2 (nuevo `{id}-{hash}.ico` en el log).
6. **Eliminar carpeta**: bandeja → "Carpetas" → "Juegos" → "Eliminar carpeta…" → Sí. Sus accesos vuelven al escritorio con su nombre original (o "Steam (2)" si ya existe), las apps de Store vuelven como acceso a `shell:AppsFolder`, desaparecen el `.lnk` de la carpeta y su `.ico`, y `Documentos\Tukifold\Juegos` se borra solo si quedó vacío. Para ver el caso de fallo, antes de eliminar niega el borrado de un acceso guardado con `icacls "$([Environment]::GetFolderPath('MyDocuments'))\Tukifold\Juegos\Steam.lnk" /deny "${env:USERNAME}:(DE)"`: la carpeta no se elimina, se queda solo con ese acceso y el mensaje dice cuántos fallaron. Deshazlo con `/remove:d $env:USERNAME` y vuelve a eliminar.
7. **Restaurar escritorio**: bandeja → "Restaurar escritorio…" → Sí. Hace lo mismo con todas las carpetas.
8. **Criterio de salida de F3**: con 30 o más accesos en el escritorio (idealmente el de la captura de referencia, 49), haz una lista antes (`Get-ChildItem ([Environment]::GetFolderPath('Desktop')) -Filter *.lnk | Select Name > antes.txt`), repártelos en 3–4 carpetas soltándolos (sobre la carpeta y sobre el panel), reordena y saca algunos, reinicia Explorer y App, y luego "Restaurar escritorio". Repite la lista y compárala con `Compare-Object (gc antes.txt) (gc despues.txt)`: no debe faltar ningún acceso (solo pueden cambiar sufijos " (2)" si había nombres repetidos) y `Documentos\Tukifold` solo debe conservar copias de accesos que siguen en el escritorio público.

### Dónde quedan tus accesos directos (R11, texto para la ficha de Store)

Los accesos que metes en una carpeta se guardan en `Documentos\Tukifold\<Carpeta>`, fuera de la app, para que no se pierdan aunque desinstales Tukifold. Windows no avisa a las apps de la Store cuando se desinstalan, así que Tukifold no puede devolverlos solo: antes de desinstalar usa **"Restaurar escritorio"** en el ícono de la bandeja, que devuelve todos los accesos al escritorio y quita las carpetas. Si ya desinstalaste, tus accesos siguen en `Documentos\Tukifold`; las carpetas que queden en el escritorio se pueden borrar a mano.

## Probar F4 en Windows

Arranca App como en F2 (con `TUKIFOLD_LAUNCHER` en desarrollo) y ten varias carpetas con apps (F3). Criterio de salida de F4: una semana de uso propio sin errores (`[ERR]`) en `%LOCALAPPDATA%\Tukifold\logs`.

1. **Ajustes**: `dotnet run --project src/Tukifold.App` **sin** `--background` abre la ventana de Ajustes (Mica, WPF-UI); con `--background` solo queda la bandeja. También se abre con doble clic en el ícono "D" o con "Ajustes…" del menú. Revisa las cuatro secciones: General (inicio con Windows y tema), Carpetas (renombrar, eliminar, tamaño fijo columnas × filas: abre la carpeta y comprueba el tamaño), Datos (exportar, importar, restaurar escritorio) y Acerca de (versión y enlaces que abren `Documentos\Tukifold` y la carpeta de datos). Cerrar Ajustes no cierra Tukifold.
2. **Inicio con Windows (RF-13)**: en desarrollo el interruptor aparece deshabilitado con la explicación "Disponible al instalar…" y no se escribe nada en `HKCU\…\Run`. Con el MSIX (F5) el `TaskId` debe ser `TukifoldStartup`; prueba activar/desactivar, y desactivarlo en Configuración › Aplicaciones › Inicio: Ajustes debe mostrar "Lo desactivaste en Configuración…" con el enlace.
3. **Exportar/importar (RF-14)**: exporta, edita el JSON a mano (p. ej. cambia un nombre) e impórtalo: pide confirmación con el resumen, deja `folders.json.backup-AAAAMMDDhhmmss` junto a `folders.json` y la carpeta cambia. Importa un archivo inválido (p. ej. `{}` con `"schemaVersion": 99`, o un `storedPath` con `..\`): no cambia nada. Importar en otro usuario/PC crea en el escritorio los `.lnk` de carpeta que falten.
4. **Animación**: el panel crece y aparece (≈140 ms) desde la esquina de la celda de la carpeta, también cuando crece a la izquierda o hacia arriba. Con Configuración › Accesibilidad › Efectos visuales › "Efectos de animación" desactivado, aparece sin animación. La línea `Panel … rendered N ms` del log no debe empeorar respecto de F3 (meta < 150 ms).
5. **Íconos reales**: al abrir una carpeta por primera vez se ven las iniciales y en un instante los íconos de las apps; al reabrirla, los íconos están desde el primer cuadro. Una app con acceso roto se queda con su inicial.
6. **Tema y acento (RF-12)**: con el panel o Ajustes abiertos, cambia Configuración › Personalización › Colores (modo claro/oscuro y color de acento): ambos cambian en vivo. Ajustes › Tema "Claro"/"Oscuro" fuerza el tema del panel y de Ajustes; "Usar el de Windows" vuelve a seguirlo. Con un tema de contraste el panel usa los colores del sistema.
7. **Teclado (RNF-08, RF-16)**: abre un panel y usa flechas (incluida la celda de la carpeta y las celdas vacías, que se saltan), Inicio/Fin, RePág/AvPág en una carpeta con scroll, Tab/Mayús+Tab, Enter/Espacio para lanzar, 1–9 para lanzar la app en esa posición (orden de la carpeta) y Esc. El foco se ve con borde y relleno del color de acento. Suelta un acceso sobre el panel abierto con el foco en una app: el foco se queda en ella.
8. **Scroll**: una carpeta con más apps de las que caben muestra una barra fina sobre el borde derecho que no le quita ancho a la última columna.
9. **Fallo al lanzar**: borra a mano un `.lnk` de `Documentos\Tukifold\<Carpeta>` y haz clic en esa app: aparece una notificación de la bandeja que lo explica. Cancelar el aviso de UAC de una app de administrador no muestra nada.
10. **Narrador** (Ctrl+Win+Entrar): en el panel lee el nombre de la carpeta y su ayuda, y cada app como "Steam, 1 de 7"; en Ajustes, cada interruptor, cuadro y botón tiene nombre.

## Probar F6 en Windows (escritorio en OneDrive)

Si tienes activada en OneDrive la copia de seguridad del Escritorio, el escritorio real no es `C:\Users\<usuario>\Desktop` sino la carpeta de OneDrive (R9). Tukifold siempre resuelve la ruta real con `FOLDERID_Desktop`, así que basta con comprobarlo. No hace falta tocar código.

1. **Comprobar la ruta real** en PowerShell. Debe salir algo como `C:\Users\<usuario>\OneDrive\Escritorio` (el nombre localizado puede variar). Si sale `...\Desktop` del perfil, la redirección no está activa y esta prueba no aplica:

    ```powershell
    $realDesktop = [Environment]::GetFolderPath('Desktop')
    $realDesktop
    Test-Path $realDesktop
    Get-ChildItem $realDesktop -Filter *.lnk | Select-Object -ExpandProperty Name | Sort-Object > antes.txt
    ```

2. **Crear una carpeta** arrancando App como en F2 y usando la bandeja → "Nueva carpeta…" con un nombre de prueba que no uses normalmente, por ejemplo `OneDrive F6`. Comprobaciones:

    ```powershell
    Test-Path (Join-Path $realDesktop 'OneDrive F6.lnk')            # True: está en el escritorio real
    Test-Path (Join-Path "$env:USERPROFILE\Desktop" 'OneDrive F6.lnk')  # False: no debe aparecer ahí
    ```

   El ícono también debe verse en el escritorio y el doble clic debe abrir el panel vacío.

3. **Agregar, sacar y restaurar** (los pasos de F3, resumidos): suelta un acceso directo de prueba sobre la carpeta. Desaparece del escritorio real y aparece en `Documentos\Tukifold\OneDrive F6`. Saca una app arrastrándola desde el panel al escritorio: vuelve al escritorio real, sin duplicado en `Documentos\Tukifold`. Después usa "Eliminar carpeta…" (bandeja → "Carpetas" → "OneDrive F6"):

    ```powershell
    Get-ChildItem $realDesktop -Filter *.lnk | Select-Object -ExpandProperty Name | Sort-Object > despues.txt
    Compare-Object (gc antes.txt) (gc despues.txt)   # sin diferencias; solo puede cambiar un sufijo " (2)"
    ```

   Repite con "Restaurar escritorio…" si la carpeta de prueba sigue existiendo. Limpieza: la carpeta `OneDrive F6` y su `.lnk` deben quedar eliminados.

4. **Revisar el log** en busca de `[ERR]` o `[WRN]`. Sin MSIX está en `%LOCALAPPDATA%\Tukifold\logs\tukifold-*.log`; con el paquete MSIX, en la carpeta de datos que muestra Ajustes → Acerca de (ruta de LocalState):

    ```powershell
    Get-ChildItem "$env:LOCALAPPDATA\Tukifold\logs\tukifold-*.log" -ErrorAction SilentlyContinue |
      Select-String -Pattern '\[(ERR|WRN)\]'
    ```

   Como sonda automática hay una prueba de integración manual: `FolderShortcut_CreatesAndRemovesOnTheRedirectedDesktop` en `tests/Tukifold.Shell.Tests`. Crea un `.lnk` de sonda en el escritorio real, lo lee, y lo borra; se salta sola si el escritorio no está redirigido. Se corre a mano en Windows real con `dotnet test --project tests/Tukifold.Shell.Tests`.

5. **Qué reportar** en el issue: versión de Windows (edición y compilación, por ejemplo con `winver` o `(Get-CimInstance Win32_OperatingSystem).Caption` y `.BuildNumber`), la ruta real del escritorio del paso 1, si el `.lnk` apareció ahí y no en el perfil, si agregar/sacar/restaurar perdió o duplicó algo, y cualquier línea `[ERR]` o `[WRN]` del log.

## Probar F5 en Windows

El paquete MSIX está preparado pero sin validar. Abre `src/Tukifold.Package/Tukifold.Package.wapproj` en Visual Studio (no compila con `dotnet build`), compila `Release|x64` y sigue [`src/Tukifold.Package/README.md`](src/Tukifold.Package/README.md) (qué comprobar del layout) y [`docs/store/submission-checklist.md`](docs/store/submission-checklist.md) (validación del paquete instalado, WACK y envío). Textos de la Store en [`docs/store`](docs/store).

## Contribuir

Lee [CONTRIBUTING.md](CONTRIBUTING.md) y las reglas de trabajo en [CLAUDE.md](CLAUDE.md). Cambios: [CHANGELOG.md](CHANGELOG.md). Fallos de seguridad: [SECURITY.md](SECURITY.md).

## Licencia y marca

El código está bajo [licencia MIT](LICENSE). El nombre "Tukifold" y su ícono no forman parte de esa licencia: un fork que se publique, en la Store o en otro sitio, debe usar otro nombre y otro ícono.
