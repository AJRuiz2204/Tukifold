# Riesgos — Tukifold


El riesgo que decide la viabilidad es leer la posición exacta del ícono con DPI y varios monitores; por eso la fase 0 es solo esa prueba. El resto tiene solución conocida.

| # | Problema | Causa | Solución | Fase |
| --- | --- | --- | --- | --- |
| R1 | El panel aparece desplazado del ícono | Coordenadas del Shell relativas a la vista del escritorio, en píxeles físicos; WPF trabaja en DIP | Proceso PerMonitorV2; `ClientToScreen` sobre la ventana `SHELLDLL_DefView`; convertir a DIP con el DPI del monitor de la carpeta. Probar a 100–200 % y con un monitor a la izquierda del principal (coordenadas negativas) | F0 |
| R2 | Los accesos directos de las carpetas se rompen tras actualizar la app | La ruta del ejecutable en `WindowsApps` cambia con cada versión; [usuarios de 1Password reportaron lo mismo](https://1password.community/discussions/1password/shortcut--lnk-does-not-work-after-update/165583) | Apuntar los `.lnk` al alias de ejecución en `%LOCALAPPDATA%\Microsoft\WindowsApps`, cuya ruta no cambia | F0 |
| R3 | Soltar un archivo sobre la carpeta no pasa la ruta | No está confirmado que Explorer pase argumentos cuando el destino del `.lnk` es un alias | Validar en F0. Alternativa: soltar sobre el panel abierto y un selector "Agregar apps" en Ajustes | F0 |
| R4 | El panel no recibe el foco y Esc no funciona | Windows bloquea que un proceso en segundo plano robe el primer plano | `Launcher.exe` recibe el permiso de primer plano del doble clic y llama `AllowSetForegroundWindow(pidResidente)` antes de enviar la orden | F1 |
| R5 | Explorer se reinicia y la app deja de responder | Referencias COM al Shell quedan inválidas | No cachear objetos COM: obtener `IShellWindows` en cada apertura; escuchar `TaskbarCreated` para recrear el ícono de bandeja | F1 |
| R6 | Microsoft cambia la implementación del escritorio | El control interno del escritorio no es una API pública | Usar solo `IFolderView` (COM documentado), nunca mensajes `LVM_*`; si falla, anclar a la celda bajo el cursor | F0 |
| R7 | Panel cortado o debajo de la barra de tareas | Carpeta cerca de un borde o del taskbar | Limitar al área de trabajo del monitor (`MonitorFromPoint` + `rcWork`); si no cabe, reducir filas y habilitar scroll | F1 |
| R8 | El ícono compuesto no se actualiza | Caché de íconos de Explorer | Archivo versionado `{id}-{hash}.ico`, actualizar `IconLocation` del `.lnk` y `SHChangeNotify(SHCNE_UPDATEITEM)` | F2 |
| R9 | El escritorio está en OneDrive | Copia de seguridad de carpetas conocidas | Resolver siempre con `SHGetKnownFolderPath(FOLDERID_Desktop)`, nunca `%USERPROFILE%\Desktop` | F2 |
| R10 | No se puede mover un acceso directo | Está en el escritorio público (`C:\Users\Public\Desktop`) y borrarlo exige administrador | Detectar el origen, copiar en lugar de mover y avisar al usuario | F3 |
| R11 | Al desinstalar quedan carpetas huérfanas en el escritorio | MSIX no tiene hook de desinstalación y [no elimina accesos directos del escritorio](https://www.advancedinstaller.com/handle-desktop-shortcuts-through-msix.html) | Los accesos movidos viven en `Documentos`, fuera del paquete; botón "Restaurar escritorio" en Ajustes; explicarlo en la ficha de Store | F3 |
| R12 | La carpeta se renombra a mano y deja de encontrarse | El usuario edita el nombre del `.lnk` | Identificar la carpeta por el GUID de sus argumentos; si el archivo esperado no existe, buscar el `.lnk` con ese GUID y actualizar el mapeo | F2 |
| R13 | Primera apertura lenta | El proceso residente no está corriendo | `StartupTask` al iniciar sesión; si no está, el lanzador lo arranca y reintenta; medir el arranque en frío | F1 |
| R14 | Otro usuario o proceso envía órdenes al pipe | Named pipe expuesto | `PipeOptions.CurrentUserOnly`; validar que el GUID exista y que las rutas sean archivos `.lnk` o `.url` reales | F1 |
| R15 | El tamaño de celda cambia (Ctrl + rueda) | El usuario cambia el tamaño de íconos | Leer el espaciado en cada apertura; generar el `.ico` en 16, 24, 32, 48, 64 y 256 px | F2 |
| R16 | Rechazo en la certificación de Store | Justificación de `runFullTrust`, falta de política de privacidad o crashes | Texto de justificación listo, página de privacidad, pasar Windows App Certification Kit antes de enviar | F5 |
| R17 | Antivirus marca la app | Hook global de mouse para abrir con un clic | Fuera de v1.0; en v1.x opcional y desactivado por defecto | v1.x |

