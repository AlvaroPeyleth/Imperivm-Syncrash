# Syncrash: estado y próximos pasos

**v1.0.9 publicada · 13/10/2026:** incluye las [protecciones de salida de sala y emparejamiento](SALIDA_SALA_EXPERIMENTAL.md). Entrega experimental disponible; [hashes y comprobaciones](ENTREGA_ACTUAL.md).

**13/10/2026.** v1.0.9 está publicada para **Steam vanilla**. **Sigue siendo experimental.** Community v12 exacto solo admite las órdenes individuales de maldición y protecciones online; su soporte general sigue pendiente.

## Versión 1.0.9.0 publicada

Un único EXE con protección de cierres y LAA. Pantalla adaptable con suavizado y reparación de voces son opciones independientes, marcadas por defecto y desactivables. El juego se abre normalmente, también desde `gbr.exe`. Consulta los hashes y el estado de publicación en la [ficha de entrega](ENTREGA_ACTUAL.md), y el alcance y mantenimiento en la [ficha técnica](SALIDA_SALA_EXPERIMENTAL.md).

Voces cubre español, italiano e inglés con WAV sueltos extraídos de los PAK identificados; el cambio de idioma se realiza al reaplicar. Las pruebas históricas y la sesión multijugador de 1.0.4 siguen en su [ficha](CANDIDATO_1.0.4.md): no se atribuyen al nuevo aplicador ni a las voces. No se exigen nuevos análisis antivirus; se mantienen comprobaciones de integridad y funcionamiento.

## Siguiente paso

Antes de distribuir los [cambios en desarrollo](FUNCIONAMIENTO.md#cambios-en-desarrollo-desde-v109), comprobar en copias aisladas de Steam la detección en varias bibliotecas, la retirada y reinstalación de pantalla y el cambio de voces español → inglés → español tras una interrupción. Conservar los archivos de terceros y comprobar que el juego arranca. Las pruebas sintéticas no sustituyen esa validación.

**Protección publicada el 09/10:** la [protección al retirar maldición](MALDICION_EXPERIMENTAL.md) forma parte del flujo normal de `1.0.8`, con actualización desde las bases admitidas y retirada individual exacta. El usuario decidió incluirla mientras se investiga el origen. Sigue pendiente caducidad real, muerte, guardado/carga y continuidad con dos clientes iguales. No corrige el origen del puntero inconsistente.

La [v1.0.9](SALIDA_SALA_EXPERIMENTAL.md) reúne seis protecciones y conserva las casillas de pantalla y voces. Falta validar salida y reentrada real de sala, emparejamiento y continuidad multijugador. La hipótesis de inicialización online fallida sigue sin demostrar el origen del incidente. No incorpora conexión online automática ni recuperación de desync.

Recopilar feedback de uso normal con versión, idioma, opciones activadas, duración y resultado, también cuando todo funciona. Falta probar guardado y recarga con el filtro final, otras GPU y escalas de pantalla (DPI), y cambios de monitor con el juego abierto.

Ante un incidente, conservar los Logs de ambos antes de volver a abrir el juego y seguir la [guía sencilla](PRUEBAS_SIN_OBSERVADOR.md). El observador es opcional; no se publican datos personales. La investigación extensa queda en `work/`.

## Preparación de conectividad

El [plan de conexión online automática](CONEXION_ONLINE.md) está preparado para una futura casilla opcional, independiente de pantalla y voces. Se conservarán las salas existentes sin nuevos servidores externos. **No hay implementación ni pruebas de red de esta función.** El próximo trabajo es reproducir el fallo de entrada en dos PC e identificar sockets, interfaz y negociación antes de preparar el prototipo de mapeos temporales. La propuesta detalla los pasos, la retirada y las pruebas. La entrega 1.0.9 no incluye esta función.

## Investigación posterior

La [evaluación de recuperación de desync](RECUPERACION_DESYNC.md) revisa código, evidencia histórica y cadenas del ejecutable Steam verificado. Hay pistas para investigar; faltan funciones nativas identificadas y una prueba de guardado/restauración común en dos equipos. No se ha implementado ni probado recuperación automática. Esta línea es independiente de conectividad y de corregir causas concretas.

1. Localizar una causa de desync Steam a partir de registros pareados y validar cualquier corrección con ambos clientes iguales.
2. Ampliar compatibilidad de pantalla a partir de incidencias concretas, conservando el modo 1080p que ya funciona.
3. Recoger feedback de voces en los tres idiomas, cambios de idioma, retirada desde la casilla y multijugador. Mapeo, integración, decodificación y pruebas sobre copias están completados; la escucha completa y las partidas siguen pendientes. La publicación experimental no resuelve esas pruebas pendientes. La investigación permanece en `work/` y el estado de entrega en la [ficha pública](ENTREGA_ACTUAL.md).

Las pruebas privadas anteriores de la protección de cierres (incluida la sesión registrada de unos 79 minutos) conservan su fecha y alcance en el historial. No se trasladan a un EXE distinto como si se hubieran repetido.
