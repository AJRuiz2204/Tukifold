# 0007 — El panel incluye la celda de la carpeta
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Al abrir una carpeta, el panel tiene que crecer desde ella hacia la esquina libre del escritorio, con celdas alineadas a la cuadrícula. Hay dos formas de colocarlo: que la carpeta quede dentro del panel como primera celda, o que el panel quede adyacente sin cubrirla. El boceto de Alejandro muestra la carpeta en la esquina del panel, sirviendo como ancla visual.

## Decisión

El panel incluye la celda de la carpeta. La carpeta queda en una esquina del panel y sirve como ancla visual, y el resto de las apps se acomoda en las celdas que siguen en la dirección de crecimiento. `PanelLayoutCalculator` calcula esa geometría a partir de la celda de la carpeta, el espaciado, el área de trabajo y el número de apps.

## Alternativas descartadas

- Panel adyacente sin cubrir la carpeta. No coincide con el boceto y pierde la relación visual entre la carpeta y su contenido.

## Consecuencias

Positivas:

- Coincide con el boceto aprobado y mantiene a la carpeta como punto de referencia al abrir.
- La geometría es una función pura, así que se prueba en Core para las cuatro esquinas, los bordes y un monitor pequeño.

Negativas:

- El panel tapa temporalmente los íconos que estén debajo, incluidos otros accesos del escritorio. Es el comportamiento por defecto acordado; la alternativa de buscar otra dirección con menos colisiones queda como posible mejora.
- Si la carpeta está cerca de un borde o de la barra de tareas, el panel puede salirse del área visible. Se limita al `rcWork` del monitor y, si no cabe, se reducen filas y se habilita scroll (R7).
