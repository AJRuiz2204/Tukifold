# Arquitectura — Tukifold


Un paquete MSIX con dos ejecutables: `App.exe`, un proceso residente en WPF que hace todo el trabajo, y `Launcher.exe`, un lanzador nativo mínimo al que apuntan los accesos directos del escritorio.

```
Explorer ──doble clic──▶ Launcher.exe (NativeAOT, sin UI)
                            │ named pipe (CurrentUserOnly)
                            ▼
                  App.exe (WPF residente)
           IpcServer → FolderService → LayoutEngine → PanelWindow
                            │
                  Tukifold.Shell (IFolderView, IShellLinkW, íconos, lanzamiento)
```

El lanzador existe por latencia: arrancar WPF en frío en cada doble clic tarda cientos de milisegundos, mientras que un ejecutable NativeAOT sin UI solo reenvía la orden al proceso que ya está en memoria y termina.

## Stack

| Capa | Tecnología | Motivo |
| --- | --- | --- |
| Runtime | .NET 10 LTS, C# 14 | Soporte hasta noviembre de 2028; .NET 8 termina el 10/11/2026 |
| UI | WPF | Ventanas sin borde y transparentes maduras; en WinUI 3 la transparencia por ventana es más limitada |
| Estilo de Ajustes | WPF-UI (lepoco) | Controles Fluent y fondo Mica en WPF. Sus diccionarios se cargan en la ventana de Ajustes, no en la aplicación: sus estilos implícitos no tocan el panel y se liberan al cerrarla (RNF-02) |
| Interop Win32/COM | Microsoft.Windows.CsWin32 | Genera P/Invoke y COM tipados; compatible con NativeAOT |
| Bandeja del sistema | H.NotifyIcon.Wpf | Ícono de bandeja con menú contextual |
| MVVM | CommunityToolkit.Mvvm | Generadores de código, sin reflexión |
| Persistencia | System.Text.Json con source generators | Rápido y compatible con recorte |
| Logs | Serilog + sink de archivo | Rotación diaria en `LocalState\logs` |
| Lanzador | Consola .NET 10 con NativeAOT, subsistema Windows | Arranque mínimo, sin ventana de consola |
| Empaquetado | MSIX con Windows Application Packaging Project | Requisito de Store; la Store firma el paquete |
| Pruebas | xUnit | Motor de layout y modelo 100 % testeables sin Windows real |
| CI | GitHub Actions `windows-latest` | Build, pruebas y artefacto `.msixupload` |

## Flujo de apertura

1. El usuario hace doble clic en `Juegos.lnk`. Su destino es el alias de ejecución del paquete con `--open {guid}`.
2. Explorer lanza `Launcher.exe`, que se conecta al named pipe del usuario actual, envía `{"cmd":"open","id":"…"}` y termina. Si el proceso residente no está corriendo, lo inicia y reintenta.
3. `IpcServer` valida el mensaje (GUID existente, origen del mismo usuario) y lo pasa al servicio de carpetas.
4. `LayoutEngine` pide al Shell la posición del ícono (`IFolderView::GetItemPosition`) y el espaciado de la cuadrícula (`IFolderView::GetSpacing`), los convierte a coordenadas de pantalla y al DPI del monitor. Si el Shell no responde, usa la celda bajo el cursor.
5. Calcula columnas × filas y la dirección de crecimiento dentro del área de trabajo del monitor (sin la barra de tareas).
6. `PanelWindow` se posiciona, aplica el fondo Acrylic (`DWMWA_SYSTEMBACKDROP_TYPE`), se muestra, toma el foco y anima la apertura desde la celda de la carpeta (si Windows tiene las animaciones activas). Después del primer cuadro carga los íconos reales de las apps en un hilo STA de fondo.
7. Un clic en una app ejecuta `ShellExecuteEx` sobre su `.lnk` guardado, o `shell:AppsFolder\{AUMID}` para apps de Store, y el panel se cierra.

**Agregar arrastrando:** al soltar un archivo sobre un `.lnk` cuyo destino es un ejecutable, Explorer lanza ese ejecutable con la ruta soltada como argumento. El lanzador reenvía `--add {guid} "<ruta>"`, el servicio mueve el acceso directo a la carpeta de almacenamiento y regenera el ícono compuesto. Este comportamiento con un alias de ejecución como destino se valida en la fase 0.

## Modelo de datos

```json
{
  "schemaVersion": 1,
  "folders": [
    {
      "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f",
      "name": "Juegos",
      "shortcutFile": "Juegos.lnk",
      "storageDirectory": "Juegos",
      "layout": { "mode": "auto", "columns": 5, "rows": 3 },
      "items": [
        { "id": "a1", "kind": "win32", "displayName": "Steam", "storedPath": "Steam.lnk" },
        { "id": "a2", "kind": "packaged", "displayName": "Xbox", "aumid": "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App" }
      ]
    }
  ],
  "settings": { "openMode": "doubleClick", "startWithWindows": true, "theme": "system" }
}
```

| Dato | Ubicación | Se borra al desinstalar |
| --- | --- | --- |
| `folders.json`, logs | `LocalState` del paquete | Sí |
| Íconos compuestos `{id}-{hash}.ico` | `LocalState\icons` | Sí |
| Accesos directos movidos | `Documentos\<NombreApp>\<Carpeta>` | No, a propósito |
| `.lnk` de cada carpeta | Escritorio del usuario (ruta real vía `FOLDERID_Desktop`) | No; ver riesgos |

## Manifiesto MSIX

- `runFullTrust`: capacidad restringida necesaria para COM del Shell y escritura en el escritorio; requiere justificación en el envío.
- `uap3:AppExecutionAlias` para `Launcher.exe`: ruta estable en `%LOCALAPPDATA%\Microsoft\WindowsApps` que sobrevive a las actualizaciones.
- `desktop:StartupTask`: inicio con Windows controlado por el usuario desde Configuración.
- Sin capacidades de red en v1.0.


## Estructura de archivos

Cinco proyectos con dependencias en una sola dirección: `Core` no conoce Windows, `Shell` envuelve Win32/COM, y `App` y `Launcher` los consumen. El prefijo `Tukifold` es provisional hasta cerrar el nombre.

```
tukifold/
├─ .github/workflows/ci.yml          # build, pruebas, artefacto .msixupload
├─ docs/
│  ├─ PRD.md
│  ├─ ARCHITECTURE.md
│  ├─ RISKS.md
│  ├─ adr/                           # 0001-wpf-sobre-winui3.md, …
│  └─ store/                         # ficha es/en, privacidad, justificación runFullTrust, capturas
├─ src/
│  ├─ Tukifold.Core/                 # sin dependencias de Windows, 100 % testeable
│  │  ├─ Models/                     # Folder.cs, FolderItem.cs, AppSettings.cs, LayoutSpec.cs
│  │  ├─ Layout/                     # GridGeometry.cs, PanelLayoutCalculator.cs, GrowDirection.cs
│  │  ├─ Persistence/                # FolderStore.cs, JsonContext.cs (source generator), Migrations.cs
│  │  ├─ Icons/                      # IcoWriter.cs (.ico con PNG), IconFileName.cs ({id}-{hash}.ico)
│  │  ├─ Packaging/                  # LauncherLocator.cs (alias de ejecución y destino del .lnk)
│  │  └─ Ipc/                        # IpcMessage.cs, IpcProtocol.cs
│  ├─ Tukifold.Shell/                # interop con CsWin32
│  │  ├─ NativeMethods.txt           # lista de APIs que genera CsWin32
│  │  ├─ Desktop/                    # DesktopView.cs (IShellWindows → IFolderView), DesktopItemLocator.cs, MonitorInfo.cs
│  │  ├─ Shortcuts/                  # ShortcutService.cs (IShellLinkW), KnownFolders.cs
│  │  ├─ Icons/                      # IconExtractor.cs (IShellItemImageFactory), ShellNotify.cs (SHChangeNotify)
│  │  ├─ Launch/                     # AppLauncher.cs, AppsFolderEnumerator.cs (apps de Store)
│  │  └─ Windowing/                  # Backdrop.cs (Acrylic), Foreground.cs
│  ├─ Tukifold.App/                  # WPF, proceso residente
│  │  ├─ Program.cs                  # instancia única con Mutex
│  │  ├─ App.xaml / App.xaml.cs
│  │  ├─ app.manifest                # PerMonitorV2
│  │  ├─ Ipc/IpcServer.cs
│  │  ├─ Panel/                      # PanelWindow.xaml, PanelViewModel.cs, PanelAnimator.cs
│  │  ├─ Settings/                   # SettingsWindow.xaml, SettingsViewModel.cs, FolderSettingsRow.cs
│  │  ├─ Icons/IconComposer.cs       # cuadrícula 2×2 con imaging de WPF (Shell no usa WPF)
│  │  ├─ Dialogs/FolderNameDialog.xaml
│  │  ├─ Tray/TrayIconHost.cs
│  │  ├─ Services/                   # FolderService.cs (+ .Items.cs, .Restore.cs, .Settings.cs), FolderCommands.cs, StartupService.cs, ThemeService.cs
│  │  └─ Themes/Panel.xaml
│  ├─ Tukifold.Launcher/             # WinExe, PublishAot=true, sin UI
│  │  └─ Program.cs
│  └─ Tukifold.Package/              # MSIX
│     ├─ Package.appxmanifest        # runFullTrust, AppExecutionAlias, StartupTask
│     ├─ Images/                     # logos de Store en todas las escalas
│     └─ Tukifold.Package.wapproj
├─ tests/
│  ├─ Tukifold.Core.Tests/           # PanelLayoutCalculatorTests, FolderStoreTests, IpcProtocolTests
│  └─ Tukifold.Shell.Tests/          # integración, se corren a mano en Windows real
├─ tools/GridProbe/                  # prueba de concepto de la fase 0
├─ Directory.Build.props             # net10.0-windows10.0.22621.0, Nullable, TreatWarningsAsErrors
├─ Directory.Packages.props          # versiones de paquetes centralizadas
├─ global.json                       # fija el SDK 10.0.x
├─ Tukifold.slnx
├─ CHANGELOG.md
└─ README.md
```

| Archivo clave | Responsabilidad |
| --- | --- |
| `PanelLayoutCalculator.cs` | Dada la celda de la carpeta, el espaciado, el área de trabajo y N apps, devuelve columnas, filas, dirección y rectángulo. Función pura; el núcleo de las pruebas |
| `DesktopView.cs` | Único punto que habla con el Shell para posición y espaciado; sin estado entre llamadas |
| `IconComposer.cs` | Dibuja la cuadrícula 2×2 de miniaturas y escribe el `.ico` multi-resolución |
| `IpcProtocol.cs` | Formato de mensajes compartido por `App` y `Launcher`; versión incluida en cada mensaje |
| `FolderService.Restore.cs` | Devuelve todos los accesos al escritorio y borra los `.lnk` de carpetas ("Eliminar carpeta", "Restaurar escritorio") |
| `Package.appxmanifest` | Identidad, capacidades y extensiones del paquete |

