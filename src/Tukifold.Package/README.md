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

## Firma e instalación de prueba

### 1. Emitir el certificado y firmar el MSIX

Usá PowerShell desde la raíz del repositorio, con tu usuario habitual. Necesitás .NET SDK 10, MSBuild de Visual Studio, las herramientas MSIX, el SDK de Windows 10.0.26100.0 y las herramientas de C++ x64 para NativeAOT.

```powershell
.\tools\Build-Installer.ps1 -SignForTesting
```

El [script](../../tools/Build-Installer.ps1) usa `New-SelfSignedCertificate` para emitir un certificado de firma de código válido por un año. Lo guarda como `Tukifold MSIX - local test` en `Cert:\CurrentUser\My`, con una clave privada no exportable. Si ya existe uno de ese nombre con el mismo editor, vigente y con clave privada, lo reutiliza. Para simular la operación, agregá `-WhatIf`.

El sujeto del certificado debe coincidir con el `Publisher` de [Package.appxmanifest](Package.appxmanifest). El nombre `CN=Deskfold-Provisional` se conserva a propósito ([ADR 0012](../../docs/adr/0012-nombre-tukifold.md)). El script solo permite esta firma con la identidad provisional. Un certificado público antiguo por sí solo no permite firmar.

MSBuild compila en `Release|x64` y usa la huella para seleccionar el certificado de firma. El comando muestra las rutas y los hashes SHA-256 de los dos archivos que necesitás en `artifacts\msix\Tukifold-x64-test\`.

- El `.msix` es el instalador firmado.
- El `.cer` contiene únicamente el certificado público. **Nunca compartas una clave privada ni un archivo `.pfx`.**

### 2. Verificar el certificado y autorizarlo en el equipo de prueba

Copiá ambos archivos a una misma carpeta. Abrí PowerShell en esa carpeta y compará los dos hashes con los que imprimió la compilación. Si otra persona compiló el paquete, pedile esos valores por un canal de confianza independiente de la descarga.

```powershell
Get-FileHash -Path .\*.cer, .\*.msix -Algorithm SHA256 | Format-List Path, Hash
```

**Si alguno difiere o no podés confirmar el origen, detenete.** Al confiar en el certificado, Windows también puede aceptar otros paquetes firmados con esa clave. Solo en un equipo de prueba y tras verificar ambos archivos, abrí PowerShell **como administrador** en la misma carpeta. Ajustá la versión del ejemplo al nombre del archivo que generaste.

```powershell
Import-Certificate -FilePath .\Tukifold.Package_1.0.0.0_x64.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
```

Usá el almacén **Personas de confianza** del equipo local. Evitá el almacén de autoridades raíz. Este paso se hace una vez por equipo y se repite si el certificado cambia, aunque el nombre del editor sea el mismo.

### 3. Instalar con el usuario habitual

Volvé a una consola sin elevar en la misma carpeta. Comprobá que la firma sea válida antes de instalar.

```powershell
$msix = '.\Tukifold.Package_1.0.0.0_x64.msix'
if ((Get-AuthenticodeSignature -LiteralPath $msix).Status -ne 'Valid') {
    throw 'La firma del instalador no es válida o el equipo aún no confía en ella.'
}
Add-AppxPackage -Path $msix
```

También podés abrir el `.msix` con doble clic tras verificar la firma. Abrí Tukifold desde Inicio y seguí las [pruebas del paquete instalado](../../docs/store/submission-checklist.md#6-validar-el-paquete-antes-de-enviar). Antes de desinstalar, usá **Restaurar escritorio** desde la bandeja.

### Distribución pública

Para una descarga pública en GitHub, firmá con un certificado de firma de código de confianza para los equipos de destino y hacé coincidir el editor del manifiesto. Para Microsoft Store, usá la identidad de Partner Center y generá el `.msixupload` según la [lista de envío](../../docs/store/submission-checklist.md). La Store firma el paquete. La versión de Windows sale de `Identity.Version` en el manifiesto y es independiente del tag de Git. Revisala antes de cada release y aumentala para las actualizaciones.

Referencias de Microsoft sobre [emisión del certificado](https://learn.microsoft.com/en-us/windows/msix/package/create-certificate-package-signing), [confianza en el equipo de prueba](https://learn.microsoft.com/en-us/windows/msix/app-installer/troubleshoot-appinstaller-issues) y [opciones de firma para distribución](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview).

## Compilar sin firmar

Para revisar el contenido sin generar certificados, ejecutá `.\tools\Build-Installer.ps1`. La salida queda bajo `artifacts\msix\Tukifold-x64\`. También podés usar MSBuild desde la consola de desarrollador de Visual Studio.

```
MSBuild src/Tukifold.Package/Tukifold.Package.wapproj -restore -p:Configuration=Release -p:Platform=x64 -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly
```

## Launcher NativeAOT

Un `.wapproj` solo recoge la salida de `build` de los proyectos referenciados: no ejecuta `publish`, así que una `ProjectReference` a `Tukifold.Launcher` empaquetaría un `Launcher.exe` dependiente de runtime, no el NativeAOT que pide ADR 0004. Alternativa elegida: el `.wapproj` no referencia a Launcher, sino que un target `PublishTukifoldLauncher` (antes de `BeforeBuild`) ejecuta

```
dotnet publish src/Tukifold.Launcher -c Release -r win-x64|win-arm64 -o artifacts/launcher/<rid>
```

según la plataforma, y añade `artifacts/launcher/<rid>/Launcher.exe` junto a `App.exe` en `Tukifold.App\` dentro del paquete. `/p:SkipLauncherPublish=true` lo omite si ya está publicado (`artifacts/` está en `.gitignore`).

## App autocontenida

MSIX no tiene un paquete compartido del runtime de .NET. `Tukifold.App.csproj` activa `SelfContained` y el `RuntimeIdentifier` solo cuando `Platform` es `x64` o `ARM64` (lo que usa el `.wapproj`); con `dotnet build`/`dotnet run` (AnyCPU) sigue dependiente del runtime.

## Lo que falta validar

Ya comprobado con MSBuild 18 (2026-11-08): compila en `Release|x64`, `MakeAppx` valida el manifest y el layout queda como arriba.

1. Instalar el paquete firmado de prueba (o registrarlo con el Modo de desarrollador) y recorrer `docs/store/submission-checklist.md`, paso 6: alias `tukifold.exe`, inicio con Windows, íconos de carpeta visibles para Explorer (datos en `LocalState`) y arrastrar archivos sobre una carpeta (R3).
2. ARM64: necesita el componente "MSVC ARM64 build tools".
