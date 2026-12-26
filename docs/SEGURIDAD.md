# Código y transparencia

El código de Syncrash, las recetas del parche y las instrucciones de compilación están disponibles en el [repositorio público](https://github.com/AlvaroPeyleth/Imperivm-Syncrash). Puedes revisarlos y compilar tu propia versión. La [ficha de entrega](ENTREGA_ACTUAL.md) identifica la versión, el hash y las comprobaciones de cada descarga.

- [Aplicador y compilación](../src/Syncrash) · [Fuentes de pantalla y procedencia](../src/Screen/README.md).
- [Qué modifica](TRANSPARENCIA.md) · [Versión pública y hashes](ENTREGA_ACTUAL.md).
- Código propio bajo MIT; componentes de pantalla con sus licencias y fuentes exportables desde el EXE.

El [ZIP de pantalla x86](../src/Screen/README.md#paquete-de-prueba-x86) incluye las fuentes correspondientes, las licencias y el manifiesto de integridad. Se verificó en otra máquina Windows que las fuentes del paquete reproducen ambas DLL. Los resultados corresponden a esa versión gráfica. El aplicador sigue aceptando únicamente los componentes fijados para v1.0.10.

La [versión 1.0.10](ENTREGA_ACTUAL.md) sigue siendo experimental. Usa la extracción y el mapa de rutas y hashes de v1.0.5; las grabaciones proceden de tu instalación y no están dentro del EXE. Las pruebas y los análisis de versiones anteriores solo corresponden a los archivos que se comprobaron entonces.

Desde el 27/09/2026 no se exigen análisis antivirus periódicos para preparar entregas. Se mantienen las comprobaciones de archivos y las pruebas funcionales del aplicador. El EXE no tiene firma digital; una incidencia puede comunicarse indicando versión y mensaje recibido.

La [protección de maldición](MALDICION_EXPERIMENTAL.md) del 09/10 está integrada en la compilación normal desde `1.0.8`, con recetas por hash para instalar, actualizar y retirar individualmente la protección. Su ficha identifica las pruebas y límites de la protección; los resultados de versiones anteriores se conservan como históricos.

Los [resultados antivirus antiguos](REVISION_ANTIVIRUS.md) se conservan como historial, vinculados a su archivo. No constituyen un análisis de las versiones posteriores.
