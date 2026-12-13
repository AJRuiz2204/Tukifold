# 0010 — Sin telemetría en v1.0
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Deskfold guarda carpetas, accesos y ajustes del usuario, y se publicará en Microsoft Store, que exige una política de privacidad clara (R16). Una telemetría anónima con opción de desactivarla es una alternativa habitual, pero obliga a explicar qué se envía, a cumplir la promesa de no enviarlo cuando el usuario lo desactiva y a mantener un canal de red.

## Decisión

Deskfold v1.0 no tiene telemetría ni capacidades de red. Ningún dato sale del equipo (RNF-07). El manifiesto MSIX no declara capacidades de red. Los logs de Serilog se guardan en `LocalState\logs` y no se envían a ningún sitio.

## Alternativas descartadas

- Telemetría anónima con opción de desactivarla (opt-out). Complica la política de privacidad y la ficha de Store, y exige un canal de red que hoy no se necesita.

## Consecuencias

Positivas:

- La política de privacidad es simple: ningún dato sale del equipo.
- No hay código de red que auditar ni que justificar en la certificación.
- La promesa es verificable en el manifiesto y en el código.

Negativas:

- No hay datos de uso ni de fallos para guiar decisiones de producto. Las decisiones se basan en retroalimentación directa y en los logs locales que el usuario comparta.
- Los crashes en Store pueden ser difíciles de reproducir sin telemetría. El riesgo se controla pasando el Windows App Certification Kit antes de enviar (R16).
- La telemetría opt-in se reconsidera para v1.x. Si se implementa, se documenta en un ADR nuevo que reemplace a este.
