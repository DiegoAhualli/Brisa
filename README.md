# Brisa
Brisa es una app generada 100% por IA que le permite al usuario optimizar el rendimiento, desinstalar o quitar aplicaciones y visualizar el rendimiento de su computadora con sistema Windows. La app esta siendo desarrollada utilizando CODEX con GPT 6.3 - Astra.

## Estado actual

Limpieza local para Windows 10 y 11 x64. Versión preliminar 0.5.4 en C# y WPF. Sin cuentas, anuncios, pagos, rastreo, servicios en segundo plano ni registros propios. Brisa no incorpora un cliente de red propio. Windows y los desinstaladores tienen sus propias políticas de diagnóstico.

## Seguridad · 0.5.3

La versión 0.5.3 excluye archivos ocultos y cifrados de la limpieza y protege los accesos de inicio con atributos especiales. Privacidad describe el alcance de los cambios. El paquete de GitHub Actions incluye Security.txt con la huella del ejecutable y los resultados del muestreo.

Cada inicio está en **Solo lectura**. Se puede analizar y revisar resultados sin habilitar cambios. Para modificar el equipo usá **Habilitar cambios** en la esquina superior y confirmá la acción individual. Volvé a bloquear al terminar. La limpieza omite archivos cuyo registro de cambios haya variado desde el análisis. Consultá el [alcance de la revisión](docs/Seguridad-0.5.3.md) antes de usar la versión preliminar.

## Íconos · 0.5.1

Aplicaciones, Procesos y Arranque usan la misma columna de nombre e ícono. Brisa consulta recursos locales de Windows, ejecutables, accesos directos y aplicaciones empaquetadas. Cuando no hay una imagen disponible muestra una inicial de color. Las imágenes se conservan en memoria durante la sesión.

## Aplicaciones · 0.5.0

Buscá un nombre o editor, filtrá por tipo y hacé clic en una columna para ordenar. Las fechas, los tamaños estimados y los iconos se muestran cuando hay datos disponibles. La lista combina inscripciones clásicas del Registro con aplicaciones empaquetadas que el shell de Windows expone al usuario. Puede incluir aplicaciones integradas y omitir paquetes, programas portátiles o componentes sin entrada visible.

- Usá Ctrl o Mayús para seleccionar varias aplicaciones. Brisa pide confirmación por cada una. Elegí «No» para omitir una o «Cancelar» para detener la cola. Cancelar no revierte lo ya realizado.
- Para paquetes MSI de equipo con un GUID válido se abre Windows Installer y se espera su resultado. Verificá el nombre del producto en el instalador. Brisa nunca ejecuta las cadenas de desinstalación arbitrarias del Registro.
- Para los demás programas, aceptar copia el nombre al portapapeles y abre Aplicaciones instaladas. Terminá la operación en Windows antes de continuar. El traspaso a Configuración no confirma una desinstalación.
- **Revisar restos** muestra coincidencias exactas en las carpetas Local y Roaming de AppData para nombres gestionados en esta sesión que ya no figuran en el inventario. Actualizá antes de revisar. Pueden ser datos útiles o compartidos. Brisa no los borra.

## Privacidad · 0.4.0

Las tres preferencias locales son el identificador de publicidad, las experiencias personalizadas y el seguimiento de aplicaciones de Inicio. Solo se puede cambiar un valor DWORD existente de 0 o 1 del usuario actual. Si falta el valor, hay una directiva reconocida o falla la lectura, se ofrece la revisión en Windows. El valor del Registro no garantiza el estado efectivo en todas las versiones o equipos administrados.

El botón **Restaurar valor inicial** está disponible durante la sesión. Los cambios de Windows permanecen al cerrar Brisa. Los valores anteriores se guardan solo en memoria. Algunos cambios pueden requerir cerrar sesión. Los demás controles abren Configuración, donde se administra diagnóstico, historial, ubicación, cámara, micrófono, voz, Recall y aplicaciones como Copilot. No se modifican servicios ni directivas. [Diagnóstico de Windows](https://support.microsoft.com/es-es/windows/privacy/diagnostics-feedback-and-privacy-in-windows).

## Procesos y arranque · 0.3.0

La tabla de procesos se actualiza cada tres segundos. CPU requiere dos muestras y se normaliza por procesadores lógicos. RAM corresponde al conjunto de trabajo, que puede incluir páginas compartidas. Filtrá por nombre o PID, pausá o hacé clic en una columna para ordenar. Las filas restringidas pueden omitir métricas.

Primero pedí el cierre normal. Forzar el cierre puede perder trabajo y actúa sobre un solo proceso. Brisa limita ambas operaciones a aplicaciones con ventana de la sesión actual que superan las comprobaciones de identidad, ruta y criticidad. No actúa sobre sí misma ni sobre ejecutables del directorio de Windows salvo el Bloc de notas clásico en Windows o System32. Pausar lista detiene las actualizaciones del monitor. La selección se conserva mientras coincidan PID, inicio, nombre y ruta, y se pierde si el filtro oculta la fila. No ejecutes Brisa como administrador.

Arranque consulta las claves Run y las carpetas de Inicio. El estado del Registro es orientativo. Para las entradas del Registro o del equipo, usá **Configurar en Windows**. Brisa pausa accesos .lnk de Inicio personal moviéndolos a %LOCALAPPDATA%\Brisa\InicioPausado. Al restaurarlos no sobrescribe archivos existentes. No admite carpetas redirigidas. Antes de restaurar verificá que reconocés el acceso directo. Si eliminás Brisa, restaurá antes los accesos que quieras mantener o movelos manualmente desde la carpeta de pausa a shell:startup.

## Resumen y rendimiento · 0.2.0

Al iniciar se muestran nombre del equipo, Windows, procesador y las unidades fijas disponibles. El botón **Analizar equipo** abre Limpieza e inicia una lectura local. El espacio recuperable corresponde al último análisis de la sesión. Confirmá la selección para borrar.

- CPU y RAM se actualizan cada dos segundos. La primera lectura de CPU requiere dos muestras. La memoria corresponde a la disponible para Windows.
- GPU muestra el motor más ocupado según los contadores locales de Windows. El dato es aproximado, puede tardar y aparece como «Sin lectura» cuando el controlador o WMI no lo proporcionan.
- Las unidades fijas se actualizan cada diez segundos. La barra cambia de color al llegar al 90 % de uso.
- Las gráficas conservan hasta 60 segundos en memoria. Pausar congela el panel. Minimizar o cambiar de sección detiene las consultas periódicas. Al reanudar comienza otra serie.

## Primer uso

Si descargaste **Brisa-Windows-x64** desde GitHub Actions, extraé el ZIP y abrí **Brisa.exe**. Para compilar desde el código fuente, seguí estos pasos.


1. Extraé todo el ZIP en una carpeta local con permiso de escritura. Usá una cuenta estándar.
2. Hacé doble clic en **Iniciar.cmd**. Compila con el compilador de .NET Framework 4.8 de Windows y abre la aplicación. No descarga dependencias. Si aparece un error de compilación, conservá el mensaje. El código y el ejecutable no tienen firma digital.
3. En próximos usos podés abrir **bin\Brisa.exe** directamente o crearle un acceso directo. Cerrá Brisa antes de volver a compilar.
4. Probá primero **Analizar equipo**. Marcá una categoría y usá **Ver archivos** para inspeccionar la lista. La selección es por categoría. Si hay algo que querés conservar, desmarcá esa categoría.

## Alcance

- Temporales en %LOCALAPPDATA%\Temp de más de siete días. Pueden incluir recuperaciones de documentos. Revisalos con especial cuidado.
- Cachés de más de 24 horas en D3DSCache, Chrome y Edge (Cache_Data, Code Cache, GPUCache en perfiles Default y Profile), Firefox (cache2\entries). Brisa vuelve a consultar los procesos del navegador durante la limpieza. Cerrá el navegador y evitá abrirlo hasta terminar. Al reconstruir la caché puede haber demoras.
- El tamaño es lógico. La limpieza confirmada es permanente, sin Papelera. Se omiten rutas inaccesibles, archivos bloqueados, enlaces, archivos con varios vínculos y cambios detectados en identidad, tamaño o fecha. Los perfiles redirigidos y rutas largas pueden quedar fuera. No se buscan contraseñas, cookies, historial ni documentos fuera de esas carpetas.

## Desarrollo y pruebas

Ejecutá desde cmd en Windows x64:

    Iniciar.cmd test

Compila la app, prueba el motor en una carpeta temporal aislada y carga la interfaz sin iniciar una limpieza real. Antes de usar con datos importantes, validá en un perfil de prueba la cancelación, el listado de archivos, las páginas de Configuración y la desinstalación de una app descartable. Para quitar Brisa, revisá primero los accesos pausados, cerrala y borrá su carpeta.

## Cambios de 0.1.1

Se recomienda reemplazar la versión 0.1.0. La limpieza verifica la identidad del archivo con el volumen y el índice de archivo antes de marcarlo para borrar. Desde 0.5.2 se contrasta también el momento del último cambio de metadatos. La vista previa es por categoría y el tamaño mostrado es una estimación.

Cancelar interrumpe el análisis o detiene la limpieza entre archivos. Los archivos eliminados antes de cancelar no se recuperan. Al cancelar hay que volver a analizar. El inventario de programas se lee en segundo plano.

Las pruebas automáticas usan una clave temporal con nombre aleatorio en el Registro del usuario, carpetas descartables y perfiles simulados. Cubren exclusiones, tiempos, archivos bloqueados, sustitución después de analizar, enlaces físicos, lectura de mil archivos, cancelación y estados básicos WPF. No ejecutan un desinstalador ni modifican preferencias de Windows.
