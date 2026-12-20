# GridProbe (F0)

Prueba de concepto desechable de la fase 0. Decide si el anclaje del panel a la cuadrícula nativa del escritorio es viable. No referencia `Tukifold.*` y no se publica.

Lee posición y espaciado de los íconos solo con COM documentado (`IShellWindows` → `IShellBrowser` → `IShellView` → `IFolderView`, ADR 0006). No usa mensajes `LVM_*`. El proceso es PerMonitorV2 por `app.manifest` (se aplica antes de cualquier código).

Nota: las interfaces COM del Shell están declaradas a mano (`ShellCom.cs`) y no generadas por CsWin32, porque este código se escribió sin poder compilarlo. Es una excepción solo para esta sonda; `Tukifold.Shell` sí usa CsWin32.

## Cómo correr

```
dotnet run --project tools/GridProbe -- list
dotnet run --project tools/GridProbe -- draw "Papelera de reciclaje" cols=5 rows=3
dotnet run --project tools/GridProbe -- make-alias-lnk notepad.exe "$(Join-Path ([Environment]::GetFolderPath('Desktop')) 'ProbeNotepad.lnk')"
```

- `list` (por defecto): imprime el HWND de `SHELLDLL_DefView`, el espaciado (`GetSpacing`) y, por cada ícono, posición en la vista, posición en pantalla (tras `ClientToScreen`), monitor, DPI efectivo y posición en DIP.
- `draw "<nombre>" [cols=5] [rows=3]`: dibuja un rectángulo rojo topmost y click-through de `cols x rows` celdas, con el ícono en la esquina superior izquierda. Imprime el rectángulo en px y en DIP. Enter en la consola lo cierra. El nombre se busca sin distinguir mayúsculas: primero exacto, luego "contiene".
- `make-alias-lnk <aliasExe> <rutaLnk>`: crea un `.lnk` cuyo destino es `%LOCALAPPDATA%\Microsoft\WindowsApps\<aliasExe>`.

Deja activados "Alinear íconos a la cuadrícula" y los ajustes habituales del escritorio: es el caso real.

## Suposición a validar

`GetItemPosition` devuelve la esquina superior izquierda del ítem en coordenadas de la vista, y `GetSpacing` es el tamaño de la celda. El boceto ancla el panel a la celda del ícono, así que el rectángulo crece a derecha y abajo desde ese punto. Si el borde rojo queda desplazado (por ejemplo medio espaciado), `GetItemPosition` no es la esquina de la celda: anota el desfase en px, porque define el ajuste que necesitará `PanelLayoutCalculator`.

## Checklist manual de F0

Con un ícono elegido (anótalo) y la salida de `list` guardada en cada caso:

- [ ] 100 %: `draw` y el rectángulo cae exacto sobre las celdas
- [ ] 125 %
- [ ] 150 %
- [ ] 175 %
- [ ] 200 %
- [ ] Segundo monitor a la izquierda del principal (coordenadas negativas): `list` muestra `screen px` negativo y `draw` sobre un ícono en ese monitor cae exacto
- [ ] Monitores con escalados distintos entre sí (si los tienes): el DPI mostrado es el del monitor del ícono
- [ ] Cambiar el tamaño de los íconos (Ctrl + rueda) y repetir `draw`: el espaciado se relee y el rectángulo sigue exacto (R15)
- [ ] R3: `make-alias-lnk notepad.exe` en el escritorio, soltar un `.txt` sobre ese `.lnk` y comprobar si Notepad lo abre con el archivo

Después de cada cambio de escalado, cierra sesión si Windows lo pide y vuelve a correr `list`: los valores cambian.

## Qué anotar

Por cada escalado y monitor: DPI reportado, espaciado, posición en vista y en pantalla del ícono elegido, y el desfase observado del borde en px (0 si es exacto). Para R3: si Notepad abre el `.txt` o no, y la versión de Windows 11.

## Criterio de salida

El rectángulo cae exactamente sobre las celdas en todos los escalados probados (100, 125, 150, 175 y 200 %) y con el monitor a la izquierda. Un desfase constante y explicable (por ejemplo el relleno de la celda) se acepta si se puede corregir con una constante; un desfase que cambia con el escalado o el monitor no. Si no se cumple, se replantea el anclaje antes de seguir (riesgo R6: anclar a la celda bajo el cursor).

Si R3 falla (Notepad no recibe el archivo), la alternativa es soltar sobre el panel abierto y un selector "Agregar apps" en Ajustes.
