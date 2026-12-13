# ADRs


Cada fila se copia a `docs/adr/NNNN-titulo.md` cuando se implemente; si una decisión cambia, se agrega un ADR nuevo que reemplaza al anterior en lugar de editarlo.

| ADR | Decisión | Alternativas descartadas | Motivo |
| --- | --- | --- | --- |
| 0001 | La carpeta es un `.lnk` real del escritorio | Ventana propia dibujada sobre el escritorio (modelo Fences) | Windows gestiona cuadrícula, arrastre, auto-organizar y Win+D; una capa propia exige reservar celdas y colgarse de `WorkerW` |
| 0002 | WPF para la UI | WinUI 3, Avalonia | Transparencia por ventana madura y menor fricción de tooling; WinUI 3 limita ventanas sin borde transparentes |
| 0003 | .NET 10 LTS | .NET 8 (pedido original) | .NET 8 termina soporte el 10/11/2026; .NET 10 llega a noviembre de 2028 |
| 0004 | Proceso residente + lanzador NativeAOT | Arrancar WPF en cada apertura | Latencia objetivo < 150 ms |
| 0005 | `.lnk` apuntando al alias de ejecución | Ruta directa a `WindowsApps`, `shell:AppsFolder` | La ruta del alias no cambia entre versiones; `shell:AppsFolder` no admite argumentos |
| 0006 | Posición vía `IFolderView` únicamente | Mensajes `LVM_*` al ListView del escritorio | Interfaz COM documentada; menos expuesta a cambios internos de Explorer |
| 0007 | El panel incluye la celda de la carpeta | Panel adyacente sin cubrir la carpeta | Coincide con el boceto: la carpeta queda en la esquina del panel y sirve como ancla visual |
| 0008 | Accesos movidos a `Documentos\<App>` | Guardarlos en `LocalState` | `LocalState` se borra al desinstalar; el usuario perdería sus accesos |
| 0009 | Doble clic en v1.0 | Hook global para un clic | Sin hooks en v1.0 evita alertas de antivirus y simplifica la certificación |
| 0010 | Sin telemetría en v1.0 | Telemetría anónima opt-out | Política de privacidad más simple; se reconsidera como opt-in en v1.x |
| 0011 | El lanzador llama Win32 con su propio CsWin32 (solo `AllowSetForegroundWindow`) | Referenciar `Tukifold.Shell`, mover la llamada a `Core` | `Shell` engorda el binario NativeAOT; `Core` no puede conocer Windows (R4) |
| 0012 | El producto se llama Tukifold y todo el código usa ese nombre | Mantener Deskfold dentro del código y cambiar solo lo visible | Deskfold ya estaba tomado en la Store; un solo nombre evita confusión entre lo que ve el usuario, las rutas y el código |


## Plantilla (`NNNN-titulo.md`)

```markdown
# NNNN — Título
Estado: Propuesto | Aceptado | Reemplazado por NNNN
Fecha: AAAA-MM-DD

## Contexto
## Decisión
## Alternativas descartadas
## Consecuencias
```
