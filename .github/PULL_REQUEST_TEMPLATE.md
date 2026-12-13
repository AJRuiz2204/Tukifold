## Qué cambia y por qué

Closes #

## Cómo se probó

<!-- DPI, número de monitores, escritorio en OneDrive o no, si corriste Tukifold.Shell.Tests -->

## Checklist

- [ ] Entrada en `CHANGELOG.md` bajo `[Unreleased]`
- [ ] Prueba en `Tukifold.Core.Tests` si hay lógica nueva en `Core`
- [ ] `dotnet build Tukifold.slnx` sin warnings y `dotnet test --project tests/Tukifold.Core.Tests` en verde
- [ ] ADR nuevo si cambia una decisión de arquitectura
- [ ] Sigue las reglas de [CLAUDE.md](../CLAUDE.md) (sin `var`, solo `///`, Win32 solo vía CsWin32 en `Shell`)
