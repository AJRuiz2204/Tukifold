# Tukifold — reglas del proyecto

Utilidad para Windows 11: carpetas de escritorio estilo Android. Un `.lnk` real en el escritorio abre un panel alineado a la cuadrícula nativa. Publicación en Microsoft Store (MSIX). Nombre "Tukifold" (ADR 0012; antes Deskfold). Proyectos, namespaces y rutas usan Tukifold.

- Producto y requisitos: `docs/PRD.md` (IDs RF-xx / RNF-xx)
- Arquitectura y estructura: `docs/ARCHITECTURE.md`
- Riesgos y su solución: `docs/RISKS.md` (IDs R1–R17)
- Decisiones: `docs/adr/README.md` (ADR 0001–0012)

## Estado actual

**Fase F0 — prueba de concepto de la cuadrícula.** Todavía no hay código. Lo primero es `tools/GridProbe`; no se escribe nada en `src/` hasta cumplir el criterio de salida de F0 (rectángulo exacto sobre las celdas a 100–200 % y con monitor a la izquierda). Si F0 falla, se replantea el anclaje antes de seguir.

## Stack (no cambiar sin ADR)

.NET 10 LTS (`global.json`), C# 14, WPF, WPF-UI, CsWin32, H.NotifyIcon.Wpf, CommunityToolkit.Mvvm, System.Text.Json con source generators, Serilog, xUnit v3. Versiones solo en `Directory.Packages.props`.

## Comandos

```
dotnet build Tukifold.slnx
dotnet test --project tests/Tukifold.Core.Tests
dotnet run --project tools/GridProbe
dotnet publish src/Tukifold.Launcher -c Release -r win-x64   # NativeAOT
```

El `.wapproj` de `src/Tukifold.Package` solo compila con MSBuild de Visual Studio, no con `dotnet build`.

## Reglas de arquitectura

1. Dependencias en una sola dirección: `Core` ← `Shell` ← `App`; `Launcher` solo usa `Core`. Nunca al revés.
2. `Tukifold.Core` no referencia Windows (TFM `net10.0`, sin P/Invoke, sin WPF). Toda lógica de layout, modelo, persistencia y protocolo IPC vive ahí y es pura.
3. Todo Win32/COM pasa por `Tukifold.Shell` y se genera con CsWin32 (`NativeMethods.txt`). Nada de `DllImport` a mano. Única excepción: `Launcher` llama `AllowSetForegroundWindow` con su propio CsWin32 (ADR 0011).
4. `DesktopView` es el único punto que habla con el Shell para posición y espaciado, y no guarda estado entre llamadas.
5. `Launcher` debe seguir siendo compatible con NativeAOT: sin reflexión, sin WPF, JSON solo con source generator.
6. `IpcProtocol` es el contrato compartido App ↔ Launcher; cada mensaje lleva versión. Cambiarlo es cambio incompatible.

## Reglas del Shell (vienen de los riesgos, no son opcionales)

- Posición y espaciado solo vía `IFolderView` (`GetItemPosition`, `GetSpacing`). Prohibido `LVM_*` (R6, ADR 0006).
- No cachear objetos COM del Shell: pedir `IShellWindows` en cada apertura (R5).
- Coordenadas: proceso PerMonitorV2; `ClientToScreen` sobre `SHELLDLL_DefView`; convertir a DIP con el DPI del monitor de la carpeta; soportar coordenadas negativas (R1).
- Escritorio siempre con `SHGetKnownFolderPath(FOLDERID_Desktop)`, nunca `%USERPROFILE%\Desktop` (R9).
- Los `.lnk` de carpeta apuntan al alias de ejecución en `%LOCALAPPDATA%\Microsoft\WindowsApps`, nunca a `WindowsApps\<versión>` (R2, ADR 0005).
- Identificar carpetas por el GUID de los argumentos del `.lnk`, no por el nombre del archivo (R12).
- Panel limitado al `rcWork` del monitor; si no cabe, reducir filas y hacer scroll (R7).
- Escritorio público: copiar, no mover, y avisar (R10).

## Seguridad y privacidad

- Named pipe con `PipeOptions.CurrentUserOnly`. Validar en `IpcServer`: GUID existente y rutas que sean `.lnk` o `.url` reales (R14). Todo lo que llega por el pipe es entrada no confiable.
- Sin telemetría ni capacidades de red en v1.0 (RNF-07, ADR 0010). Ningún dato sale del equipo.
- Sin hooks globales de mouse/teclado en v1.0 (ADR 0009).
- Nunca borrar accesos directos del usuario sin dejar copia: los movidos viven en `Documentos\<App>\<Carpeta>` (ADR 0008).

## Rendimiento (metas medibles)

Doble clic → panel < 150 ms con proceso residente (RNF-01) · < 60 MB en reposo (RNF-02) · 0 % CPU en reposo, sin polling (RNF-03). Cualquier timer o bucle de sondeo necesita justificación.

## Convenciones

- Código, nombres y comentarios de código en inglés; documentación en español.
- Namespaces file-scoped, `Nullable` activo, warnings como errores (`Directory.Build.props`).
- Solo comentarios de documentación XML (`///`). Nada de `//` ni `/* */`. El *por qué* va en `<summary>`/`<remarks>` del miembro, en el commit o en un ADR. Atajos con límite conocido: `/// <remarks>shortcut: <límite>, <cuándo mejorarlo></remarks>`.
- Nunca `var`: siempre el tipo explícito en la declaración. Se permite `new()` con tipo destino (`List<string> items = new();`).
- Lógica nueva en `Core` lleva prueba en `Tukifold.Core.Tests`. `PanelLayoutCalculator` se prueba para las cuatro esquinas, bordes y monitor pequeño.
- `Tukifold.Shell.Tests` son de integración: se corren a mano en Windows real, no en CI.

## Flujo de trabajo

- Trabajar por fases (F0–F5 en `docs/PRD.md`); al cerrar una fase marcar sus casillas y mover su entrada en `CHANGELOG.md` de "pendiente" a fecha real.
- Siempre documentar en `CHANGELOG.md` bajo `[Unreleased]` (Keep a Changelog + SemVer): todo cambio, incluidas correcciones (`### Fixed`), en el mismo commit que el cambio.
- Una decisión de arquitectura nueva o revertida = ADR nuevo en `docs/adr/NNNN-titulo.md`. Nunca editar un ADR aceptado; se reemplaza.
- Un riesgo nuevo se agrega a `docs/RISKS.md` con ID `R<n>` y fase.
