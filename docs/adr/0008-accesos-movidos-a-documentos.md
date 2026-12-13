# 0008 — Accesos movidos a Documentos\<App>
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Al agregar una aplicación a una carpeta, su acceso directo original sale del escritorio y pasa a formar parte de la carpeta. Hay que decidir dónde vive ese acceso. Si se guarda en `LocalState` del paquete, se borra al desinstalar la app, y el usuario perdería sus accesos y sus carpetas sin aviso. Además, las carpetas y sus `.lnk` quedarían huérfanos en el escritorio (R11).

## Decisión

Los accesos movidos viven en `Documentos\<NombreApp>\<Carpeta>`, fuera del paquete. Esa carpeta no se borra al desinstalar. El escritorio queda limpio porque los accesos salen de él. El botón "Restaurar escritorio" en Ajustes devuelve todos los accesos y borra los `.lnk` de carpetas (`RestoreService`).

## Alternativas descartadas

- Guardarlos en `LocalState`. Esa carpeta se borra al desinstalar el paquete, así que el usuario perdería sus accesos.
- Solo referenciarlos sin moverlos. Deja el escritorio saturado, que es justo el problema que resuelve el producto.

## Consecuencias

Positivas:

- Los accesos sobreviven a la desinstalación.
- El escritorio queda ordenado y el botón de restauración deja una salida clara.
- El botón "Restaurar escritorio" permite devolver los accesos antes de desinstalar, y la ficha de Store explica el procedimiento.

Negativas:

- Mover archivos fuera del escritorio es un cambio que el usuario ve. Hay que explicarlo en la ficha de Store y en la pantalla de Ajustes.
- En el escritorio público (`C:\Users\Public\Desktop`) no se puede mover sin permisos de administrador (R10). Ahí se copia en lugar de mover y se avisa al usuario.
- Nunca se borra un acceso directo del usuario sin dejar una copia en `Documentos` (regla de seguridad del proyecto).
- Si el usuario desinstala sin restaurar, las carpetas quedan en el escritorio como `.lnk` huérfanos (R11). La mitigación es el botón de restauración y la explicación en la Store.
