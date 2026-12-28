# Brisa 0.1.1 · Control de calidad

## Hallazgos

| Riesgo | Reproducción en una carpeta aislada | Corrección |
| --- | --- | --- |
| Alto | Analizar un archivo, renombrarlo y crear otro en la ruta anterior con igual fecha y longitud. La versión 0.1.0 borraba el reemplazo. | Se guarda la identidad al analizar y se compara con el archivo abierto en exclusiva para eliminar. |
| Defensa adicional | La función interna de pertenencia admitía segmentos de directorio padre y flujos alternativos. La interfaz no provee un campo de ruta libre. | Se comprueba la ruta completa antes de procesarla. |
| Medio | Un archivo con varios enlaces físicos figuraba en el espacio recuperable aunque el borrado lo omitía. | Se descarta también durante el análisis. |
| Usabilidad | La ventana quedaba deshabilitada hasta terminar. | Cancelación entre archivos. Cerrar solicita detener el trabajo. |
| Usabilidad | La lectura de programas se hacía en el hilo de la ventana. | Carga asíncrona y descarte de resultados anteriores. |

[Pruebas iniciales fallidas](https://github.com/DiegoAhualli/Brisa/actions/runs/52356490225) · [Primera corrección](https://github.com/DiegoAhualli/Brisa/actions/runs/52356727709)

## Pruebas manuales pendientes

En una máquina virtual descartable, con instantánea y usuario estándar, repetir en Windows 10 y 11 x64.

1. Probar con escalado 100 %, 125 % y 150 %, alto contraste, teclado y lector de pantalla. Verificar botones, foco, filas y textos extensos.
2. Comparar cachés de un perfil de prueba antes y después de cancelar la confirmación. Abrir un navegador y verificar que se omita su caché. Comprobar que cookies, historial y sesiones se conserven.
3. Detener una limpieza extensa, cerrar la ventana durante el proceso y contrastar lo eliminado con el siguiente análisis.
4. Instalar un MSI descartable, cancelar primero su desinstalación y luego completarla. Verificar inventario al volver a entrar. Repetir la búsqueda con una app de la Store.
5. Verificar los destinos de Configuración con equipos administrados y sin administrar. Revisar el mensaje ante restricciones.
6. Medir tiempos y memoria con más de 100.000 archivos y con antivirus activo. La prueba de mil archivos valida cantidad, no rendimiento.

## Propuestas para la siguiente versión

Basadas en la [transcripción del video](https://www.youtube.com/watch?v=wkYgAmIMi50). Son propuestas pendientes.

| Prioridad | Sección | Criterio de aceptación |
| --- | --- | --- |
| 1 | [Arranque](https://www.youtube.com/watch?v=wkYgAmIMi50&t=468s) | Mostrar aplicación, editor, origen y estado. Cambios individuales reversibles. No deshabilitar componentes esenciales automáticamente. |
| 2 | [Rendimiento y procesos](https://www.youtube.com/watch?v=wkYgAmIMi50&t=378s) | Mostrar CPU, memoria y disco con gráficos y procesos ordenables. Mantener las muestras en memoria y detener la actualización al salir. |
| 3 | [Privacidad](https://www.youtube.com/watch?v=wkYgAmIMi50&t=495s) | Diferenciar opcional, obligatorio, administrado y no disponible. Explicar consecuencias y permitir restablecer el estado previo. |
| 4 | [Aplicaciones](https://www.youtube.com/watch?v=wkYgAmIMi50&t=543s) | Unificar MSI, aplicaciones clásicas y paquetes Store, con editor, versión y tamaño si se conoce. |
| 5 | [Apariencia](https://www.youtube.com/watch?v=wkYgAmIMi50&t=709s) | Tema claro, oscuro y del sistema con contraste y navegación por teclado. |

Como mejora propia, priorizar la exclusión individual de archivos desde la vista previa antes de ampliar la lista de carpetas. Dejar el lanzador alternativo y el remapeo de teclas como módulos opcionales para más adelante.
