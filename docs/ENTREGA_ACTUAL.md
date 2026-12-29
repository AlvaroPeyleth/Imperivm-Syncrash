# Syncrash · Ficha de entrega

[GitHub Releases](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases) marca la última versión publicada. El botón de la [portada](../README.md) descarga su EXE. Para identificar tu archivo antes de abrirlo, ejecuta estas órdenes en su carpeta y compara los resultados con la ficha de la versión correspondiente.

```powershell
(Get-Item -LiteralPath .\Syncrash.exe).VersionInfo.FileVersion
(Get-Item -LiteralPath .\Syncrash.exe).Length
(Get-FileHash -Algorithm SHA256 -LiteralPath .\Syncrash.exe).Hash
```

## v1.0.12 · 29/12/2026

| Dato | Valor |
| --- | --- |
| Aplicador completo | 1.0.12.0 · informativa 1.0.12 · `Syncrash.exe` |
| Tamaño | 18.766.848 bytes |
| SHA256 del EXE | `3be8145d9a690087718c229b707e42c4ea392dad9067b55464887c147b5ac329` |
| SHA256 previsto de `gbr.exe` con seis protecciones y LAA | `f34b4684bf65eab26fa7e6f65ec5ffd196846d7fb4f0c0501a620cf9f280db04` |

El aplicador añade [`--check-all`](FUNCIONAMIENTO.md#comprobar-las-protecciones) y mejora la detección de Steam, los avisos de la ventana y la recuperación de [pantalla](FUNCIONAMIENTO.md#recuperación-de-pantalla) y [voces](FUNCIONAMIENTO.md#recuperación-de-voces). El hash previsto del juego procede de la receta, que se conserva intacta.

### Verificación en Cloud · Linux

Se comprobó el tamaño y el SHA256 del EXE publicado de v1.0.11 y se extrajeron sus siete recursos de pantalla con PEReader, sin ejecutar la descarga. El ZIP de fuentes generado en Linux difería en los metadatos de plataforma. Se reutilizó el ZIP original sin recomprimirlo tras cotejar sus 22 entradas y los 27 archivos que valida el proyecto. Así se reprodujo byte por byte el EXE de v1.0.11 desde `1621640`.

Con el mismo procedimiento, dos compilaciones completas de v1.0.12 dieron el archivo de la tabla. Se usaron PowerShell 7.6.5, SDK 8.0.400, Roslyn 4.11, C# 5 y referencias de .NET Framework 4.8. Se comprobaron la versión, el manifiesto, las dependencias y los 30 recursos incrustados, idénticos a los de v1.0.11. La exportación reprodujo el ZIP original, SHA256 `f07daee5403213fc0f29bc3e4fa3b64728fbe8afa05c3fe26b0e99b429d36d7a`.

| Pruebas sintéticas | Resultado del 29/12/2026 |
| --- | --- |
| Wine 10, Wine Mono y Xvfb | El arnés se detuvo tras 33 aciertos. Ejecutando los métodos por separado pasaron 103 de 105, incluidos los 26 de pantalla y los cuatro del [diagnóstico conjunto](../tests/CheckAllTests.cs). |
| Mono 6.12 y Xvfb | Pasaron 72 de 72 casos del perfil portable y 11 de 11 de la variante sin pantalla. Nueve llamadas adicionales a la CLI conservaron los archivos ajenos y sus fechas. |

**Contraste con v1.0.11.** Los dos fallos de Wine se reprodujeron con las pruebas de la etiqueta `d89c36b` y la reproducción exacta de su EXE. En `WindowResources`, el icono liberado devolvió un identificador nulo. La prueba exige `ObjectDisposedException`. En `VoiceJunctionAndRace`, `mklink /J` falló al crear la unión de prueba.

En dos controles adicionales bajo Mono de Linux, ambas versiones fallaron al cargar el ICO y al excluir una segunda operación de voces en el mismo proceso. Este último caso pasó en Wine. En Mono, la prueba de nombres de voz con dos puntos falló en v1.0.11 y pasó en v1.0.12 al validar esa restricción de Windows de forma explícita.

**Límites.** Los perfiles se solapan. No se ejecutó el juego ni se usaron archivos de jugadores. Falta [contrastar en Windows nativo](PLAN_DE_EJECUCION.md#siguiente-paso) el EXE, las pruebas completas y la actualización opcional desde las DLL anteriores. Las pruebas de Windows que siguen corresponden a sus respectivas versiones.

## Histórico · v1.0.11 · 27/12/2026

[Código de la compilación](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/commit/16216404bf07d9a8e07d91a7f7fb817fb0887ffe) · [Archivos y notas de v1.0.11](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.11)

El EXE incluye las seis protecciones, la ampliación de memoria, la [pantalla adaptable](../src/Screen/README.md#estabilidad-durante-el-juego) y la reparación de voces. Para instalar o actualizar en **Steam sin mods**, cierra el juego, abre `Syncrash.exe`, deja marcada **Añadir pantalla adaptable** y pulsa **Aplicar parche**. Si usabas v1.0.10, puedes actualizar directamente. [Recuperación y retirada](FUNCIONAMIENTO.md#recuperación-de-pantalla).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.11.0 · informativa 1.0.11 · `Syncrash.exe` |
| Tamaño | 18.758.656 bytes |
| SHA256 del EXE | `cb855f773d829bb752bb51e05c2a3045436a96e78522789c3f0e3e7d16d42e5a` |
| SHA256 de `gbr.exe` con seis protecciones y LAA | `f34b4684bf65eab26fa7e6f65ec5ffd196846d7fb4f0c0501a620cf9f280db04` |

**Publicación verificada.** La etiqueta `v1.0.11` apunta a [`d89c36b`](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/commit/d89c36b8356d4bcbbd61043fed8eed3d807abcb7). Desde la compilación probada únicamente cambiaron la portada, el historial y esta ficha. `Syncrash.exe` es el único archivo adjunto. Se [compararon sin iniciar sesión](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52028022347/job/160867481508) el archivo de la versión y el del enlace permanente de la portada. Ambos coincidieron byte por byte con el ejecutable comprobado. Las licencias y las fuentes de pantalla están integradas.

**Pruebas en Windows.** La [compilación completa](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52027431818/job/160865589593) superó 88 pruebas automáticas y la [base](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52027431818) superó 87. Se probaron los 80 registros de pantalla admitidos, 32 interrupciones durante la instalación o retirada y 16 actualizaciones con los componentes gráficos de v1.0.10. Se comprobaron los dos perfiles y el rechazo de archivos sustituidos, incluso con contenido idéntico durante una operación pendiente.

Cuatro compilaciones completas produjeron el mismo EXE. Una [segunda máquina Windows](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52027431818/job/160866459456) exportó los 22 archivos de fuentes y recursos de pantalla, recompiló ambas DLL y reprodujo el EXE con el código del aplicador. En ambos equipos se ensayaron 115 repintados por perfil, 16 fallos simulados de Direct3D y 1.000 alternancias simuladas de foco.

**Límites.** Versión experimental. No se inició Imperivm. Falta medir los cierres en partida y validar la continuidad en multijugador. Las seis protecciones y las recetas de `gbr.exe` se mantienen. La recuperación de desincronizaciones sigue pendiente.

## Histórico · v1.0.10 · 26/12/2026

[Registro de la entrega v1.0.10](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.10) · [Código de esa versión](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/tree/v1.0.10)

Esta revisión experimental mejora la [estabilidad del aplicador](FUNCIONAMIENTO.md#estabilidad-del-aplicador) y añade el [diagnóstico de las seis protecciones](FUNCIONAMIENTO.md#comprobar-las-protecciones). Mantiene las mismas recetas del juego y los componentes gráficos de v1.0.9. La aplicación general está destinada a **Steam sin mods**.

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.10.0 · informativa 1.0.10 · `Syncrash.exe` |
| Tamaño | 18.622.976 bytes |
| SHA256 del EXE | `9eb767530ecade74d957a835a0bab604b4ef934e4474920b4c79c43955e058f6` |
| SHA256 de `gbr.exe` con seis protecciones y LAA | `f34b4684bf65eab26fa7e6f65ec5ffd196846d7fb4f0c0501a620cf9f280db04` |

**Publicación verificada.** La etiqueta `v1.0.10` corresponde al commit limpio [`03e1124`](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/commit/03e112468b0e5a9b24aedfe951a44863169cbb58). Dos compilaciones completas fueron idénticas byte a byte y el preparador de la entrega reprodujo el mismo EXE. [GitHub Actions](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/51998968260) pasó las pruebas y reprodujo la compilación base sin pantalla. Los tres archivos descargados de GitHub sin iniciar sesión coincidieron byte a byte con el paquete local.

**Comprobaciones en Windows.** Pasaron las 82 pruebas automáticas tanto en la compilación base como en la completa. Incluyen las 18 recetas incrustadas, la sustitución del ejecutable, bloqueos del registro, dependencias de pantalla, recuperación de voces y respuestas tardías de la ventana. También se comprobaron 46 casos de bibliotecas Steam sintéticas, incluidos permisos denegados, y se ensayó la exclusión de uniones de directorios.

**301 operaciones por línea de órdenes con el EXE completo.**

- Las 262 comprobaciones de las protecciones sobre 153 copias aisladas dieron el resultado previsto. Se incluyeron Steam, las órdenes individuales de Community v12 y un mod incompatible. Los 94 rechazos previstos conservaron el ejecutable. Ninguna operación cambió el PAK.
- Se completaron otras 39 operaciones de pantalla y voces en español, italiano e inglés. En una ejecución adicional se interrumpió la instalación de voces tras confirmar 12 WAV y se comprobó la recuperación conservando un archivo ajeno.

**Límites.** Estas pruebas verifican los archivos y el comportamiento del aplicador. No se inició el juego ni se probaron partidas, reconexión o continuidad multijugador con esta versión. Los [escenarios de sala y emparejamiento](SALIDA_SALA_EXPERIMENTAL.md) conservan su validación histórica. La recuperación de desincronizaciones sigue pendiente.

## Histórico · Pantalla x86 · Prueba 1 · 27/12/2026

La [prueba gráfica independiente](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/pantalla-x86-2026.12.27-rc.1) permitió comprobar las dos DLL integradas en v1.0.11. La [ficha de pantalla](../src/Screen/README.md#paquete-de-prueba-x86) identifica el ZIP original, sus hashes, el código y los ensayos. Este ZIP no es necesario para usar Syncrash.

## Histórico · v1.0.9 · 13/10/2026

Añade dos protecciones online: salida de sala y detención de emparejamiento, con seis protecciones de cierres en total. Conserva LAA, pantalla adaptable y voces. [Funcionamiento, mantenimiento y límites](SALIDA_SALA_EXPERIMENTAL.md).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.9.0 · informativa 1.0.9 · `Syncrash.exe` |
| Tamaño | 18.608.128 bytes |
| SHA256 del EXE | `145414c5019f888a89164dba85d5ee2c83e406e8e2e15a97ac372c2029f54999` |
| SHA256 de `gbr.exe` con seis protecciones y LAA | `f34b4684bf65eab26fa7e6f65ec5ffd196846d7fb4f0c0501a620cf9f280db04` |

40 pruebas automáticas con el aplicador final, 86 operaciones CLI sobre copias reales y dos compilaciones completas idénticas. El delta nativo es idéntico a RC2; sus cuatro escenarios de emparejamiento emulados y los cuatro de salida de sala de RC1 conservan su versión y límites en la [ficha técnica](SALIDA_SALA_EXPERIMENTAL.md). No se ha repetido el juego real ni validado continuidad de menú, reconexión o multijugador.

**Publicada como v1 experimental.** [Registro de v1.0.9](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.9). El preparador reprodujo el EXE desde el commit limpio `2937efc4935bde4283340e695c4bc1bdc990c722`, fuente del tag `v1.0.9`. [CI correcto](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/38412687986). EXE, sumas y licencia descargados de GitHub y cotejados por hash con el paquete preparado. La entrega no incluye el gestor de mods experimental privado.

### Reproducir la v1.0.9 desde Git

El 26/12/2026 se volvió a compilar el código del aplicador con los nueve recursos de pantalla verificados y el SDK 8.0.400. En el tag original, Git entrega `LICENSE` con finales de línea LF. El recurso `Syncrash.License` de la descarga usa CRLF. Con LF, tanto PowerShell 7.6.5 como 7.7.1 dieron el SHA256 `a5ed13a5f972263f32f819db34fe4aff1997d36711e6560a305149743158988c`.

Para reproducir el EXE histórico con el script de ese tag, usa una copia de trabajo aislada y prepara únicamente la licencia MIT de la raíz en UTF-8 sin BOM con finales CRLF. Al hacerlo se obtuvo el SHA256 publicado de la tabla. Desde v1.0.10 el script normaliza la copia temporal que incrusta, sin editar la licencia del repositorio. Los cambios posteriores del aplicador tienen sus propios hashes.

## Histórico: v1.0.8 · 09/10/2026

**Publicada como v1 experimental.** [Descargar Syncrash v1.0.8](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.8). Añade por defecto la protección frente al puntero nulo al retirar maldición/bendición. Conserva LAA, pantalla adaptable y voces. [Funcionamiento, compatibilidad y retirada individual](MALDICION_EXPERIMENTAL.md).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.8.0 · informativa 1.0.8 · `Syncrash.exe` |
| Tamaño | 18.586.112 bytes |
| SHA256 del EXE | `6835b488180ac785111abd83d772c0df0b7f7816f05f78c493c3c443e5f5d155` |
| SHA256 de `gbr.exe` con cuatro protecciones y LAA | `cd35437004a441b7e70a8f0fd606003dea6c1e084667a7d813736c5d82a456cc` |

39 pruebas automáticas con el EXE final, 55 operaciones sobre copias reales y dos compilaciones idénticas. El preparador reprodujo el EXE desde el commit limpio `ddf3f6341dc894b9780ecfe8644217b82e138681`, fuente del tag `v1.0.8`. [CI correcto](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/37944408666). EXE, sumas y licencia descargados de GitHub y comparados con el paquete local. La instalación local de la protección quedó verificada por hash; no se inició el juego.

La evidencia de 25 casos emulados corresponde al mismo código nativo; no equivale a continuidad real ni multijugador. La causa del puntero inconsistente y las desync siguen pendientes. Community v12 exacto admite solo las órdenes individuales de la protección, sin habilitar sus opciones normales. Las pruebas y las partidas de entregas anteriores mantienen su fecha y alcance.

## Histórico: v1.0.7 · 04/10/2026

**Publicada como v1 experimental.** [Descargar Syncrash v1.0.7](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.7). Mensajes y documentación más claros; mantiene las funciones y los componentes de v1.0.6. [Uso, pruebas y límites](CANDIDATO_1.0.7.md).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.7.0 · `Syncrash.exe` |
| Tamaño | 18.579.968 bytes |
| SHA256 del EXE | `af1d7d01b82d7488fef2eec44355d82b4a9fbc4bfd7b2ef21c160d874205c1a4` |
| SHA256 de `gbr.exe` con protección de cierres y LAA | `af59a5bbb4956f50dd671a4a52753376b7b359b2028c0331a2db5fde6f64c965` |

38 pruebas automáticas con el EXE completo, dos compilaciones idénticas y revisión de la interfaz a 780×666 y 710×520. El preparador reprodujo el archivo desde el commit limpio `512e3cfba3c109a4d22042bb652f8fc9269079ba`, que identifica el tag `v1.0.7`. [CI correcto](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/37222726535). EXE, sumas y licencia descargados de GitHub y comparados byte a byte con el paquete local. No se han repetido partidas; escucha completa italiana/inglesa y multijugador con voces pendientes. Las entregas anteriores se conservan.

## Histórico: v1.0.6 · 28/09/2026

El EXE de esta versión conserva los mensajes y hashes de su publicación. La revisión de textos posterior se distribuye en v1.0.7.

**Publicada como v1 experimental.** [Descargar Syncrash v1.0.6](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.6). Pantalla y voces se instalan o retiran desde sus casillas. Los enlaces están al pie de la ventana. Incluye correcciones de documentación; la conexión online automática sigue pendiente. [Ficha técnica, uso y pruebas](CANDIDATO_1.0.6.md).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.6.0 · `Syncrash.exe` |
| Tamaño | 18.579.968 bytes |
| SHA256 del EXE | `c3be15d959263a69e32b4abd0623b9cc29e5d162695e4c65fa51977965d8eeb2` |
| SHA256 de `gbr.exe` con protección de cierres y LAA | `af59a5bbb4956f50dd671a4a52753376b7b359b2028c0331a2db5fde6f64c965` |

38 pruebas automáticas y siete operaciones del manejador real de la interfaz en copia aislada. Dos builds completos idénticos en PowerShell 7.6.5. Reproducida desde commit limpio `c73edca69b05559a42234138f7b7d5ab12e50963` (tag `v1.0.6`), con [CI correcto](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/36354762010). EXE, sumas y licencia descargados de GitHub y cotejados. Las entregas anteriores se conservan.

## Histórico: v1.0.5 · 27/09/2026

**Publicada como experimental.** [Descargar Syncrash v1.0.5](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.5). Incorpora reparación de voces opcional en español, italiano e inglés, marcada por defecto y desactivable. Se conservan las funciones de memoria, cierres y pantalla de 1.0.4.

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.5.0 · `Syncrash.exe` |
| Tamaño | 18.579.968 bytes |
| SHA256 del EXE | `187d62824b609385f2dc1371ffd873a25d0f2cb70e0a6292f7f72dd2c57a4118` |
| SHA256 de `gbr.exe` con protección de cierres y LAA | `af59a5bbb4956f50dd671a4a52753376b7b359b2028c0331a2db5fde6f64c965` |

**Fuente y comprobaciones:** tag y commit de compilación `6260bc848a0e1b70c6fbdd84c69c27e0dd19ac70`; 36 pruebas locales, 31 operaciones sobre copias reales, acciones de la interfaz y dos builds completos idénticos. El preparador recompiló desde el commit limpio con PowerShell 7.6.5. [CI del commit](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/36350599727) superó pruebas y comparación de la base; el EXE completo se comprobó localmente. Se descargaron y cotejaron los tres archivos publicados: EXE, `SHA256SUMS.txt` y licencia.

La [ficha técnica](CANDIDATO_1.0.5.md) explica el uso, las pruebas y cómo retirar o recuperar el parche. La escucha completa en italiano/inglés y el multijugador con voces siguen pendientes. [Cómo dar feedback](../README.md#ayuda-a-mejorar-syncrash).

## Histórico: v1.0.4 · 27/09/2026

**Publicada como experimental para Steam vanilla.** [Descargar Syncrash v1.0.4](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.4).

| Dato | Valor |
| --- | --- |
| Aplicador | 1.0.4.0 · `Syncrash.exe` |
| Tamaño | 18.362.368 bytes |
| SHA256 del EXE | `88814908bccdee383c8d1c6d9e374a31c7a2f450b3d970941944fbc1a101fa3c` |
| SHA256 de `gbr.exe` con protección de cierres y LAA | `af59a5bbb4956f50dd671a4a52753376b7b359b2028c0331a2db5fde6f64c965` |
| Commit de compilación y tag | `30aecbce6e35d7a691b94b5f57f814c07ebdfbe5` |

La release incluye el EXE, `SHA256SUMS.txt` y la licencia del aplicador. Pantalla adaptable y suavizado GPU forman una opción marcada por defecto; sus componentes, fuentes completas y licencias están incrustados. No hace falta un launcher ni una carpeta externa. El juego se abre normalmente, también desde `gbr.exe`.

**Comprobaciones:** 24 pruebas locales, dos EXE completos idénticos, 22 operaciones sobre copias reales y recompilación desde commit limpio con Windows PowerShell 5.1. [CI del commit publicado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/36282247853) superó pruebas y comparación de builds de la base sin componentes; el EXE completo se validó localmente. Se descargaron de GitHub los tres archivos publicados y sus SHA256 coinciden con las copias locales. El usuario comunica más de una hora sin incidencias en dos equipos Steam vanilla con los mismos componentes gráficos.

Para retirar pantalla, usa **Restaurar pantalla original**. Para recuperar también el ejecutable del juego, verifica después los archivos en Steam. Desmarcar la casilla no retira una pantalla instalada. Consulta las fuentes, el historial y los límites en la [ficha técnica](CANDIDATO_1.0.4.md). Esta versión no admite Community Mod ni corrige las desincronizaciones.
## Histórico: v1.0.3 · 24/09/2026

**Entrega experimental para Steam vanilla y recopilación de feedback.** Aplicador **1.0.3.0**, compilado desde el commit `848ffbbad3fd1851334272af2a8314cf205bdf8c`.

[Descargar Syncrash v1.0.3](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.3)

| Dato | Valor |
| --- | --- |
| Archivo | `Syncrash.exe` |
| Tamaño | 2.403.840 bytes |
| SHA256 del aplicador | `251c92e0cc17dec527086349d7e065705b33f9373e9b1a907485f4716f07d50c` |
| SHA256 de `gbr.exe` tras aplicar | `752c95a475e62b0d61d88ec9fb7fabc07758cb217ab152d78651385a5de3d2cc` |
| Firma digital | Sin firma Authenticode |

Pasaron 14 pruebas con Windows PowerShell 5.1, dos builds fueron idénticos y el preparador recompiló desde el commit limpio conservando el hash. El ensayo sobre una copia real comprobó aplicación, acentos UTF-8, acceso denegado sin alterar el original y repetición sin escritura. El PAK quedó intacto. La [ficha técnica de 1.0.3.0](CANDIDATO_1.0.3.md) mantiene la evidencia y sus límites.

Se distribuyen el EXE, `SHA256SUMS.txt` y la licencia. No contienen archivos completos del juego ni registros privados. La receta y las tres protecciones de cierres se mantienen; no se añaden correcciones de desync ni soporte Community Mod.

Esta ficha conserva los resultados de v1.0.3; no atribuye a ese EXE las partidas realizadas con candidatos posteriores. Para comunicar resultados utiliza la [guía de pruebas](PRUEBAS_SIN_OBSERVADOR.md).

## Histórico: v1.0.0 · 23/09/2026

[Primera entrega experimental](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.0): aplicador 1.0.2.0, 2.400.256 bytes, SHA256 `986141c161fb4e024ced0be7a174663eebb01f18d17270bc4862c9bdbfa47ed3`. Producía el mismo `gbr.exe` parcheado que v1.0.3 y reescribía al repetir. Se comprobaron aplicación, reaplicación y rechazo de archivos desconocidos en copias aisladas, sin PAK modificado ni temporales restantes.

La sesión registrada de unos 79 minutos corresponde a esa protección del juego, antes del cambio de interfaz. Los [análisis antivirus de 24/09](REVISION_ANTIVIRUS.md) se conservan en un único historial, sin atribuirlos a versiones posteriores. El EXE histórico no se ha sustituido.
