# Código y transparencia

El código de Syncrash, las recetas del parche y las instrucciones de compilación están disponibles en el [repositorio público](https://github.com/AlvaroPeyleth/Imperivm-Syncrash). Puedes revisarlos y compilar tu propia versión. La [ficha de entrega](ENTREGA_ACTUAL.md) identifica la versión, el hash y las comprobaciones de cada descarga.

- [Aplicador y compilación](../src/Syncrash) · [Fuentes de pantalla y procedencia](../src/Screen/README.md).
- [Qué modifica](TRANSPARENCIA.md) · [Versión pública y hashes](ENTREGA_ACTUAL.md).
- Código propio bajo MIT; componentes de pantalla con sus licencias y fuentes exportables desde el EXE.

En v1.0.11 el [componente de pantalla](../src/Screen/README.md#compilar-y-comprobar-la-variante) y sus fuentes se incluyen en el EXE. El proceso comprueba los hashes de ambas bibliotecas y los perfiles. Las fuentes exportadas permiten recompilar la pantalla sin conexión. El registro de instalación conserva la identidad de cada generación hasta que se sustituyen los componentes.

La [compilación 1.0.12](ENTREGA_ACTUAL.md) conserva los 30 recursos incrustados de v1.0.11, incluidas las recetas, las bibliotecas, los perfiles, el ZIP de fuentes y el mapa de voces. Las grabaciones proceden de tu instalación. La [consulta conjunta](FUNCIONAMIENTO.md#comprobar-las-protecciones) solo lee archivos locales y omite rutas personales y hashes en sus mensajes. Los resultados de versiones anteriores corresponden únicamente a los archivos que se comprobaron entonces.

Desde el 27/09/2026 no se exigen análisis antivirus periódicos para preparar entregas. Se mantienen las comprobaciones de archivos y las pruebas funcionales del aplicador. El EXE no tiene firma digital; una incidencia puede comunicarse indicando versión y mensaje recibido.

La [protección de maldición](MALDICION_EXPERIMENTAL.md) del 09/10 está integrada en la compilación normal desde `1.0.8`, con recetas por hash para instalar, actualizar y retirar individualmente la protección. Su ficha identifica las pruebas y límites de la protección; los resultados de versiones anteriores se conservan como históricos.

Los [resultados antivirus antiguos](REVISION_ANTIVIRUS.md) se conservan como historial, vinculados a su archivo. No constituyen un análisis de las versiones posteriores.
