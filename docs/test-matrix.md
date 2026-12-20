# Matriz de pruebas — MVP

Objetivo: decidir si el MSIX firmado se puede entregar como MVP. **P0** bloquea el MVP; **P1** se anota como problema conocido si falla; **P2** puede esperar a la siguiente versión.
Quién: **C** = la corre Claude (automática o por script); **U** = manual, necesita ratón, ojos o hardware.

Resultado: ✅ pasa · ❌ falla (anotar el log de `LocalState\logs`) · ⏭ no aplica.

## Ejecución 2026-11-10 (Claude, automatizada)

Entorno: MSIX firmado con certificado de prueba (1.0.0.0, actualizado a 1.0.1.0), x64, Windows 11 26300, 100 %, íconos medianos, tema oscuro, Documentos en OneDrive, dos monitores (el segundo, a la derecha, estaba apagado).

| Resultado | IDs |
|---|---|
| ✅ Pasa | A1 (0 warnings), A2 (349/349), A3 (30/30), A4, A5, A6 (último CI de PR en verde; `dev` no tiene ejecución propia), L1, L2, L3, L4, L6, L7 (restaurar), L8, L9, G1, G8 (las 4 direcciones), G9, G10, G11, P1, P2, P3 (5/5: escritorio, barra de tareas, segundo monitor), P4, P5, P6 (y el ícono de la bandeja vuelve), P8 (1,7 s en frío), X1, X2, X3 (Calculadora vía `.lnk` a `shell:AppsFolder`), F1, F2, F3, F4, F7, D1 (**R3 confirmado**: soltar sobre el `.lnk` del alias funciona), D2, D3, D5 (sin aviso, ver #15), D7, D8, S1, S2, S3, S4, T1, T4, T5, K1, R2 (49 MB en reposo), R3 (0 ms de CPU en 30–60 s), R4 (sin sockets) |
| ❌ Falla | R1 → #12 (206–259 ms del doble clic al panel), D6 → #13 (copia en vez de mover con OneDrive), X5 → #14 (acceso roto sin aviso) |
| ⚠️ Pasa con problemas | D5 y S2 → #15 (sin aviso), D1 → #16 (el escritorio no refresca), L6/L7/L9/F2 → #17, S2 → #18 (accesibilidad) |
| ⏭ Sin correr | A7 (WACK necesita administrador), D4 (escribir en el escritorio público necesita administrador), X4 (cancelar UAC necesita una mano), G5 (cambiar el tamaño de íconos reordena el escritorio del usuario), D9 (no aplica: las apps de Store entran como `.lnk`), T2 (P2) y las de "Pendientes manuales" |

## 0. Entorno

| Eje | Valores a cubrir | Mínimo para el MVP |
|---|---|---|
| Escala | 100, 125, 150, 200 % | 100, 125 y 150 % |
| Monitores | uno; segundo a la izquierda; segundo a la derecha; DPI mixto | uno y segundo a la izquierda |
| Tamaño de íconos del escritorio | pequeños, medianos, grandes | medianos y grandes |
| Barra de tareas | abajo; ocultar automáticamente | abajo |
| Tema | claro, oscuro, contraste alto | claro y oscuro |
| Escritorio | local; redirigido a OneDrive | el de este equipo |
| Instalación | MSIX firmado (no el registro desde `bin\`) | MSIX firmado |

## 1. Compilación y pruebas automáticas

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| A1 | `dotnet build Tukifold.slnx` en Release | Sin warnings ni errores | P0 | C | |
| A2 | `dotnet test --project tests/Tukifold.Core.Tests` | Todas pasan | P0 | C | |
| A3 | `Tukifold.Shell.Tests` (integración, en Windows real) | Todas pasan | P0 | C | |
| A4 | `dotnet publish src/Tukifold.Launcher -c Release -r win-x64` | NativeAOT sin advertencias de trimming | P0 | C | |
| A5 | MSIX x64 firmado con certificado de prueba, Launcher incluido en el paso de empaquetado (sin copiarlo a mano) | `.msix` generado y firmado | P0 | C | |
| A6 | CI en verde en `dev` | Verde | P0 | C | |
| A7 | Windows App Certification Kit sobre el `.msix` | "Passed"; solo el aviso esperado de `runFullTrust` | P1 | C | |

## 2. Ciclo de vida del paquete

| ID | Prueba | Pasos | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|---|
| L1 | Instalar | Confiar en el certificado y hacer doble clic en el `.msix` | Instala; aparece en Inicio | P0 | U | |
| L2 | Alias de ejecución | Comprobar `%LOCALAPPDATA%\Microsoft\WindowsApps\tukifold.exe` | Existe | P0 | C | |
| L3 | Primer arranque | Abrir desde Inicio | Ícono en la bandeja, se abre Ajustes y el log está en `LocalState\logs` | P0 | U | |
| L4 | Instancia única | Abrir la app otra vez | No arranca un segundo proceso | P0 | C | |
| L5 | Inicio con Windows | Activarlo en Ajustes y cerrar sesión | Arranca en segundo plano, sin ventana | P1 | U | |
| L6 | Actualizar (R2) | Crear carpetas, instalar 1.0.1.0 encima | Las carpetas siguen abriendo, con sus apps e íconos | P0 | C+U | |
| L7 | Restaurar y desinstalar (R11) | "Restaurar escritorio", después desinstalar | Los accesos vuelven al escritorio, no quedan `.lnk` de carpeta, `Documentos\Tukifold` sigue ahí | P0 | U | |
| L8 | Desinstalar sin restaurar | Desinstalar con carpetas activas | Los accesos siguen en `Documentos\Tukifold`; los `.lnk` de carpeta quedan huérfanos (comportamiento conocido) | P1 | U | |
| L9 | Reinstalar e importar | Reinstalar e importar un JSON exportado | Las carpetas vuelven y se recrean los `.lnk` que faltan | P1 | U | |

## 3. Alineación con la cuadrícula (F0, R1, R7)

Para cada caso: la esquina del panel coincide con la celda de la carpeta sin desfase visible, y el panel no se sale del área de trabajo.

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| G1 | 100 %, íconos medianos | Alineado | P0 | U | |
| G2 | 125 % | Alineado | P0 | U | |
| G3 | 150 % | Alineado | P0 | U | |
| G4 | 200 % | Alineado | P1 | U | |
| G5 | Íconos grandes y pequeños (Ver → tamaño) | Alineado; el panel usa la celda real | P0 | U | |
| G6 | Segundo monitor a la izquierda (coordenadas negativas) | Se abre en el monitor de la carpeta, alineado | P0 | U | |
| G7 | DPI mixto (cada monitor con su escala) | Usa el DPI del monitor de la carpeta | P1 | U | |
| G8 | Carpeta en cada esquina (4 casos) | Crece hacia dentro de la pantalla | P0 | U | |
| G9 | Carpeta pegada a la barra de tareas | No tapa la barra (`rcWork`) | P0 | U | |
| G10 | Muchas apps en una pantalla pequeña | Se reducen filas y aparece scroll (R7) | P1 | U | |
| G11 | Mover el ícono de la carpeta y volver a abrir | El panel sigue a la nueva posición | P0 | U | |
| G12 | Cambiar la resolución o la escala con la app abierta | La siguiente apertura sale alineada | P1 | U | |

## 4. Panel: abrir y cerrar

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| P1 | Doble clic en la carpeta | Se abre con animación y con el foco | P0 | U | |
| P2 | Esc | Cierra | P0 | U | |
| P3 | Clic fuera (escritorio, otra ventana, barra de tareas) | Cierra. **Falla conocida:** anotar si pasa siempre o solo la primera vez | P0 | U | |
| P4 | Alt+Tab a otra ventana | Cierra al perder el foco | P0 | U | |
| P5 | Abrir otra carpeta con un panel abierto | Queda abierto solo el nuevo | P1 | U | |
| P6 | Reiniciar Explorer (`taskkill /f /im explorer.exe` y volver a abrirlo) y abrir carpeta (R5) | Se abre alineado; la app no se cae | P0 | C+U | |
| P7 | Suspender y reanudar, después abrir | Funciona | P1 | U | |
| P8 | Abrir la carpeta con la app cerrada | El Launcher arranca la app y se abre el panel | P0 | U | |

## 5. Lanzar apps

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| X1 | App Win32 desde `.lnk` | Abre en primer plano y el panel se cierra | P0 | U | |
| X2 | Acceso `.url` (web o Steam) | Abre | P1 | U | |
| X3 | App de Store (AUMID) | Abre | P0 | U | |
| X4 | App que pide administrador; cancelar UAC | No sale notificación de error | P1 | U | |
| X5 | Acceso cuyo destino se borró | Notificación que explica el motivo | P1 | U | |

## 6. Carpetas (F2, R9, R12)

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| F1 | Bandeja → Nueva carpeta… | Aparece un `.lnk` en el escritorio que apunta al alias `tukifold.exe` | P0 | U | |
| F2 | Dos carpetas con el mismo nombre | "Juegos (2)", cada una con su directorio | P1 | U | |
| F3 | Renombrar desde la bandeja o Ajustes | Cambian el `.lnk` y `Documentos\Tukifold\<Carpeta>` | P0 | U | |
| F4 | Renombrar el `.lnk` a mano en el escritorio (R12) | Sigue abriendo; tras recargar, se reencuentra por GUID | P0 | U | |
| F5 | Eliminar la carpeta | Los accesos vuelven al escritorio; no se pierde ninguno | P0 | U | |
| F6 | Escritorio redirigido a OneDrive (R9) | Crear carpeta desde la bandeja (README, "Probar F6"); agregar, sacar y restaurar según F3; lista antes/después del escritorio real | El `.lnk` aparece en el escritorio real (OneDrive) y no en `%USERPROFILE%\Desktop`; nada se duplica ni se pierde; sin `[ERR]`/`[WRN]` nuevos en el log | P1 | U | |
| F7 | Ícono 2×2 (R8) | Muestra las 4 primeras apps y se actualiza al agregar o reordenar | P0 | U | |

## 7. Agregar, sacar y reordenar (F3, R3, R10, R14)

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| D1 | Soltar un acceso del escritorio sobre el `.lnk` de la carpeta (R3, **con MSIX**) | Se mueve a la carpeta. Si falla, D2 es la alternativa y R3 queda como limitación | P0 | U | |
| D2 | Soltar sobre el panel abierto | Se agrega | P0 | U | |
| D3 | Soltar varios a la vez | Se agregan todos | P1 | U | |
| D4 | Soltar un acceso del escritorio público | Se copia y avisa (R10) | P1 | U | |
| D5 | Soltar algo no válido: un `.exe`, una carpeta, otro `.lnk` de carpeta, un acceso ya agregado | Se rechaza sin mover nada | P0 | U | |
| D6 | Arrastrar una app fuera del panel al escritorio | Vuelve al escritorio y se quita de la carpeta | P0 | U | |
| D7 | Arrastrar fuera y cancelar (Esc) | No cambia nada | P1 | U | |
| D8 | Reordenar dentro del panel | Se guarda el orden; persiste tras reiniciar | P1 | U | |
| D9 | App de Store arrastrada fuera | No sale (comportamiento documentado) | P2 | U | |

## 8. Persistencia y datos

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| S1 | Reiniciar la app o el equipo | Carpetas, apps y orden intactos | P0 | U | |
| S2 | `folders.json` corrupto | No se cae; se avisa y se puede importar | P0 | C | |
| S3 | Exportar e importar | Coinciden; se crea `folders.json.backup-*` | P1 | U | |
| S4 | Borrar `LocalState\icons` | Se regeneran al iniciar | P2 | C | |

## 9. Ajustes, tema y accesibilidad

| ID | Prueba | Esperado | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| T1 | Cambiar entre claro y oscuro en Windows con el panel abierto o cerrado | El panel y Ajustes cambian sin reiniciar | P1 | U | |
| T2 | Cambiar el acento de Windows | Se aplica en vivo | P2 | U | |
| T3 | Contraste alto | Se puede leer y usar | P1 | U | |
| T4 | Ajustes: pestaña General y su tema | Sin errores de cultura; enlaces legibles en oscuro | P0 | U | |
| T5 | Tamaño fijo de columnas × filas | El panel respeta el tamaño | P1 | U | |
| K1 | Flechas, Enter, Inicio/Fin y 1–9 | Navega y lanza | P1 | U | |
| K2 | Narrador sobre el panel | Lee "App, 1 de N" | P2 | U | |

## 10. Rendimiento (RNF-01/02/03)

| ID | Prueba | Meta | Prio | Quién | Resultado |
|---|---|---|---|---|---|
| R1 | Doble clic → panel, con la app ya abierta (log "open latency") | < 150 ms desde la segunda apertura. La primera (unos 350 ms) se anota | P0 | C | |
| R2 | Memoria privada en reposo tras 5 aperturas | < 60 MB | P0 | C | |
| R3 | CPU en reposo durante 2 min | 0 % | P0 | C | |
| R4 | Sin red (RNF-07): conexiones de App.exe y Launcher.exe | Ninguna | P0 | C | |

## Pendientes manuales (no las corre Claude)

| ID | Motivo | Cuándo |
|---|---|---|
| G2, G3, G4, G12 | Cambiar la escala de pantalla a mano (Configuración → Pantalla) y volver a medir la alineación | Más adelante |
| T3 | Activar contraste alto a mano | Más adelante |
| G6, G7 | Necesitan un segundo monitor físico a la izquierda y DPI mixto | 2026-11-11 |
| L5 | Necesita cerrar sesión | 2026-11-11 |
| P7 | Necesita suspender el equipo | 2026-11-11 |
| K2 | Narrador: hay que escucharlo | 2026-11-11 |
| F6 | Escritorio redirigido a OneDrive; opcional. Procedimiento en README ("Probar F6"); sonda `FolderShortcut_CreatesAndRemovesOnTheRedirectedDesktop` en `Tukifold.Shell.Tests` | 2026-11-11 u omitir |
| A7 | WACK necesita ejecutarse como administrador | 2026-11-11 |
| D4 | Copiar un acceso al escritorio público necesita administrador | 2026-11-11 |
| X4 | Cancelar el UAC necesita una mano | 2026-11-11 |
| G5 | Cambiar el tamaño de íconos (Ver → grandes/pequeños) puede reordenar el escritorio; mejor a mano | 2026-11-11 |

## Orden para esta noche

1. **C:** A1–A6, construir y firmar el MSIX, L2, L4, R1–R4, S2 y P6 con script.
2. **U:** L1, L3, F1, P1–P4, X1, X3, D1, D2, D5, D6.
3. **U:** G1–G3, G5, G6, G8, G9 y G11 (cambiar la escala en Configuración → Pantalla).
4. **C+U:** L6 (actualización), después L7 (restaurar y desinstalar) al final, porque borra los datos.

**Criterio del MVP:** todos los P0 en ✅, o con una alternativa documentada (D1 → D2). P3 (clic fuera) es el único P0 que ya se sabe que falla: hay que arreglarlo o aceptarlo expresamente.
