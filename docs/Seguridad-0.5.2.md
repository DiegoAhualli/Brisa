# Brisa 0.5.2 · Revisión de seguridad

Estado preliminar. La revisión de código y las pruebas no certifican ausencia de malware. El reporte de VirusTotal de 0.5.1 corresponde exclusivamente a su hash. La causa de esas alertas no se determinó.

## Alcance y decisiones

- La interfaz arranca en solo lectura. La habilitación es temporal y se confirma con respuesta predeterminada negativa. Volver a bloquear no revierte cambios. Los accesos a Configuración siguen disponibles y Windows gestiona los cambios que hagas allí.
- Se controlan limpieza, cierre de procesos, movimientos de accesos de Inicio, escritura de preferencias y cola de desinstalación tanto en la interfaz como al iniciar cada operación. El bloqueo es una protección de uso, no un aislamiento del sistema operativo. Usar cuenta estándar.
- Antes de borrar se comparan ruta final, identidad, enlaces, tamaño y fechas. Se añadió ChangeTime del sistema de archivos para detectar modificaciones con tamaño y fecha de escritura conservados. Si el dato no está disponible se omite el archivo. No se compara todo el contenido. La eliminación confirmada sigue siendo permanente.
- Los ajustes locales afectan al usuario actual. Restaurar está disponible solo en la sesión. La pausa de un acceso directo lo mueve a una carpeta persistente dentro del perfil. Revisar el destino antes de restaurarlo.
- El inventario lee el Registro, archivos locales, accesos directos y objetos del shell. El cierre forzado puede perder trabajo. Windows Installer recibe un identificador de producto validado. Para otros programas se solicita copiar el nombre al portapapeles y abrir Configuración. Los programas externos tienen sus propios permisos y comunicaciones.
- La revisión estática de src no encontró clientes HTTP, sockets directos ni un servicio de reporte propio. Las llamadas al shell, WMI, el sistema operativo y procesos externos quedan fuera de esa afirmación.

## Verificación

El flujo usa permisos de lectura del repositorio, omite persistir credenciales y fija las acciones por commit. Compila y prueba en un entorno temporal de Windows. La revisión de la rama inicial se encuentra en [Actions 21](https://github.com/DiegoAhualli/Brisa/actions/runs/52377117390).

Para la copia final, verificar el SHA-256 del ejecutable extraído contra el registro del paso de verificación de su propia compilación. Una compilación posterior puede producir bytes distintos. El ZIP tiene otro hash.

    Get-FileHash .\Brisa.exe -Algorithm SHA256
    Get-AuthenticodeSignature .\Brisa.exe

La prueba observa 12 muestras TCP del proceso en la pantalla inicial. No cubre UDP, procesos secundarios, conexiones entre muestras ni otras sesiones. No se instalaron certificados y no se firma el binario. Para distribuir en producción queda pendiente obtener un certificado de firma con identidad verificada y custodia apropiada de la clave.

## Pendiente antes del uso corporativo

Validación independiente en una máquina virtual descartable con perfil estándar. Probar cambios reales sobre datos desechables, revisar actividad de red y archivos durante todas las acciones, evaluar las alertas de cada fabricante y seguir la política de TI. No crear exclusiones en el antivirus.
