# Brisa 0.5.4 · Sesión local de QA en Windows

Base de código bbd01c3fa6e707f5b5a92d6d064141e07ad53c1f. La rama agrega este protocolo. Comparar contra esa revisión y registrar cualquier diferencia antes de compilar. No confundir resultados anteriores con los de hoy.

## Primer recorrido

1. Usar Windows nativo en la sesión interactiva de un usuario estándar. Registrar versión de Windows, resolución y RAM sin nombre de host ni usuario. Comprobar git status, versión de Brisa, .NET Framework 4.8 x64 y disponibilidad de control visual. Si hay trabajo local, preservarlo. No instalar herramientas o cambiar permisos automáticamente.
2. Guardar evidencias locales en una carpeta nueva dentro de bin/qa-local/ con fecha y hora. Excluirla de Git. No publicar ni versionar capturas, inventario, rutas personales o registros del equipo. Recortar evidencias a Brisa y ocultar identificadores personales. Si no se puede, usar una descripción.
3. Revisar Iniciar.cmd y tests antes de ejecutar. En un clon limpio, sin otra copia de Brisa en uso en esa carpeta, ejecutar en PowerShell nativo `cmd.exe /d /c "Iniciar.cmd test"`. Comprobar el código de salida y el log. Las pruebas usan archivos y claves temporales propios. Si falla, registrar y diagnosticar antes de abrir el binario. Registrar Get-FileHash de bin/Brisa.exe y su versión. Las recompilaciones pueden variar de hash.
4. Abrir solo la copia recién compilada de bin/Brisa.exe. Mantener Solo lectura. Usar Computer Use con Brisa visible. Si no está disponible, ejecutar las comprobaciones por terminal posibles y marcar la parte visual bloqueada. No intentar saltar controles. Cerrar únicamente la instancia propia al terminar.

## Casos y resultados esperados

- QA-001 y 015. Inicio en solo lectura. Verificar icono, títulos, columnas y botones a ventana maximizada y restaurada, especialmente 1366 × 768. Recorrer las seis vistas. Anotar texto cortado y desplazamiento horizontal.
- QA-002, 007 y 014. Medir por PID de la instancia propia cada 3 s durante 60 s en Resumen y otros 60 s en Procesos. Usar CPU por diferencia de tiempo de procesador respecto del tiempo transcurrido dividida por núcleos lógicos. Separar WorkingSet64 de PrivateMemorySize64. Informar mediana y máximo. Comparar el monitor activo y pausado. Documentar el consumo del propio entorno de prueba por separado. Repetir navegación 10 veces y comprobar si la memoria se estabiliza. No inferir una fuga de una sola medición.
- QA-008. Verificar filtro por PID y persistencia de selección de una fila identificable durante 15 s con la lista activa. Pausar y reanudar. Comprobar bloqueo de ambos botones en solo lectura. No cerrar procesos ajenos.
- QA-009. Comparar recuentos y estados del inicio, sin pausar accesos. El antecedente era 10 entradas en Brisa frente a 16 en Windows. Revisar discrepancias por origen sin asumir duplicados.
- QA-010. En Privacidad distinguir en el código valor ausente, tipo incorrecto, DWORD 2, directiva y error de lectura. No deducir activación de valores ausentes. No tocar preferencias reales.
- QA-011. Buscar por nombre y editor, ordenar por tamaño, seleccionar dos filas con Ctrl y comprobar que Desinstalar permanezca bloqueado. Revisar posibles duplicados de paquete y escritorio. No abrir desinstaladores.
- QA-013. Iniciar Analizar equipo en solo lectura y cancelar antes de terminar si es posible. Confirmar interfaz operativa, sin selección residual. Si finaliza demasiado rápido registrar no reproducido. Repetir sin cancelar, abrir la vista previa y registrar solo cantidad, tiempo y totales, sin borrar.
- QA-016. Muestrear conexiones TCP y endpoints UDP del PID propio. Anotar limitaciones de permisos y muestreo. Confirmar salida del PID tras cierre normal. No subir archivos a servicios externos.

## Pendientes para 0.6

QA-012, desinstalación directa y cola, queda diferida. Tampoco ejecutar limpieza real, cierre forzado, cambios de privacidad o arranque. Usar datos sintéticos para pruebas de escritura. Conservar edición al minimizar y durante la cola. No cambiar Defender, servicios o directivas ni elevar privilegios. La autorización para probar la interfaz no permite operar sobre aplicaciones o datos personales.

## Entrega

Generar informe.md en la carpeta de evidencias. Por caso incluir estado (aprobado, fallido, bloqueado o no ejecutado), pasos, esperado, observado, evidencia, frecuencia y severidad. Separar defectos de propuestas. Priorizar tres mejoras con criterios de aceptación para 0.6.0. Dejar un resumen anonimizado para revisión. En esta primera pasada no modificar el producto, publicar, hacer push ni mezclar ramas.
