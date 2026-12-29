# Syncrash: estado y próximos pasos

**v1.0.12 · 29/12/2026.** La [versión experimental](ENTREGA_ACTUAL.md) está pensada para **Steam sin mods**. Community v12 exacto solo admite las órdenes individuales de maldición y protecciones online. Su soporte general sigue pendiente.

## Alcance de 1.0.12.0

Un único EXE con protección de cierres y LAA. Pantalla adaptable con suavizado y reparación de voces son opciones independientes, marcadas por defecto y desactivables. El juego se abre normalmente, también desde `gbr.exe`. Consulta los hashes y el estado de publicación en la [ficha de entrega](ENTREGA_ACTUAL.md), y el alcance y mantenimiento en la [ficha técnica](SALIDA_SALA_EXPERIMENTAL.md).

Voces cubre español, italiano e inglés con WAV sueltos extraídos de los PAK identificados; el cambio de idioma se realiza al reaplicar. Las pruebas históricas y la sesión multijugador de 1.0.4 siguen en su [ficha](CANDIDATO_1.0.4.md): no se atribuyen al nuevo aplicador ni a las voces. No se exigen nuevos análisis antivirus; se mantienen comprobaciones de integridad y funcionamiento.

## Siguiente paso

Contrastar en Windows nativo el EXE de la [ficha de v1.0.12](ENTREGA_ACTUAL.md) con dos compilaciones del proyecto. Ejecutar `tests/run.ps1` con y sin pantalla y repetir la actualización con el paquete anterior. Comprobar especialmente la liberación del icono, las uniones de directorios, los bloqueos y los códigos de [`--check-all`](FUNCIONAMIENTO.md#comprobar-las-protecciones). Repetir la reparación y retirada tras un fallo del parche base con un componente ausente y una copia ajena idéntica en su lugar.

Probar la [pantalla integrada en v1.0.11](../src/Screen/README.md#estabilidad-durante-el-juego) al instalar desde cero y al actualizar desde v1.0.10 en Steam sin mods. Comparar la misma escena con la pantalla original y con la pantalla adaptable activada. Registrar por separado cierres, pérdida de imagen y errores de sincronización. Comprobar el arranque en el menú con y sin detección de monitor, la entrada y salida de partida, el guardado y la recarga. Mantener la resolución interna admitida de 1920×1080. Durante la partida, alternar Alt+Tab, minimización y restauración. Comprobar el retorno del suavizado después de perder el dispositivo y que la salida por GDI conserva la imagen.

Verificar el arranque en Steam sin mods después de aplicar o retirar las opciones y cambiar de idioma. La [ficha de entrega](ENTREGA_ACTUAL.md) separa las pruebas ya realizadas sobre copias de las que requieren abrir el juego. En caso de interrupción, seguir las indicaciones de [pantalla](FUNCIONAMIENTO.md#recuperación-de-pantalla) y [voces](FUNCIONAMIENTO.md#recuperación-de-voces) antes de jugar.

**Protección publicada el 09/10:** la [protección al retirar maldición](MALDICION_EXPERIMENTAL.md) forma parte del flujo normal de `1.0.8`, con actualización desde las bases admitidas y retirada individual exacta. El usuario decidió incluirla mientras se investiga el origen. Sigue pendiente caducidad real, muerte, guardado/carga y continuidad con dos clientes iguales. No corrige el origen del puntero inconsistente.

Se conservan las [seis protecciones de v1.0.9](SALIDA_SALA_EXPERIMENTAL.md). Falta validar salida y reentrada real de sala, emparejamiento y continuidad multijugador. La hipótesis de inicialización online fallida sigue sin demostrar el origen del incidente. No incorpora conexión online automática ni recuperación de desync.

Recopilar feedback de uso normal con versión, idioma, opciones activadas, duración y resultado, también cuando todo funciona. Falta probar guardado y recarga con el filtro final, otras GPU y escalas de pantalla (DPI), y cambios de monitor con el juego abierto.

Ante un incidente, conservar los Logs de ambos antes de volver a abrir el juego y seguir la [guía sencilla](PRUEBAS_SIN_OBSERVADOR.md). El observador es opcional; no se publican datos personales. La investigación extensa queda en `work/`.

## Preparación de conectividad

El [plan de conexión online automática](CONEXION_ONLINE.md) está preparado para una futura casilla opcional, independiente de pantalla y voces. Se conservarán las salas existentes sin nuevos servidores externos. **No hay implementación ni pruebas de red de esta función.** El próximo trabajo es reproducir el fallo de entrada en dos PC e identificar sockets, interfaz y negociación antes de preparar el prototipo de mapeos temporales. La propuesta detalla los pasos, la retirada y las pruebas.

## Investigación posterior

La [evaluación de recuperación de desync](RECUPERACION_DESYNC.md) revisa código, evidencia histórica y cadenas del ejecutable Steam verificado. Hay pistas para investigar; faltan funciones nativas identificadas y una prueba de guardado/restauración común en dos equipos. No se ha implementado ni probado recuperación automática. Esta línea es independiente de conectividad y de corregir causas concretas.

1. Localizar una causa de desync Steam a partir de registros pareados y validar cualquier corrección con ambos clientes iguales.
2. Ampliar compatibilidad de pantalla a partir de incidencias concretas, conservando el modo 1080p que ya funciona.
3. Recoger feedback de voces en los tres idiomas, cambios de idioma, retirada desde la casilla y multijugador. Mapeo, integración, decodificación y pruebas sobre copias están completados; la escucha completa y las partidas siguen pendientes. La publicación experimental no resuelve esas pruebas pendientes. La investigación permanece en `work/` y el estado de entrega en la [ficha pública](ENTREGA_ACTUAL.md).

Las pruebas privadas anteriores de la protección de cierres (incluida la sesión registrada de unos 79 minutos) conservan su fecha y alcance en el historial. No se trasladan a un EXE distinto como si se hubieran repetido.
