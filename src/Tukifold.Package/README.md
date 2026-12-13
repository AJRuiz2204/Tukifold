# Tukifold.Package

Proyecto de empaquetado MSIX (Windows Application Packaging Project). **No está en `Tukifold.slnx`** y no compila con `dotnet build`: solo con el MSBuild de Visual Studio (carga "Desarrollo de escritorio .NET" + "Herramientas de empaquetado MSIX"; para ARM64, "MSVC ARM64 build tools"). Se abre con `File > Open > Project` y se agrega a una solución local si hace falta; añadirlo a `Tukifold.slnx` rompería `dotnet build Tukifold.slnx` (CLAUDE.md).

## Qué contiene

- `Package.appxmanifest`: identidad **provisional** (se reemplaza con la de Partner Center), Windows 11 (22000+), una `Application` "App" con `desktop:StartupTask` `TukifoldStartup`, una `Application` "Launcher" con `AppListEntry="none"` y el alias `tukifold.exe` (R2, ADR 0005), y como única capacidad `runFullTrust` (RNF-07, ADR 0010).
- `Images/`: logos provisionales.
- Plataformas: x64 y ARM64 (sin x86: `Tukifold.Shell` genera CsWin32 para x64/ARM64). Bundle (`.msixupload`) con ambas.

## Cómo queda el paquete

```
Tukifold.App\App.exe, App.dll, Tukifold.*.dll, runtime autocontenido …   <- proyecto de entrada (Tukifold.App)
Tukifold.App\Launcher.exe                                                 <- NativeAOT, mismo directorio
Images\…
```

El `.wapproj` coloca la salida del proyecto de entrada en una subcarpeta con su nombre (comprobado con MSBuild 18 / Visual Studio 2026), así que el manifest usa `Executable="Tukifold.App\App.exe"` y `Launcher.exe` se agrega en esa misma carpeta: `Launcher` arranca el proceso residente buscando `App.exe` junto a sí mismo (`WindowsLaunchEnvironment`).

Compilar desde la línea de comandos (sin firmar, para revisar el layout):

```
MSBuild src/Tukifold.Package/Tukifold.Package.wapproj -restore -p:Configuration=Release -p:Platform=x64 -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly
```

## Launcher NativeAOT

Un `.wapproj` solo recoge la salida de `build` de los proyectos referenciados: no ejecuta `publish`, así que una `ProjectReference` a `Tukifold.Launcher` empaquetaría un `Launcher.exe` dependiente de runtime, no el NativeAOT que pide ADR 0004. Alternativa elegida: el `.wapproj` no referencia a Launcher, sino que un target `PublishTukifoldLauncher` (antes de `BeforeBuild`) ejecuta

```
dotnet publish src/Tukifold.Launcher -c Release -r win-x64|win-arm64 -o artifacts/launcher/<rid>
```

según la plataforma, y añade `artifacts/launcher/<rid>/Launcher.exe` como contenido en la raíz del paquete. `/p:SkipLauncherPublish=true` lo omite si ya está publicado (`artifacts/` está en `.gitignore`).

## App autocontenida

MSIX no tiene un paquete compartido del runtime de .NET. `Tukifold.App.csproj` activa `SelfContained` y el `RuntimeIdentifier` solo cuando `Platform` es `x64` o `ARM64` (lo que usa el `.wapproj`); con `dotnet build`/`dotnet run` (AnyCPU) sigue dependiente del runtime.

## Lo que falta validar

Ya comprobado con MSBuild 18 (2026-11-08): compila en `Release|x64`, `MakeAppx` valida el manifest y el layout queda como arriba.

1. Instalar el paquete firmado de prueba (o registrarlo con el Modo de desarrollador) y recorrer `docs/store/submission-checklist.md`, paso 6: alias `tukifold.exe`, inicio con Windows, íconos de carpeta visibles para Explorer (datos en `LocalState`) y arrastrar archivos sobre una carpeta (R3).
2. ARM64: necesita el componente "MSVC ARM64 build tools".
