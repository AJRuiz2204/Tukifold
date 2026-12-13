# Cómo contribuir

Gracias por querer ayudar con Tukifold. Antes de abrir un PR lee este archivo y las reglas del proyecto en [CLAUDE.md](CLAUDE.md): son las mismas para personas y agentes.

## Antes de empezar

- Para un cambio grande o una función nueva, abre primero un issue y espera respuesta. Así no trabajas en algo que no encaja con el [PRD](docs/PRD.md) o con un [ADR](docs/adr/README.md).
- Los issues con la etiqueta `good first issue` son buenos para empezar.
- Las preguntas van en Discussions, no en issues.

## Entorno

- Windows 11 y .NET SDK 10.0.x (ver `global.json`).
- Visual Studio 2026 con herramientas MSIX, solo si vas a tocar `src/Tukifold.Package`.

```
dotnet build Tukifold.slnx
dotnet test --project tests/Tukifold.Core.Tests
```

`tests/Tukifold.Shell.Tests` son pruebas de integración: se corren a mano en un Windows real y no en CI. Si tu cambio toca `Tukifold.Shell`, córrelas y di en el PR en qué configuración (DPI, monitores) las probaste.

## Flujo

1. Haz un fork y crea una rama desde `dev`: `feat/...`, `fix/...`, `docs/...` o `chore/...`.
2. Abre el PR contra `dev`. `main` solo recibe merges de `dev` en cada versión.
3. Escribe los commits en el estilo [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `chore:`, `test:`).
4. La CI debe pasar (compilación sin warnings y `Tukifold.Core.Tests`).

## Reglas que más se olvidan

- Todo cambio, también una corrección, lleva su entrada en `CHANGELOG.md` bajo `[Unreleased]`, en el mismo commit.
- La lógica nueva en `Tukifold.Core` lleva prueba en `Tukifold.Core.Tests`.
- Nada de `var`: el tipo siempre es explícito. Solo se permiten comentarios `///`.
- Win32 y COM solo pasan por `Tukifold.Shell` y CsWin32 (`NativeMethods.txt`), nunca con `DllImport` escrito a mano.
- Cambiar una decisión de arquitectura requiere un ADR nuevo. Un ADR aceptado no se edita: se reemplaza.
- No se aceptan telemetría, red ni hooks globales en v1.0 (ADR 0009 y 0010).
- Código, nombres y comentarios en inglés; documentación en español.

## Licencia de las contribuciones

Al enviar un PR aceptas que tu contribución se publique bajo la [licencia MIT](LICENSE) del proyecto.

## Conducta

Este proyecto sigue el [Código de conducta](CODE_OF_CONDUCT.md). Los fallos de seguridad no se reportan en issues públicos: ver [SECURITY.md](SECURITY.md).
