# Lista de envío a Microsoft Store (F5)

Expande la checklist de F5 de `docs/PRD.md`. Los pasos con cuenta, Partner Center, WACK y envío son manuales. Marcar aquí al hacerlos; al cerrar la fase, marcar también el PRD y mover la entrada de `CHANGELOG.md` (regla de CLAUDE.md).

## 0. Antes de empaquetar: validaciones de F0–F4 en Windows

El código de F0–F4 compila pero ninguna fase está cerrada. Un paquete sobre código sin validar solo traslada los fallos a la certificación.

- [ ] F0: `dotnet run --project tools/GridProbe` cumple el criterio de salida (rectángulo exacto a 100–200 % y con monitor a la izquierda). Ver `docs/PRD.md`.
- [ ] F1: README, sección "Probar F1 en Windows" (panel < 150 ms, RNF-01).
- [ ] F2: README, "Probar F2 en Windows" (crear, renombrar, reinicio de Explorer, regenerar íconos).
- [ ] F3: README, "Probar F3 en Windows" (soltar, sacar, reordenar, eliminar, restaurar; R3 sigue sin validar con el alias real: se valida en el paso 6).
- [ ] F4: README, "Probar F4 en Windows" (ajustes, exportar/importar, tema, teclado, Narrador; una semana de uso propio sin `[ERR]` en los logs).
- [ ] `dotnet test --project tests/Tukifold.Core.Tests` en verde y `PackageManifestTests` incluidas.

## 1. Nombre de la app

- [ ] Buscar "Tukifold" en <https://apps.microsoft.com> (y variantes: "Desk Fold", "Tukifolder", "Deskflow").
- [ ] Buscar marcas: USPTO (TESS/Trademark Search) y EUIPO (TMview), clase 9 (software) y 42; registrar el resultado en este archivo.
- [ ] Dominio: comprobar `tukifold.app` / `tukifold.com` (opcional pero útil para la URL de privacidad y soporte).
- [ ] Reservar el nombre en Partner Center > Apps y juegos > Nueva app > Producto MSIX o PWA. La reserva dura 3 meses.
- Si el nombre no está libre, revisar alternativas en `docs/PRD.md` (Foldie, Tuki Folders); un cambio de nombre implica un ADR nuevo y tocar manifest, ficha y textos.

## 2. Cuenta de desarrollador

- [ ] Elegir tipo de cuenta: **individual** (gratuita; verificación con documento de identidad y selfie) o **empresa Tukicoders S.A.S. de C.V.** (gratuita; requiere datos de la empresa y verificación). Con Tukicoders el editor que ven los usuarios es la empresa. Decisión pendiente de Alejandro.
- [ ] Completar el perfil: país (El Salvador), correo de contacto, datos fiscales si hay ingresos (la app es gratuita en v1.0).
- [ ] Anotar el nombre visible del editor: sustituye `PublisherDisplayName`.

## 3. Identidad del paquete

Partner Center > la app > Gestión de productos > Identidad del producto.

- [ ] Copiar `Package/Identity/Name`, `Package/Identity/Publisher` (formato `CN=…`) y `Package/Properties/PublisherDisplayName`.
- [ ] Reemplazarlos en `src/Tukifold.Package/Package.appxmanifest` (o en Visual Studio: clic derecho en `Tukifold.Package` > Publicar > Asociar la aplicación con la Store, que lo hace solo).
- [ ] Mantener `Version="x.y.z.0"` (la Store reserva el último número). La versión 1.0 empieza en `1.0.0.0`.
- [ ] No cambiar `Executable`, `Alias`, `TaskId` sin cambiar el código: `PackageManifestTests` lo vigila.
- [ ] Revisar `Description` de VisualElements y, si se quiere, localizar con `ms-resource:` y `.resw` (hoy el manifest usa texto fijo en español).

## 4. Política de privacidad y justificación

- [ ] Publicar `docs/store/privacy-policy.md` en una URL pública (sitio de Tukicoders o GitHub Pages); sustituir el contacto placeholder antes.
- [ ] Pegar esa URL en Propiedades > Política de privacidad.
- [ ] Tener a mano `docs/store/runfulltrust-justification.md` para el campo de capacidades restringidas del envío (R16).

## 5. Ficha y capturas

- [ ] Cargar `listing.es.md` (idioma principal) y `listing.en.md` en Partner Center > Listados de la Store. Incluir el aviso "Dónde quedan tus accesos directos" y "Restaurar escritorio" (R11).
- [ ] Capturas (mínimo 1; recomendadas 4–6, PNG, 1366×768 o mayor, 16:9; hacerlas en Windows 11 con un escritorio de fondo neutro, sin datos personales ni rutas reales). Capturas por idioma o neutras:
  1. Escritorio con 3–4 carpetas y sus íconos 2×2.
  2. Panel abierto desplegado desde la esquina de una carpeta, tema claro.
  3. Mismo panel en tema oscuro con color de acento.
  4. Arrastrando un acceso directo sobre una carpeta (o sobre el panel abierto).
  5. Ajustes (General y Carpetas).
  6. Panel en un escritorio con varios monitores o con escala 150 %.
- [ ] Logos de la ficha: los de `src/Tukifold.Package/Images` son provisionales. Cambiarlos por arte final y volver a generar (README de `Images`). La Store acepta además un ícono de 1080×1080 y arte promocional (opcional).
- [ ] Categoría: Personalización (alternativa Utilidades y herramientas). Precio: gratuita. Mercados: todos los que ofrezca la cuenta.
- [ ] Cuestionario de clasificación por edad con `age-rating.md`.

## 6. Validar el paquete antes de enviar

Hacerlo con el paquete instalado, no solo con `dotnet run`.

- [ ] Antes de sustituir la identidad provisional, ejecutar `.\tools\Build-Installer.ps1 -SignForTesting` y seguir la [guía de firma e instalación de prueba](../../src/Tukifold.Package/README.md#firma-e-instalación-de-prueba). Con la identidad definitiva, usar Visual Studio > Package > Publish > Create App Packages > Sideloading con un certificado cuyo sujeto coincida con el editor.
- [ ] El alias `tukifold.exe` existe en `%LOCALAPPDATA%\Microsoft\WindowsApps` (R2). Probar una carpeta nueva: su `.lnk` debe apuntar a ese alias y abrir el panel; actualizar el paquete a una versión superior y comprobar que la carpeta sigue abriendo.
- [ ] Soltar archivos sobre un `.lnk` cuyo destino es el alias pasa las rutas (R3, casilla de F0 pendiente). Si no, documentar que solo se agrega soltando sobre el panel.
- [ ] Inicio con Windows: Ajustes muestra el interruptor activo y Configuración > Aplicaciones > Inicio lista "Tukifold"; cerrar sesión y entrar arranca el proceso en la bandeja sin abrir Ajustes (R13).
- [ ] `Launcher.exe` y `App.exe` están en la misma carpeta del paquete (el lanzador arranca App si no está corriendo).
- [ ] El `Launcher.exe` es NativeAOT (sin `Launcher.dll` ni `Launcher.runtimeconfig.json` junto a él).
- [ ] Comprobar tamaño del paquete y memoria en reposo (< 60 MB, RNF-02) con el paquete autocontenido.
- [ ] Desinstalar: confirmar que "Restaurar escritorio" antes de desinstalar deja el escritorio como estaba, y que `Documentos\Tukifold` permanece (R11).

## 7. Windows App Certification Kit (WACK)

- [ ] Instalar el Windows SDK (incluye WACK) o usar el que trae Visual Studio al crear el paquete ("Launch Windows App Certification Kit" en el último paso de Create App Packages).
- [ ] Ejecutar sobre el paquete **instalado** (modo "Validate Store App") con el paquete de la plataforma que corresponda, `x64` y, si hay equipo ARM64, también ese: `appcert.exe` o la app "Windows App Cert Kit" > Validate Microsoft Store App > elegir la app instalada.
- [ ] Criterio: resultado global "Passed". Se corrigen todos los fallos; las advertencias se revisan una a una. Atención a: archivos no firmados / binarios nativos (el Launcher AOT), "Supported APIs", "App manifest resources", rendimiento de arranque, y capacidades restringidas (esperado: `runFullTrust` solo se reporta como aviso).
- [ ] Guardar el informe XML/HTML junto al envío.

## 8. Crear el `.msixupload`

- [ ] Compilar con Visual Studio (no `dotnet build`). Antes: `dotnet --version` es 10.0.x y existe la carga de trabajo "Desarrollo de escritorio .NET" con "Herramientas de empaquetado MSIX" y, para ARM64, "MSVC ARM64 build tools".
- [ ] En Visual Studio: clic derecho en `Tukifold.Package` > Publicar > Crear paquetes de aplicación > Microsoft Store con una nueva... (o la app ya asociada) > marcar `x64` y `ARM64`, "Always" para crear bundle > Crear. El destino es `AppPackages\Tukifold.Package_1.0.0.0_Test\*.msixupload`.
- [ ] Revisar que el `.msixupload` contiene el `.msixbundle` con ambos paquetes y símbolos.

## 9. Envío y certificación

- [ ] Partner Center > Envío > Paquetes: subir el `.msixupload`. Comprobar que no hay errores de validación (identidad, versión, capacidades).
- [ ] Rellenar "Notas para la certificación" con: cómo probar (instalar, crear una carpeta desde la bandeja, doble clic en la carpeta), que no hay cuenta ni red, y el texto de `runfulltrust-justification.md`.
- [ ] Disponibilidad: publicación manual o lo antes posible tras la certificación. Fecha de publicación a decidir.
- [ ] Enviar. La certificación suele tardar hasta 3 días hábiles.
- [ ] Si se rechaza: leer el informe de certificación, corregir, subir un paquete con versión superior (`1.0.1.0`) y reenviar; las observaciones y sus causas se anotan en `CHANGELOG.md` y, si es un riesgo nuevo, en `docs/RISKS.md`.
- [ ] Tras publicarse: instalar desde la Store en un equipo limpio y repetir el paso 6; marcar F5 en `docs/PRD.md` y mover la entrada de `CHANGELOG.md` a la fecha real.
