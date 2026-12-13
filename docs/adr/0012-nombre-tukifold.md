# 0012 — El producto se llama Tukifold y todo el código usa ese nombre
Estado: Aceptado
Fecha: 2026-11-10

## Contexto

"Deskfold" era el nombre de trabajo (PRD, sección de marca). Al reservarlo en Partner Center el 2026-11-10, ya estaba tomado. "Tukifold" estaba disponible: une la familia de marcas Tukicoders con "fold" y sigue describiendo la función.

El nombre aparece en lo que ve el usuario (textos, ficha, manifiesto, `Documentos\<App>`, el alias de ejecución) y en el código (proyectos, namespaces, nombre del pipe, mutex, variable de entorno del lanzador).

## Decisión

Todo pasa a llamarse Tukifold: textos, manifiesto, ficha, política de privacidad, proyectos `Tukifold.*`, namespaces, solución `Tukifold.slnx`, `Documentos\Tukifold`, alias `tukifold.exe`, pipe `Tukifold.Ipc`, `TukifoldStartup`, `TUKIFOLD_LAUNCHER` y el prefijo de versión de los íconos compuestos.

Los ADR 0001–0011 no se editan (regla del proyecto): donde dicen Deskfold, léase Tukifold.

El `Publisher` del manifiesto sigue siendo `CN=Deskfold-Provisional` mientras se firme con el certificado de prueba, que tiene ese sujeto; lo sustituye la identidad que asigna Partner Center.

## Alternativas descartadas

- Cambiar solo lo visible y dejar Deskfold en el código: diff menor, pero dos nombres para la misma cosa en rutas, logs y búsquedas.
- Seguir con Deskfold con otro subtítulo: la Store no permite dos productos con el mismo nombre reservado.

## Consecuencias

- No hay usuarios publicados, así que no hay migración en la app. Un equipo de desarrollo con datos de Deskfold los mueve a mano: `Documentos\Deskfold` a `Documentos\Tukifold`, `folders.json` al `LocalState` del paquete nuevo, y los `.lnk` de carpeta apuntando al alias `tukifold.exe`.
- La identidad del paquete cambia, así que un paquete de Deskfold instalado se desinstala y el nuevo se instala aparte.
- Los íconos compuestos cambian de nombre (el prefijo de versión forma parte del hash) y se regeneran solos.
- El repositorio de GitHub puede renombrarse aparte; GitHub redirige el nombre anterior.
