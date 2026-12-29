# Cómo funciona el parche

**v1.0.12 · 29/12/2026.** El aplicador incorpora un diagnóstico conjunto y mejora la recuperación de pantalla y voces. Conserva las seis protecciones y la pantalla adaptable de v1.0.11. [Versiones, hashes y comprobaciones](ENTREGA_ACTUAL.md).

## La protección de cierres

La protección nació al investigar un fallo de tipo de objeto: una ruta obtenía un puntero a partir de un identificador y lo utilizaba como objeto de mapa sin comprobar que lo fuera. En los casos reconstruidos, esto podía acabar en una llamada incompatible y un desequilibrio de pila.

Syncrash redirige tres puntos de llamada a un helper de **42 bytes** que utiliza la comprobación nativa del juego para `CVXMapObj`. Para un objeto compatible, conserva la llamada al predicado con el puntero ajustado. Para un tipo incompatible, devuelve el resultado de rechazo para que continúe la rama existente del llamador.

| Referencia en la imagen admitida | Función |
| --- | --- |
| `0x57177C` y `0x5717F6` | Dos puntos protegidos en la primera guarda de investigación. |
| `0x55F500` | Punto añadido en `ObjList::ClearDead`. |
| `0xA95000` | Helper compartido por las tres llamadas. |

Son direcciones de la imagen admitida, no una búsqueda universal para cualquier edición. Las diferencias exactas están en [`recipe.json`](../src/Syncrash/recipe.json). La receta de 1.0.9 incluye cabeceras PE, las tres llamadas, la protección de maldición, las dos protecciones online y una sección añadida; el aplicador verifica todos los bytes de entrada y el hash del resultado.

## Límites conocidos

El [parche 1.0.8 del 09/10](MALDICION_EXPERIMENTAL.md) añade por defecto una cuarta protección: comprueba el puntero nulo al retirar maldición/bendición antes de leerlo. Usa otros 28 bytes en la misma sección y conserva íntegro el helper anterior. La entrega histórica 1.0.7 conserva las tres protecciones anteriores.

El cast no detecta todos los identificadores obsoletos reutilizados para otro objeto de mapa válido, ni repara cualquier puntero corrupto, guardado antiguo o ruta de cierre ajena a estas llamadas. No demuestra por sí solo que dos simulaciones multijugador permanezcan sincronizadas.

Las reconstrucciones y ensayos locales sirven de evidencia para este mecanismo. Los registros originales y volcados se mantienen privados; no están incluidos en el repositorio. La validación con más jugadores continúa.

## Aplicación al archivo

El aplicador verifica la base Steam y los recursos, reconstruye el resultado en memoria y prepara un temporal junto a `gbr.exe`. Comprueba de nuevo los archivos y que el juego esté cerrado antes de sustituirlo. No crea copia de seguridad. En el [aplicador 1.0.3.0](CANDIDATO_1.0.3.md), si el resultado exacto ya está instalado, lo comunica sin crear temporal ni reescribir. La entrega pública v1.0.0 sí reescribía el resultado al repetir la aplicación.

Se distribuyen cambios parciales, no una copia completa de Imperivm. Los bytes de referencia del juego se incluyen para identificar y aplicar el cambio; la licencia MIT del trabajo propio no altera los derechos de sus titulares.

## Memoria y pantalla en 1.0.4

LAA habilita hasta 4 GB de espacio de direcciones de usuario para el juego x86 en Windows de 64 bits; no reserva RAM ni convierte el juego a 64 bits. Se conserva la protección de cierres y se admite actualizar el resultado de las entregas anteriores.

La pantalla adaptable opcional instala una capa de presentación junto al juego. Conserva una superficie original, amplía su imagen con suavizado GPU y añade márgenes negros sin cambiar el modo del escritorio. El juego se abre normalmente; la pantalla adaptable se retira desde Syncrash. Los componentes, fuentes y pruebas están en la [ficha técnica](CANDIDATO_1.0.4.md).
## Voces opcionales en 1.0.5

La nueva opción extrae grabaciones de los PAK identificados y crea las rutas sueltas que solicita el juego, sin escribir en esos paquetes. El aplicador registra sus archivos para cambiar de idioma al reaplicar o retirarlos al desmarcar la casilla. La [ficha de voces](CANDIDATO_1.0.5.md) recoge las pruebas de archivos y lo que falta escuchar en partida. La ficha de entrega identifica el EXE publicado de esta v1 experimental.

## Desincronizaciones y otros mods

Esta v1 todavía no corrige las desincronizaciones de Steam. Las correcciones de cierres y desincronizaciones que identifiquemos y validemos en otros mods podrán incorporarse a futuras versiones de Syncrash para ampliar su alcance más allá de Steam vanilla, con perfiles de compatibilidad comprobados.

## Casillas unificadas

Desde v1.0.6, las dos casillas funcionan igual: **marcar y aplicar instala; desmarcar y aplicar retira** la pantalla adaptable o la reparación de voces. Memoria y protección de cierres se conservan. Abrir Syncrash o cambiar una casilla no modifica archivos. Las dos siguen marcadas por defecto; el jugador elige qué conservar antes de aplicar.

Ya no hay un botón separado para restaurar la pantalla: se retira desde su casilla. Los enlaces de información, proyecto y fuentes están al pie, junto al estado y al botón de aplicación. En ventanas pequeñas puedes desplazarte por el contenido central.

La retirada valida el registro y los hashes de todos los componentes de pantalla antes de aplicar el parche base o eliminar archivos. Conserva archivos ajenos o modificados y permite repetir una retirada interrumpida. Si ocurre un error, una opción puede haber terminado y la otra quedar pendiente. Lee el mensaje y vuelve a aplicar con el juego cerrado. Las órdenes CLI mantienen su alcance explícito: `--apply` y `--apply-with-voices` conservan pantalla; `--remove-screen` la retira. Una compilación de desarrollo sin componentes de pantalla mantiene esa opción deshabilitada y no la retira al aplicar voces.

La [ficha de v1.0.6](CANDIDATO_1.0.6.md) identifica su binario y las pruebas de archivos e interfaz. No equivalen a una partida ni a validar todos los DPI o lectores de pantalla.

Disponible desde [v1.0.6](CANDIDATO_1.0.6.md), publicada el 28/09/2026. La ficha histórica de v1.0.5 conserva su anterior botón de restauración. El trabajo online sigue pendiente.

## Comprobar las protecciones

En PowerShell, abre la carpeta de Syncrash, cierra el juego y sustituye la ruta de ejemplo por la del ejecutable. Estas órdenes son de solo lectura.

```powershell
& .\Syncrash.exe --check 'C:\Juegos\Imperivm\gbr.exe' | Out-Host
& .\Syncrash.exe --check-screen 'C:\Juegos\Imperivm\gbr.exe' | Out-Host
& .\Syncrash.exe --check-voices 'C:\Juegos\Imperivm\gbr.exe' | Out-Host
```

`--check` comprueba la instalación Steam vanilla y muestra la cobertura del ejecutable por su hash verificado. El original indica 0/6. El estado completo indica 6/6 y memoria ampliada (LAA). Si faltan protecciones, la aplicación normal instala el conjunto completo. Un resultado 6/6 identifica el contenido del archivo y no predice la estabilidad de una partida.

### Comprobar toda la instalación con v1.0.12

```powershell
& .\Syncrash.exe --check-all 'C:\Juegos\Imperivm\gbr.exe' | Out-Host
$LASTEXITCODE
```

Con el juego cerrado, esta consulta revisa las seis protecciones, la pantalla y las voces del idioma de `Settings.ini`. No inicia el juego ni cambia archivos. Omite las rutas personales y las huellas de los archivos. Si el ejecutable es desconocido, se detiene antes de abrir los paquetes. Si falla la comprobación de la base, se omiten las opciones.

En una instalación compatible, se verifica `Packs/data.pak` una sola vez. El archivo permanece abierto y su huella también debe coincidir con el catálogo de voces. Si falla una opción, se informa de la otra salvo que haya una operación en curso. Si aparece el aviso de `winmm.dll` activo con dependencias ausentes, [repara o retira la pantalla](#recuperación-de-pantalla) antes de jugar.

En las consultas, el código **3** indica que el estado solicitado ya se cumple. Para `--check-all` exige las seis protecciones, la pantalla actual y las voces verificadas. El **0** indica compatibilidad con cambios pendientes, incluso si dejaste una opción desmarcada a propósito. Si solo quieres comprobar el parche base, usa `--check`. El **1** señala un error y el **2** un uso incorrecto. El **4** indica que hay otra operación en curso. Espera a que termine antes de reintentar.

## Estabilidad del aplicador

**Diagnóstico de v1.0.12.** Si al comprobar o aplicar el parche base aparece «No se encuentra Packs/data.pak», comprueba que elegiste el `gbr.exe` de la instalación de Steam y que junto a él está la carpeta `Packs` con ese archivo. Si el mensaje indica que el contenido no coincide, revisa si usas otra edición o una copia modificada. En ambos casos el parche base se detiene antes de sustituir el ejecutable.

**Pruebas sintéticas del 29/12/2026.** La [regresión de archivo ausente](../tests/SyncrashTests.cs) falló sobre `8dc4b54` y pasó con el cambio. En Linux pasaron dos veces 16 pruebas del motor, incluidas la ausencia de la carpeta, la incompatibilidad del contenido y el reintento tras liberar un bloqueo. Las dos compilaciones de la biblioteca de pruebas coincidieron en SHA256 (C# 5, referencias de .NET Framework 4.8, ejecución en .NET 8.0.8). En esa primera ejecución faltaba WinForms para `UpgradeFailures`. La prueba pasó después con Mono. La [ficha de verificación](ENTREGA_ACTUAL.md) recoge los resultados posteriores en Cloud y las comprobaciones que requieren Windows nativo.

**Ventana de v1.0.12.** Mientras se aplica el parche, los selectores de archivo y los enlaces al proyecto y a la exportación quedan desactivados. «Qué cambia» sigue disponible. El estado muestra literalmente los signos `&` y los errores al abrir el navegador usan el color de aviso. Si la ventana se destruye al mostrar el mensaje inicial, la operación no arranca.

En Linux con Mono 6.12 y Xvfb se reprodujeron la apertura del selector durante la aplicación y el inicio tras destruir la ventana. Con el cambio pasaron cinco pruebas de ventana oculta, `UpgradeFailures` y `PermissionMessages`. Falta comprobar los diálogos y el navegador en Windows.

La búsqueda de Steam se ejecuta en segundo plano. Puedes elegir `gbr.exe` sin esperar y el resultado automático respeta tu selección. Una ventana cerrada descarta los resultados tardíos. Si falla el selector, se puede reintentar.

Antes de sustituir `gbr.exe`, el aplicador comprueba de nuevo los hashes del archivo original, del temporal y de `Packs/data.pak`. Mantiene el PAK abierto para lectura hasta verificar el resultado. Si se detecta un cambio o bloqueo, consulta el mensaje antes de reintentar. Estas comprobaciones no impiden cambios externos después de cerrar los archivos.

**Detección de Steam.** La ventana y `--detect-only` recorren las bibliotecas enlazadas, incluidas las listas antiguas con rutas numeradas. Cada biblioteca se consulta una sola vez. Si una lista o manifiesto está bloqueado, resulta inaccesible o supera los 8 MiB, se omite ese archivo y la búsqueda continúa.

**Detección en v1.0.12.** En los manifiestos con bloques, solo cuentan `appid` e `installdir` directamente bajo `AppState`. En `LibraryFolders` se leen las entradas numeradas y sus rutas directas. Se conservan las listas antiguas y los pares planos. Los tres casos con datos engañosos en `UserConfig` y `apps` fallaron antes de la corrección. Después pasaron las ocho [pruebas de detección](../tests/SyncrashTests.cs) con bibliotecas sintéticas en Linux y .NET 8. Queda comprobar la detección en Windows.

Se da prioridad a la carpeta del manifiesto de Imperivm. Si indica otro juego, falta el ejecutable o el nombre no es válido, se prueba la carpeta habitual. La detección automática omite los enlaces en `common`, la carpeta del juego y `gbr.exe`. Si no encuentra tu instalación, usa **Elegir…**. Encontrar una ruta no demuestra que la edición sea compatible. Al aplicar se siguen comprobando los mismos archivos y hashes.

### Recuperación de pantalla

**Desde v1.0.10 o una pantalla anterior reconocida**, cierra Imperivm, deja marcada **Añadir pantalla adaptable** y pulsa **Aplicar parche**. Se validan los archivos registrados, se conservan los idénticos y se cambia el registro tras retirar los componentes antiguos que necesitan sustitución. Si la actualización se interrumpe, vuelve a aplicar. Para retirarla, desmarca la casilla y aplica.

`--check-screen` distingue la pantalla anterior actualizable de la actual completa. Devuelve 3 solo si la pantalla actual y el parche del juego están completos. Los archivos copiados manualmente desde la prueba x86 carecen de registro y se conservan. Usa tu instalación de Steam sin mods, separada de esa copia de prueba. [Detalles de la capa gráfica](../src/Screen/README.md#estabilidad-durante-el-juego).

Syncrash activa `winmm.dll` al final y la retira primero. Si está registrada y falta `dxwnd.dll` o su perfil, `--check-screen` avisa. Mantén cerrado el juego. Al reparar, Syncrash desactiva el cargador mientras repone sus dependencias. También puedes desmarcar la pantalla y aplicar para retirarla.

El registro `syncrash-screen-installation.txt` identifica los componentes confirmados. Durante una operación, los estados `p0` a `pE` representan el subconjunto confirmado de licencia, perfil, DLL y cargador. Una instalación completa conserva el formato `v1`. No edites ese registro. Si está bloqueado o es de solo lectura, libera el bloqueo antes de reintentar.

Antes de añadir o retirar cada archivo, Syncrash guarda en el registro una línea temporal `pending` con una huella del identificador del archivo en ese volumen, si Windows lo facilita. Al terminar la operación se elimina esa línea. Si el proceso se interrumpe, al volver a aplicar o retirar se comprueban tanto la huella como el contenido antes de reconocer el archivo pendiente. Consultar el estado no cambia el registro.

Si el archivo ha cambiado, si reaparece sin una operación registrada o si falta el identificador que permitiría reconocerlo, Syncrash se detiene y lo conserva. Comprueba su procedencia y guárdalo aparte antes de reintentar.

**Recuperación en v1.0.12.** Al reparar, actualizar o retirar, Syncrash quita del registro los componentes ausentes antes de leer el resto o aplicar el parche base. Si la operación falla y alguien coloca allí una copia idéntica, se conserva. Esto incluye los registros completos y parciales reconocidos. Si el registro está bloqueado, hay que liberarlo y reintentar antes de añadir otros archivos. Una sustitución idéntica en una ruta que seguía confirmada es indistinguible. La consulta `--check-screen` respeta el bloqueo de pantalla y mantiene intacto el registro.

Las tres [regresiones de pantalla](../tests/ScreenCompatibilityTests.cs) fallaron sobre `1f1654b` y pasaron con la corrección. Pasaron los 26 casos sintéticos de pantalla con Wine 10 y Wine Mono en Linux, incluidos los de identidad de archivo. Queda repetirlos en Windows nativo y comprobar la actualización con el paquete anterior.

### Recuperación de voces

En v1.0.9 una interrupción puede dejar registradas rutas en las que Syncrash aún no escribió. Al retirar las voces, se podía borrar un WAV que alguien hubiera colocado allí después si coincidía con el catálogo. Se reprodujo en una instalación inicial en español y al pasar de español a inglés.

Desde v1.0.10, `.syncrash-voices/manifest.json` guarda qué WAV se han confirmado. El registro pendiente v3 vincula cada marca al orden, la ruta y el contenido del catálogo. Se marca un archivo después de escribirlo y se retira la marca antes de borrarlo. Si cambia el registro, la operación se detiene. Los archivos de solo lectura que habría que modificar y las carpetas bloqueadas por archivos se detectan antes del parche base.

**Reparación en v1.0.12.** Si al aplicar o retirar falta un WAV registrado, Syncrash guarda su ausencia antes de leer el resto de las grabaciones o aplicar el parche base. Si la operación falla y alguien coloca allí un archivo idéntico, la retirada lo conserva. Reinstalar un idioma que necesita esa ruta se detiene hasta que revises el archivo y lo guardes aparte. Las consultas `--check-voices` y `--check-all` mantienen intacto el registro y no crean carpetas. Las rutas relativas de voz rechazan los dos puntos incluso en sistemas donde se permiten en un nombre de archivo. Si el registro no se puede escribir, resuelve el bloqueo antes de añadir otros WAV.

Las tres [regresiones de voces](../tests/VoiceCompatibilityTests.cs) reprodujeron el borrado en el motor anterior. Con el cambio pasaron 23 pruebas de voces en Linux con Mono, incluida la instalación en español y posterior retirada tras perder una voz exclusiva del inglés. Se comprobaron también 42 combinaciones de ausencias, estados y reintentos con .NET 8. Queda validar los bloqueos de borrado en Windows.

**Archivos necesarios para las voces en v1.0.12.** Al aplicar con voces o usar `--check-voices`, si falta `Settings.ini`, elige el idioma en el juego y ciérralo antes de reintentar. Si falta `Packs/data.pak`, comprueba que seleccionaste el ejecutable de la instalación de Steam. Para un PAK ausente en `local/`, comprueba que está instalado el idioma indicado. Los avisos de archivo ausente se distinguen de los de bloqueo y contenido incompatible.

En Linux con Mono, las dos regresiones de archivos ausentes fallaron antes del cambio. Después pasaron 26 métodos de voces, incluida la retirada sin `Settings.ini` y la comprobación de bloqueos de lectura. Queda verificar los permisos de Windows.

Al instalar voces, el aplicador mantiene `Settings.ini` abierto para lectura y usa un solo idioma durante toda la operación. Si el archivo supera 1 MiB, revisa la configuración antes de reintentar. La retirada de voces no necesita este archivo.

- Si otro proceso bloquea un WAV, ciérralo y vuelve a aplicar. Desmarca la casilla si quieres retirar las voces confirmadas. Se conservan las instalaciones terminadas de la versión anterior y se admite la migración del prototipo reconocido.
- Si queda un **registro pendiente v2**, el aplicador se detiene. Ese formato solo enumera idiomas y no permite identificar qué archivos llegó a escribir. Conserva el registro y haz una copia de los WAV antes de revisar su procedencia. No elimines toda la carpeta de voces.
- Si el proceso termina entre la escritura de un WAV y su confirmación, el archivo queda sin atribuir. Si impide reinstalar, guárdalo aparte y comprueba su origen. En una ruta que seguía confirmada no se puede distinguir una sustitución externa por bytes idénticos.
