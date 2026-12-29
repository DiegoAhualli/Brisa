# Brisa 0.5.3 · Comprobaciones en Windows x64

La [prueba previa sobre 0.5.2](https://github.com/DiegoAhualli/Brisa/actions/runs/52602685488) falló en cuatro controles. La [primera corrida corregida](https://github.com/DiegoAhualli/Brisa/actions/runs/52603012863) pasó los cuatro controles. Las pruebas se mantienen en el proyecto.

| Caso | Comportamiento esperado desde 0.5.3 |
| --- | --- |
| Seis combinaciones antiguas de atributos que incluían oculto o cifrado | Omitir esos archivos incluso al volver a validar antes del borrado |
| Acceso de inicio de solo lectura | Conservarlo y deshabilitar su movimiento |
| Carpeta con extensión de ejecutable | Descartarla como origen de iconos |
| Identificador MSI con espacio adicional | Rechazarlo para invocación directa y exigir un GUID canónico entre llaves |

## Reproducción

En una máquina de pruebas Windows x64, desde la raíz del código, ejecutar en PowerShell 7 con los permisos habituales del laboratorio.

```powershell
./tests/Policy.ps1
cmd /c Iniciar.cmd test
if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas' }
./tests/VerifyBuild.ps1
```

- 4.096 nombres con cinco variantes de ruta cada uno. Se prueban coincidencias válidas, prefijos hermanos, componentes ascendentes, flujos alternativos y separadores.
- 256 combinaciones de atributos con tres instantes alrededor del límite. Son casos de lógica, sin cifrar archivos reales.
- Un lote de 1.200 archivos temporales, con 400 recientes, 400 modificados después del análisis y 400 elegibles. Se comprueba el estado final de cada archivo. Otro lote cubre 1.000 archivos y cambios posteriores a la vista previa.
- 256 cambios de ida y vuelta en una clave temporal de HKCU, con comprobación de un valor vecino. Otras pruebas cubren valores faltantes, tipos incorrectos, cambios externos y directivas simuladas. La escritura pide consulta y modificación de valores de la clave existente.
- Las pruebas de interfaz revisan bloqueo, selección, navegación y confirmaciones disponibles. No desinstalan programas ni cierran aplicaciones del usuario.
- El manifiesto pide asInvoker. La aplicación hereda los permisos de quien la abre. Usar una cuenta estándar. Las reglas estáticas cuentan referencias sensibles en el código y pueden omitir llamadas indirectas.
- Se comparan tres preferencias de usuario antes y después de abrir el panel y se muestrean TCP, UDP y procesos hijos directos 12 veces. Pueden pasar inadvertidos eventos breves, otras operaciones y actividad de terceros.

## Verificación de la descarga

Desde la carpeta extraída, ejecutar `Get-FileHash .\\Brisa.exe -Algorithm SHA256` y comparar el resultado con el paso de verificación de la misma compilación de [GitHub Actions](https://github.com/DiegoAhualli/Brisa/actions). Security.txt contiene la misma huella para consulta. Verificar también el origen del ZIP.

La limpieza confirmada es permanente. La restauración de preferencias solo está disponible durante la sesión. El control de accesos directos comprueba rutas y atributos, sin verificar la confianza del destino. Revisarlo antes de restaurar. No se prueba toda carrera posible del sistema de archivos. No hay certificación independiente ni firma de editor. Los resultados antivirus de otras versiones no identifican este binario.
