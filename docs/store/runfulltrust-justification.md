# Justificación de la capacidad `runFullTrust` (R16)

Texto para el campo "Notas para la certificación" / "Capacidades restringidas" del envío en Partner Center. Versión en inglés primero, porque la revisan equipos de certificación de Microsoft; la traducción es para el equipo.

## English (paste into Partner Center)

Tukifold is a Windows 11 desktop utility that turns a desktop icon into an Android-style folder: a real `.lnk` shortcut on the user's desktop opens a panel aligned to the native desktop icon grid. It is a packaged desktop app (WPF, .NET) that must run in full trust (`runFullTrust`) because the feature cannot be built with sandboxed or UWP APIs:

1. **Desktop icon positions and spacing (Shell COM).** To align the panel to the real icon grid, the app queries Explorer's desktop view through `IShellWindows` and `IFolderView` (`GetItemPosition`, `GetSpacing`). These are in-process-to-Explorer shell interfaces that are not available to AppContainer apps.
2. **Writing shortcuts to the user's desktop.** Each folder is a `.lnk` file created in the user's Desktop known folder (`FOLDERID_Desktop`) through `IShellLink`, and its icon is changed with a generated `.ico`. UWP file access cannot write to the Desktop without a broad file-system capability or a user prompt for every file.
3. **Moving shortcuts to Documents.** When the user adds a shortcut to a folder, the app moves it from the Desktop to `Documents\Tukifold\<Folder>` (and copies from the Public desktop), and moves it back on "Restore desktop". Moved files must outlive the app (MSIX uninstall removes package data), so they cannot live in the package's `LocalState`.
4. **Launching other apps.** Clicking an item launches the target `.lnk`/`.url` or Store app (by AppUserModelID) through the shell, as the user would from the desktop.
5. **Inter-process communication.** Two executables are packaged: the resident app and a tiny NativeAOT launcher, exposed through an app execution alias so the desktop shortcuts keep working after updates. They communicate through a named pipe restricted to the current user (`PipeOptions.CurrentUserOnly`), and every message is validated.
6. **Start at sign-in.** The app declares a `desktop:StartupTask` (enabled by default, user-controllable in Windows Settings > Apps > Startup) so the panel opens in under 150 ms.

What the app does not do: it declares no network or other capability besides `runFullTrust`, has no telemetry, installs no global keyboard or mouse hooks, requests no elevation, and sends no data off the device. See the privacy policy.

Alternatives considered: UWP/WinUI packaged apps in an AppContainer cannot call the Shell desktop-view COM interfaces, cannot enumerate and write the Desktop folder without `broadFileSystemAccess` (also restricted and still unable to call the shell view), and cannot host a resident launcher process reachable through an execution alias. Overlaying a custom window over the desktop (no shortcut) would still need full trust for window positioning against the shell and would lose native icon behavior.

## Español (referencia)

Tukifold es una utilidad de escritorio para Windows 11 que convierte un ícono en una carpeta estilo Android: un `.lnk` real abre un panel alineado a la cuadrícula nativa. Necesita `runFullTrust` porque:

1. **Posición y espaciado de los íconos (COM del Shell):** `IShellWindows` + `IFolderView` (`GetItemPosition`, `GetSpacing`) para alinear el panel; no están disponibles en AppContainer.
2. **Escribir accesos en el escritorio:** crea `.lnk` en `FOLDERID_Desktop` con `IShellLink` y les asigna un `.ico` generado; UWP no puede escribir en el escritorio sin capacidades amplias o un diálogo por archivo.
3. **Mover accesos a Documentos:** al agregar un acceso a una carpeta lo mueve a `Documentos\Tukifold\<Carpeta>` (copia desde el escritorio público) y lo devuelve con "Restaurar escritorio"; debe sobrevivir a la desinstalación, por eso no puede vivir en `LocalState`.
4. **Lanzar apps:** abre el `.lnk`/`.url` o la app de Store (AUMID) por el Shell.
5. **IPC:** dos ejecutables (app residente y lanzador NativeAOT con alias de ejecución) hablan por un named pipe `CurrentUserOnly`, con validación de cada mensaje.
6. **Inicio con sesión:** `desktop:StartupTask` activado por defecto, que el usuario controla en Configuración.

No hace: capacidades de red ni otras además de `runFullTrust`, telemetría, hooks globales, elevación ni envío de datos fuera del equipo.

Alternativas descartadas: UWP/WinUI en AppContainer no puede usar las interfaces COM de la vista del escritorio ni escribir el escritorio sin `broadFileSystemAccess` (también restringida y tampoco da acceso a la vista del Shell), ni alojar un lanzador residente con alias; una ventana propia sobre el escritorio (sin `.lnk`) igualmente requeriría plena confianza y perdería el comportamiento nativo de los íconos (ADR 0001).
