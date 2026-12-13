# 0002 — WPF para la UI
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

El panel de Deskfold es una ventana sin borde, transparente y con fondo Acrylic que aparece sobre el escritorio. La ventana de Ajustes necesita controles con estilo Fluent y fondo Mica. Ambas piezas viven en el proceso residente `App.exe` (ADR 0004), así que el framework de UI tiene que cubrir bien la transparencia por ventana.

## Decisión

La interfaz se construye con WPF sobre .NET 10. Para el estilo de Ajustes se usa WPF-UI, y la pantalla de bandeja se resuelve con H.NotifyIcon.Wpf.

## Alternativas descartadas

- WinUI 3. Limita las ventanas sin borde transparentes, que son justo lo que necesita el panel.
- Avalonia. Se descarta porque WPF ofrece menor fricción de tooling y una transparencia por ventana más madura.

## Consecuencias

Positivas:

- La transparencia por ventana y el fondo Acrylic (`DWMWA_SYSTEMBACKDROP_TYPE`) están bien resueltos en WPF.
- WPF-UI aporta controles Fluent y Mica sin escribir plantillas propias.
- CsWin32 genera la interop necesaria para la ventana, así que WPF no añade P/Invoke manual.

Negativas:

- WPF solo corre en Windows, pero el producto ya es solo para Windows 11, así que no es una pérdida real.
- El lanzador no puede usar WPF, porque arrancarlo en cada apertura rompe el objetivo de latencia (ADR 0004). `Launcher` queda sin UI.
- La capa de Core no referencia WPF (regla de arquitectura 2), así que la lógica de layout se mantiene testeable sin Windows.
- No hay riesgos nuevos asociados en `docs/RISKS.md`.
