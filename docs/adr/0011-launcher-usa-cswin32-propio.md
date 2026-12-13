# 0011 — El lanzador llama Win32 con su propio CsWin32
Estado: Aceptado
Fecha: 2026-11-06

## Contexto

La regla 1 de `CLAUDE.md` dice que `Launcher` solo depende de `Core`, y la regla 3 que todo Win32/COM pasa por `Deskfold.Shell`. Pero R4 exige que el lanzador, que es el proceso que recibe el permiso de primer plano del doble clic, llame `AllowSetForegroundWindow(pidResidente)` antes de enviar la orden. Sin esa llamada, el panel aparece sin foco y `Esc` no funciona.

Referenciar `Deskfold.Shell` desde el lanzador arrastraría todo el interop del escritorio (COM del Shell, íconos, ventanas) a un ejecutable NativeAOT cuyo único trabajo es reenviar un mensaje y salir. Eso va contra la latencia que justifica su existencia (ADR 0004).

## Decisión

`Deskfold.Launcher` referencia `Microsoft.Windows.CsWin32` directamente, con su propio `NativeMethods.txt` limitado a `AllowSetForegroundWindow`. Sigue prohibido `DllImport` a mano. Cualquier otra API de Win32 que necesite el lanzador exige revisar este ADR.

El PID del proceso residente llega en el mensaje `hello` que el servidor envía al aceptar la conexión (`IpcHello` en `IpcProtocol`), así que el lanzador no tiene que buscar el proceso.

## Alternativas descartadas

- **Referenciar `Deskfold.Shell`**: rompe la regla 1 y engorda el binario NativeAOT con interop que no usa.
- **Mover `AllowSetForegroundWindow` a `Core`**: rompe la regla 2 (`Core` no conoce Windows).
- **`GetNamedPipeServerProcessId` en el lanzador**: también es Win32, y además obliga a sacar el handle del pipe; el `hello` resuelve lo mismo con el protocolo que ya existe.
- **No ceder el foco**: el panel no recibiría teclado (R4).

## Consecuencias

- El lanzador sigue siendo compatible con NativeAOT y solo depende de `Core` entre los proyectos de la solución.
- La regla 3 de `CLAUDE.md` tiene una excepción explícita y acotada a una función.
- El protocolo IPC v1 incluye `hello` con PID; quitarlo sería un cambio incompatible (regla 6).
