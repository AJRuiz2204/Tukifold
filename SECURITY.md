# Seguridad

## Versiones con soporte

Solo la última versión publicada en Microsoft Store y la rama `main` reciben correcciones de seguridad.

## Cómo reportar una vulnerabilidad

No abras un issue público. Usa el reporte privado de GitHub: pestaña **Security** del repositorio → **Report a vulnerability**.

Incluye la versión de Tukifold y de Windows, los pasos para reproducirla y qué impacto tiene. Respondo en un plazo de 7 días y te aviso cuando la corrección esté publicada.

## Qué interesa especialmente

- El named pipe entre `Launcher` y `App`: todo lo que llega por él es entrada no confiable (R14).
- El manejo de rutas al agregar, sacar o restaurar accesos directos, y la pérdida de accesos del usuario (ADR 0008).
- Cualquier dato que salga del equipo: Tukifold no debe usar la red (RNF-07, ADR 0010).
