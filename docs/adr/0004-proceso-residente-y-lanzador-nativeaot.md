# 0004 — Proceso residente y lanzador NativeAOT
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Un doble clic sobre una carpeta tiene que mostrar el panel en menos de 150 ms (RNF-01). Arrancar una aplicación WPF en frío en cada apertura tarda cientos de milisegundos, así que no alcanza el objetivo. Al mismo tiempo, Explorer lanza el acceso directo del escritorio de forma inmediata y solo necesita un ejecutable que reciba la orden.

## Decisión

Hay dos ejecutables. `App.exe` es un proceso WPF residente que hace todo el trabajo. `Launcher.exe` es un lanzador NativeAOT sin UI al que apuntan los `.lnk`. El lanzador se conecta al named pipe del usuario actual, envía `{"cmd":"open","id":"…"}` y termina. Si el proceso residente no está corriendo, el lanzador lo inicia y reintenta.

## Alternativas descartadas

- Arrancar WPF en cada apertura. Supera el objetivo de latencia por mucho, porque el costo de arranque es el que se quiere evitar.

## Consecuencias

Positivas:

- El tiempo de apertura queda dominado por el envío del mensaje por el pipe, no por el arranque de la UI.
- `Launcher` es pequeño y no necesita WPF ni la biblioteca de UI.

Negativas:

- El proceso residente ocupa memoria en reposo. La meta es menos de 60 MB (RNF-02) y 0 % de CPU sin polling (RNF-03). Cualquier timer o bucle de sondeo necesita justificarse.
- Si el proceso no está corriendo, la primera apertura es lenta. Se mitiga con `StartupTask` al iniciar sesión (riesgo R13).
- `Launcher` debe seguir siendo compatible con NativeAOT: sin reflexión y con JSON solo por source generator (regla de arquitectura 5).
- `IpcProtocol` es un contrato compartido. Cambiarlo rompe la compatibilidad entre ambos ejecutables, por eso cada mensaje lleva versión (regla 6).
- El pipe es una superficie de entrada. Se protege con `PipeOptions.CurrentUserOnly` y validación en `IpcServer` (R14).
