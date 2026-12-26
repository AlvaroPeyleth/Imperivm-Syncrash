<p align="center">
  <img src="src/Syncrash/assets/mark.png" width="64" alt="Emblema de Syncrash">
</p>
<h1 align="center">Syncrash</h1>
<p align="center"><strong>Un parche para reducir los cierres de Imperivm.</strong></p>
<p align="center">
  <a href="https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/latest">Descargar Syncrash</a> ·
  <a href="docs/TRANSPARENCIA.md">Qué modifica</a> ·
  <a href="docs/SEGURIDAD.md">Código y transparencia</a> ·
  <a href="docs/ENTREGA_ACTUAL.md">Verificar la descarga</a> ·
  <a href="docs/CREDITOS.md">Créditos</a>
</p>

![Ilustración original de Syncrash: un casco romano ante un campamento](src/Syncrash/assets/banner.png)

Syncrash es un parche independiente para **Imperivm RTC: HD Edition — Great Battles of Rome**, pensado para la edición de Steam sin mods (**Steam vanilla**). El proyecto investiga los cierres y las desincronizaciones del juego.

**[Syncrash v1.0.10](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.10) · Estabilidad y recuperación.** La ventana responde mientras busca el juego. El aplicador verifica el archivo temporal justo antes de sustituir `gbr.exe` y permite retomar la instalación de pantalla y voces tras una interrupción. [Consulta la versión distribuida y su hash](docs/ENTREGA_ACTUAL.md).

**Sigue siendo experimental.** Conserva las seis protecciones de v1.0.9. Si ya tenías las seis y la memoria ampliada, el ejecutable del juego queda igual. Esta actualización mejora el aplicador. No resuelve todos los cierres ni las desincronizaciones.

La [recuperación de partidas tras un desync](docs/RECUPERACION_DESYNC.md) tiene una evaluación inicial de viabilidad; todavía no está implementada ni validada en multijugador.

La [protección al retirar una maldición](docs/MALDICION_EXPERIMENTAL.md) está incluida por defecto desde v1.0.8, con retirada individual; la continuidad en partida y multijugador sigue pendiente de comprobar.

Syncrash amplía la memoria disponible y ofrece pantalla adaptable con suavizado y reparación de voces en español, italiano e inglés. Las dos opciones vienen **marcadas por defecto** y puedes quitar cualquiera de ellas. Solo necesitas **Syncrash.exe** para aplicar el parche. Después abres el juego como siempre, también desde `gbr.exe`.

**El código, las recetas del parche y las instrucciones de compilación son públicos.** Puedes revisarlos y generar tu propia versión: [código y transparencia](docs/SEGURIDAD.md).

## Descargar y jugar

Descarga **[Syncrash.exe](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/latest/download/Syncrash.exe)**. Puedes [verificar el archivo](docs/ENTREGA_ACTUAL.md) antes de abrirlo. El aplicador funciona sin instalar nada más.

1. Cierra Imperivm y abre **Syncrash.exe**.
2. Si no encuentra el juego, pulsa **Elegir…** y selecciona el `gbr.exe` de tu edición de Steam sin mods.
3. Elige las opciones: **Añadir pantalla adaptable** y **Reparar voces de unidades** están marcadas por defecto. Puedes desmarcarlas; memoria y protección de cierres se incluyen siempre.
4. Pulsa **Aplicar parche**. Al terminar, abre Imperivm (versión Steam) y juega.

«Versión Steam» identifica la edición compatible del juego. Puedes abrirla directamente desde `gbr.exe` o tu acceso directo habitual; Syncrash no exige iniciarla desde el cliente de Steam. Otras ediciones, como la de disco, no tienen compatibilidad validada.

Puedes aplicarlo al juego original o actualizar un parche anterior reconocido. Si ya tienes el mismo parche, conserva `gbr.exe` sin reescribirlo. Para multijugador, utiliza la misma versión del parche y los mismos recursos en ambos equipos.

**Si cambias de idioma:** cierra el juego y vuelve a aplicar Syncrash antes de jugar para actualizar las voces.

**Si una instalación se interrumpe**, deja cerrado el juego y vuelve a aplicar las mismas opciones. Si aparece un conflicto, conserva el archivo indicado y comprueba su procedencia. Un registro pendiente de voces de v1.0.9 requiere [revisión manual](docs/FUNCIONAMIENTO.md#recuperación-de-voces). Las instalaciones terminadas siguen siendo válidas.

**Para quitarlo:** desmarca **Añadir pantalla adaptable** y **Reparar voces de unidades**, aplica y después verifica archivos en Steam para recuperar también `gbr.exe`. Puedes retirar solo una función desmarcando su casilla. Steam no elimina por sí solo los WAV añadidos. Syncrash no crea copia de `gbr.exe`.

## ¿Puedo jugar con alguien que no tiene Syncrash?

En las pruebas entre jugadores con y sin Syncrash no se comunicaron problemas. Aún faltan más partidas para comprobar esa compatibilidad. La protección se aplica únicamente al equipo donde está instalado: no evita los cierres de otros jugadores ni garantiza que la partida continúe si alguien se desconecta. Que otro jugador no lo tenga no desactiva tu protección.

Recomendamos que todos utilicen la misma versión de Syncrash. Las pruebas mixtas corresponden a ensayos privados anteriores de la protección de cierres; la sesión comunicada con pantalla adaptable corresponde a 1.0.4. La comprobación multijugador con voces y con la nueva protección de maldición sigue pendiente.

## Compatibilidad y alcance

| Edición o función | Estado |
| --- | --- |
| Steam vanilla | Disponible para los archivos exactos [identificados por SHA256](docs/TRANSPARENCIA.md#archivos-admitidos). |
| Protección de cierres | Comprueba el tipo de objeto en tres llamadas y los punteros nulos al retirar maldición/bendición, salir de sala y detener emparejamiento. No cubre todos los cierres. |
| Memoria | LAA amplía el espacio de direcciones disponible para el juego x86 en Windows de 64 bits. |
| Pantalla adaptable | Opcional, con suavizado GPU y márgenes negros; conserva el escritorio. |
| Voces de unidades | Opcional, en español, italiano e inglés, desde los PAK del jugador sin modificarlos. Falta escuchar todas las voces en partida. |
| Desincronizaciones | En investigación; v1 no incorpora una corrección de desync. |
| Conexión online automática | [Propuesta y pruebas planificadas](docs/CONEXION_ONLINE.md) para una futura casilla opcional. Sigue pendiente. |
| Community Mod | Interfaz general desactivada. El v12 exacto admite solo el [mantenimiento individual de protecciones por CLI](docs/SALIDA_SALA_EXPERIMENTAL.md#archivos-y-mantenimiento-individual). |
| Otros mods | Sin compatibilidad validada. |

Cuando haya soporte para Community, tendrás que **instalar primero el mod por sus canales habituales** y aplicar Syncrash después. [Hoja de ruta](docs/ROADMAP.md).

## Qué cambia en tu equipo

- Comprueba `gbr.exe` y `Packs/data.pak` antes de actuar; rechaza versiones desconocidas.
- Sustituye `gbr.exe`. Si eliges pantalla adaptable, instala también sus componentes y registro junto al juego. Si marcas voces, extrae archivos WAV y guarda una lista para poder retirarlos después. No modifica mapas, guardados ni PAK.
- No instala servicios, observadores ni actualizadores. No envía datos ni registros.
- Abrir la interfaz no modifica el juego. Los archivos solo cambian cuando aplicas las opciones o exportas las fuentes. Las órdenes generales se conservan en la [ficha de uso](docs/CANDIDATO_1.0.7.md); la [protección de maldición](docs/MALDICION_EXPERIMENTAL.md) añade su mantenimiento individual.

El aplicador contiene las diferencias necesarias, **no el ejecutable completo del juego**. Necesitas tu propia instalación de Steam.

## Pruebas de estabilidad

**[Pantalla x86 · Prueba 1](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/pantalla-x86-2026.12.27-rc.1)** es una descarga aparte para estudiar cierres y pérdidas de imagen al cambiar de ventana o al fallar Direct3D. Se ha probado en Windows con GDI y Direct3D 9. Falta validarla dentro de una partida. **Usa solo una copia aislada de Steam sin mods** y consulta las [instrucciones, pruebas y hashes](src/Screen/README.md#paquete-de-prueba-x86). No mezcles el ZIP con una instalación gestionada por Syncrash v1.0.10.

Con el juego cerrado, puedes [comprobar las protecciones instaladas](docs/FUNCIONAMIENTO.md#comprobar-las-protecciones) sin cambiar archivos. El diagnóstico distingue las tres comprobaciones de objetos, la retirada de maldición, la salida de sala y la cancelación del emparejamiento.

La [ficha de entrega](docs/ENTREGA_ACTUAL.md) recoge las comprobaciones del aplicador. Queda validar la continuidad en partida, la salida y reentrada en salas y el multijugador. Las pruebas históricas de [menús online](docs/SALIDA_SALA_EXPERIMENTAL.md) y [maldición](docs/MALDICION_EXPERIMENTAL.md) se mantienen con su alcance original.

## Ayuda a mejorar Syncrash

Cuéntanos qué versión e idioma usaste, las opciones activadas, el mapa y cuánto duró la partida. ¿Sonaron bien las voces? ¿Hubo cierres, desyncs o algo extraño? **Si todo fue bien, también nos sirve saberlo.** No necesitas instalar un observador para participar.

Ante un fallo, conserva los **Logs de ambos jugadores antes de volver a abrir el juego**. Puedes enviarlos mediante el **[formulario de recopilación de logs](https://forms.gle/QAGziVvHk6peHPor9)** o por mensaje privado a **`xtalvarotx` en Discord**. Si no tienes Discord, utiliza el formulario. Los registros pueden contener IP y datos personales: no los publiques en incidencias de GitHub ni en canales públicos. [Guía de pruebas sencilla](docs/PRUEBAS_SIN_OBSERVADOR.md).

¿Buscas comunidad? Únete a **[Imperivm III Editores en Discord](https://discord.gg/YmWHktysx)**, un punto de encuentro para jugadores y modders, donde encontrarás Community Mod y otros proyectos de Imperivm.

Puedes abrir una [incidencia](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/issues) con una descripción sin datos privados. Consulta [cómo colaborar](CONTRIBUTING.md).

## Otros proyectos de la comunidad

Descubre otros proyectos para ampliar o mejorar Imperivm en el [directorio de mods y herramientas de la comunidad](docs/PROYECTOS_COMUNIDAD.md).

## Autoría y reutilización

**Creado por [AlvaroPeyleth](https://github.com/AlvaroPeyleth) · Discord: `xtalvarotx`.**

El código propio se publica bajo [licencia MIT](LICENSE). Puedes usarlo, modificarlo e integrarlo en tu mod, conservando el aviso de copyright y la licencia. Si lo incorporas a tu proyecto, agradecemos esta mención visible:

> Incluye trabajo de Syncrash, de AlvaroPeyleth (Discord: xtalvarotx).
> https://github.com/AlvaroPeyleth/Imperivm-Syncrash

La mención visible es una petición de reconocimiento; las obligaciones legales son las de MIT. Los derechos sobre Imperivm y los proyectos de terceros pertenecen a sus titulares. Syncrash no está afiliado al desarrollador ni al editor del juego.

## Gracias por hacerlo posible

Gracias a **Feronidas, Rubeneitor, Wini, Upercat y Osuka9 / Osquita** por compartir registros que ayudan a investigar los fallos. Gracias también a mi hermano y a quienes dedican tiempo a probar y comunicar lo que ocurre.

En los [créditos](docs/CREDITOS.md) puedes ver quién ha aportado registros, pruebas y referencias técnicas.

## Compilar y conocer el proyecto

La [revisión de textos del 04/10/2026](CHANGELOG.md#revisión-de-textos--4-de-octubre-de-2026) está incluida en la descarga v1.0.7.

El código propio usa MIT. Los componentes de pantalla tienen sus propias licencias; puedes exportar sus fuentes desde el aplicador. Consulta los detalles y las pruebas en la [ficha de entrega](docs/ENTREGA_ACTUAL.md).

En Windows, con **PowerShell 7.6.5 (`pwsh`)**, .NET SDK `8.0.400` y referencias de .NET Framework 4.8:

```powershell
& ./src/Syncrash/build.ps1 -OutputPath ./work/mi-candidato/Syncrash.exe
& ./tests/run.ps1 -OutputDirectory ./work/mi-prueba
& ./scripts/compare-builds.ps1 -OutputDirectory ./work/mi-comparacion
```

Los comandos generan una compilación de desarrollo con las seis protecciones y voces, sin pantalla. Para el EXE completo, añade `-ScreenBundleDirectory <bundle revisado>` a cada comando. El proceso comprueba por hash los componentes, perfiles y fuentes antes de incrustarlos. No descarga dependencias ni sobrescribe un EXE existente. Consulta la [ficha de entrega](docs/ENTREGA_ACTUAL.md) para verificar la descarga.

[Funcionamiento](docs/FUNCIONAMIENTO.md) · [Transparencia](docs/TRANSPARENCIA.md) · [Cambios](CHANGELOG.md) · [Hoja de ruta](docs/ROADMAP.md) · [Plan de pruebas](docs/PLAN_DE_EJECUCION.md)
