# 0005 — .lnk apuntando al alias de ejecución
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Un paquete MSIX instalado vive en `WindowsApps\<versión>`, y esa ruta cambia con cada actualización. Si un acceso directo apunta ahí, se rompe al actualizar la app. Otros productos ya han reportado el mismo problema (R2). Los accesos del escritorio tienen que sobrevivir a las actualizaciones sin que el usuario haga nada.

## Decisión

Cada `.lnk` de carpeta apunta al alias de ejecución de `Launcher.exe`, que vive en `%LOCALAPPDATA%\Microsoft\WindowsApps`. Esa ruta no cambia entre versiones. Los argumentos del acceso llevan el GUID de la carpeta, por ejemplo `--open {guid}`.

## Alternativas descartadas

- Ruta directa a `WindowsApps`. Se rompe con cada actualización del paquete (R2).
- `shell:AppsFolder`. No admite argumentos, así que no sirve para pasar el GUID de la carpeta.

## Consecuencias

Positivas:

- Los accesos sobreviven a las actualizaciones sin reparación manual.
- El argumento `--open {guid}` identifica la carpeta de forma estable.

Negativas:

- No está confirmado que Explorer pase argumentos cuando el destino del `.lnk` es un alias. El arrastre de archivos para agregar apps depende de eso (R3). Si no funciona, la alternativa es soltar sobre el panel abierto y un selector "Agregar apps" en Ajustes. Se valida en la fase 0.
- Como el GUID viaja en los argumentos y no en el nombre, la carpeta sigue encontrándose aunque el usuario renombre el `.lnk` (R12).
