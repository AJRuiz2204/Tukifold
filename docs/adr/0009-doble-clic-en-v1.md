# 0009 — Doble clic en v1.0
Estado: Aceptado
Fecha: 2026-11-02

## Contexto

Las carpetas del escritorio se abren con doble clic, que es el comportamiento nativo de Windows. Para abrir el panel con un solo clic, como en Android, haría falta un hook global de mouse que observe toda la actividad del sistema. Los hooks globales son una señal que muchos antivirus marcan como sospechosa (R17), y complican la certificación de la Store (R16).

## Decisión

En v1.0 la apertura es con doble clic, que es el comportamiento que el usuario ya conoce en el escritorio. No hay hooks globales de mouse ni de teclado en esta versión.

## Alternativas descartadas

- Hook global de mouse para abrir con un clic. Es la alternativa de mayor comodidad, pero trae alertas de antivirus y más revisión en la certificación. Se pospone a v1.x como opción avanzada y desactivada por defecto.

## Consecuencias

Positivas:

- Menos probabilidad de falsos positivos de antivirus, que es el riesgo R17.
- La certificación de Store es más simple, porque no hay un hook global que justificar.
- El comportamiento coincide con el resto del escritorio, sin una convención nueva que aprender.

Negativas:

- La experiencia es menos cómoda que un solo clic. Es posible que algunos usuarios esperen el comportamiento de Android y lo consideren un retroceso.
- La opción de un clic queda diferida a v1.x y, si se implementa, tendrá que volver a pasar por el análisis de antivirus y de certificación.
