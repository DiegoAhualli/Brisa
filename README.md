# Brisa
Brisa es una app generada 100% por IA que le permite al usuario optimizar el rendimiento, desinstalar o quitar aplicaciones y visualizar el rendimiento de su computadora con sistema Windows. La app esta siendo desarrollada utilizando CODEX con GPT 6.3 - Astra.

## Estado actual

Limpieza local para Windows 10 y 11 x64. Versión preliminar 0.2.0 en C# y WPF. Sin cuentas, anuncios, pagos, rastreo, servicios en segundo plano ni registros propios. Brisa no hace solicitudes de red. Windows y los desinstaladores tienen sus propias políticas de diagnóstico.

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
- Privacidad abre Configuración para que el usuario administre los datos opcionales y su eliminación. No modifica directivas, servicios, Defender ni Windows Update. [Información de Microsoft](https://support.microsoft.com/es-es/windows/privacy/diagnostics-feedback-and-privacy-in-windows).
- Aplicaciones lee el inventario clásico del Registro. Para MSI de equipo con GUID válido inicia msiexec con confirmación. En otros casos copia el nombre al portapapeles al pulsar el botón y abre Aplicaciones instaladas. Volvé a entrar a la sección para actualizar. El inventario puede ser parcial.

## Desarrollo y pruebas

Ejecutá desde cmd en Windows x64:

    Iniciar.cmd test

Compila la app, prueba el motor en una carpeta temporal aislada y carga la interfaz sin iniciar una limpieza real. Antes de usar con datos importantes, validá en un perfil de prueba la cancelación, el listado de archivos, las páginas de Configuración y la desinstalación de una app descartable. Para quitar Brisa, cerrala y borrá su carpeta.

## Cambios de 0.1.1

Se recomienda reemplazar la versión 0.1.0. La limpieza verifica la identidad del archivo con el volumen y el índice de archivo antes de marcarlo para borrar. No detecta una reescritura en el mismo archivo que conserve también su tamaño y fecha. La vista previa es por categoría y el tamaño mostrado es una estimación.

Cancelar interrumpe el análisis o detiene la limpieza entre archivos. Los archivos eliminados antes de cancelar no se recuperan. Al cancelar hay que volver a analizar. El inventario de programas se lee en segundo plano.

Las pruebas automáticas usan carpetas descartables y perfiles simulados. Cubren exclusiones, tiempos, archivos bloqueados, sustitución después de analizar, enlaces físicos, lectura de mil archivos, cancelación y estados básicos WPF. No ejecutan un desinstalador ni modifican preferencias de Windows.
