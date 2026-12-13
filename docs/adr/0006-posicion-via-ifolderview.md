# 0006 — Posición vía IFolderView únicamente
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

El panel tiene que abrirse alineado a la cuadrícula del escritorio, así que Deskfold necesita la posición del ícono de la carpeta y el espaciado de la cuadrícula. Una forma de obtenerlos es enviar mensajes `LVM_*` al ListView interno del escritorio. Ese control no es una API pública y Microsoft puede cambiarlo en cualquier actualización de Explorer (R6).

## Decisión

La posición y el espaciado se leen solo con `IFolderView`, mediante `GetItemPosition` y `GetSpacing`. `DesktopView` es el único punto del código que habla con el Shell para eso, y no guarda estado entre llamadas. Como no se cachean objetos COM (R5), `IShellWindows` se pide en cada apertura.

## Alternativas descartadas

- Mensajes `LVM_*` al ListView del escritorio. Dependen de la implementación interna de Explorer, que puede cambiar sin aviso.

## Consecuencias

Positivas:

- La interfaz COM está documentada y es más estable que los mensajes internos.
- Un único punto de acceso al Shell facilita reemplazarlo si hace falta.
- Las reglas del Shell en `CLAUDE.md` prohíben `LVM_*` de forma explícita.

Negativas:

- Si `IFolderView` falla, el plan de respaldo es anclar el panel a la celda bajo el cursor (R6). Ese respaldo es menos preciso y hay que probarlo aparte.
- Las coordenadas de `IFolderView` son físicas. Hay que convertirlas a DIP con el DPI del monitor de la carpeta y soportar coordenadas negativas en monitores a la izquierda del principal (R1).
- Pedir `IShellWindows` en cada apertura tiene un costo pequeño en cada doble clic, que se mide contra el objetivo de latencia.
