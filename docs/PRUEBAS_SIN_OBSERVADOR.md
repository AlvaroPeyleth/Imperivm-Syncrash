# Probar Syncrash sin instalar nada más

Solo necesitas `Syncrash.exe`. El observador es opcional y se reserva para investigaciones concretas.

1. Cerrad Imperivm y aplicad la misma versión de Syncrash a la edición de Steam sin mods. Anotad la versión y el hash del aplicador. Desde 1.0.3.0, repetir la aplicación conserva el ejecutable si ya tiene ese parche; v1.0.0 lo reescribía.
2. Abrid Imperivm como siempre e iniciad una partida nueva. Probad distintos mapas y facciones; guardar y recargar también sirve para ampliar la prueba.
3. Al terminar, indicad duración aproximada y si hubo cierre, desync o algo extraño. Si todo fue bien, también interesa saberlo.

Para acotar los cierres, probad por separado la salida y reentrada en una sala, la cancelación del emparejamiento y la caducidad de una maldición. Anotad si la unidad murió o si habíais guardado y cargado la partida. Podéis [comprobar qué protecciones hay instaladas](FUNCIONAMIENTO.md#comprobar-las-protecciones) sin cambiar ningún archivo.

Si ocurre un fallo, conservad la carpeta **Logs de los dos jugadores antes de volver a abrir el juego**, porque una nueva sesión puede sustituir registros. Comprimid cada carpeta por separado e identificad quién era el anfitrión. Añadid mapa, facciones, momento aproximado y últimas acciones. Para una anomalía visual, una captura o vídeo resulta más útil que los Logs básicos.

Los Logs ayudan a comparar avisos y relacionar incidentes; por sí solos no permiten reconstruir todos los cierres ni demostrar que las simulaciones fueron idénticas. Pueden contener IP y otros datos del jugador: enviadlos mediante el **[formulario de recopilación de logs](https://forms.gle/QAGziVvHk6peHPor9)** o por mensaje privado a **xtalvarotx en Discord**. Si no tenéis Discord, podéis usar el formulario. No los publiquéis en el repositorio ni en canales públicos.

Esta versión incorpora protección de cierres. Todavía no corrige las desincronizaciones de Steam. La prueba general está pensada para Steam sin mods. [Community v12 tiene soporte limitado por línea de órdenes](SALIDA_SALA_EXPERIMENTAL.md).
