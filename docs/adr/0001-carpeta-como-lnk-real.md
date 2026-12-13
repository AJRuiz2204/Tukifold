# 0001 — La carpeta es un .lnk real del escritorio
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Deskfold necesita que cada carpeta aparezca en el escritorio como un ícono que el usuario pueda ubicar, arrastrar y ordenar igual que cualquier otro acceso directo. La alternativa obvia es dibujar una ventana propia sobre el escritorio, como hace Fences. Eso obliga a reservar celdas de la cuadrícula, a localizar los íconos del sistema y a engancharse a `WorkerW`, es decir, a depender de la forma interna del escritorio de Windows.

## Decisión

Cada carpeta de Deskfold es un archivo `.lnk` real en el escritorio del usuario. Windows gestiona la cuadrícula, el arrastre, la organización automática y Win+D. Deskfold solo intercepta el doble clic sobre ese acceso y muestra el panel.

## Alternativas descartadas

- Ventana propia dibujada sobre el escritorio (modelo Fences). Exige reservar celdas, colgarse de `WorkerW` y mantener la posición de los íconos sin ayuda del sistema. Se descarta porque duplica funciones que Windows ya ofrece.

## Consecuencias

Positivas:

- La carpeta se comporta como una celda más: arrastre, auto-organizar y Win+D funcionan sin código propio.
- Deskfold no reserva celdas ni dibuja nada permanente sobre el escritorio.

Negativas:

- El anclaje del panel depende de leer la posición del ícono desde el Shell (ADR 0006; riesgos R1 y R6).
- El usuario puede renombrar o borrar el `.lnk` a mano. Por eso la carpeta se identifica por el GUID de sus argumentos y no por el nombre del archivo (R12).
- Soltar un archivo sobre la carpeta depende de que Explorer pase la ruta al ejecutable del alias. Está pendiente de validar en la fase 0 (R3).
