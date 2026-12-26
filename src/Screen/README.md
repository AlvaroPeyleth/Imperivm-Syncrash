# Fuentes de pantalla adaptable

Código nativo probado el 26/09/2026 y conservado con el aplicador
del 27/09. Los ZIP contienen únicamente fuentes de texto y comandos de
compilación; no incluyen DLL, ejecutables del juego, partidas ni registros.
Se conservan como archivos fuente para mantener los mismos bytes y hashes que
las fuentes incrustadas y verificadas en el EXE.

- `Sources/proxy-source.zip`: fuentes completas del proxy, geometría de pantalla,
  márgenes negros, pruebas y `build-proxy.cmd`. Crear una carpeta `build` junto
  a `source` antes de ejecutar el comando.
- `Sources/syncrash-dxwnd-changes.zip`: cambios de DxWnd, superficie persistente,
  presentación GPU, pruebas y receta de compilación. Seguir su
  `BUILD-AND-CHANGES.txt` sobre las fuentes upstream indicadas abajo.
- `profiles/dxwnd-smooth.dxw`: perfil GPU usado por la casilla de pantalla.
  Se instala como `dxwnd.dxw`. El otro perfil conserva el modo sin filtro para
  las órdenes avanzadas de prueba; no se muestran dos opciones en la interfaz.
- `LICENSE` y `PROVENANCE.txt`: GPL y procedencia del componente nativo,
  independientes de la licencia MIT del aplicador C#.

## Estabilidad durante el juego

**27/12/2026 · Código experimental en evaluación.** La descarga v1.0.10 conserva sus componentes y hashes originales. Los archivos de [Runtime](Runtime) se superponen a las fuentes de los ZIP para construir la variante de prueba. Se mantiene la licencia [GPL de DxWnd](LICENSE). No se cambia `gbr.exe`, el instalador, las partidas ni los recursos de Imperivm.

### Arranque sin monitor disponible

En el proxy de v1.0.10, si fallaba la detección del monitor, la escala DPI o la geometría, `InitDxWnd` terminaba el juego con `ExitProcess(ERROR_NOT_SUPPORTED)`. La [variante de prueba](Runtime/proxy/init.cpp) devuelve el control al juego sin activar la pantalla adaptable. En ese caso el propio juego vuelve a gestionar su modo de pantalla. Una ruta truncada, una biblioteca opcional ausente o una inicialización incompleta tampoco deben dejar activa parte de la capa gráfica.

[El ensayo de arranque](Runtime/tests/startup.cpp) utiliza el perfil real con servicios gráficos simulados. Comprueba el retorno tras el fallo del monitor, las rutas límite, una biblioteca incompleta y la entrada y salida correctas con el perfil normal. [El script de Windows x86](../../scripts/test-game-runtime.ps1) prepara las fuentes en una carpeta nueva, ejecuta los ensayos y compila el componente con Visual C++ 2022. No inicia Imperivm. La prueba real de arranque sigue pendiente. El [primer ensayo alojado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52000921786) comprobó la salida sin monitor y compiló el proxy. La siguiente variante aplaza el cambio de DPI hasta validar tanto la pantalla como el componente opcional.

### Pérdida de la imagen durante la partida

El [presentador](Runtime/dxwnd/syncrash_presenter.h) desvincula las referencias antes de liberarlas. Si Direct3D envía otro mensaje durante esa liberación, el segundo reinicio no puede volver a liberar los mismos recursos. La [capa de dibujo](Runtime/dxwnd/emulateddc.cpp) mantiene el contexto de dibujo válido desde la primera adquisición hasta la última devolución, incluso en llamadas anidadas. Si llega una petición de reinicio en ese intervalo o desde otro hilo, no bloquea la ventana y aplaza la limpieza. Un hilo auxiliar que dibuje primero puede usar GDI sin quedarse con la superficie del hilo de la ventana. El perfil clásico libera su mapa de bits y su contexto por separado.

El 27/12 se amplió la protección al intervalo completo entre obtener el contexto y devolverlo. Si otro hilo solicitaba un reinicio justo al terminar el dibujo, la devolución podía quedar sin contabilizar y bloquear los fotogramas posteriores. El hilo que dibuja conserva la propiedad hasta la última devolución. Los otros hilos pueden pedir un reinicio sin esperar. La devolución se reconoce también si cambia el modo gráfico o la ventana asociada al escritorio.

Solo la ventana principal puede usar la imagen persistente. Las ventanas secundarias conservan sus propios contextos de Windows. Si el reinicio llega en pleno dibujo, se reutilizan los píxeles para el siguiente repintado parcial siempre que se mantengan la ventana y el tamaño de origen. El ensayo comprueba las devoluciones simultáneas con y sin reinicio, un cambio de modo y una ventana secundaria en el mismo hilo y en otro.

Al perder el dispositivo o fallar una transferencia, se descarta el estado gráfico fallido, se intenta presentar la imagen original por GDI y se espera un segundo antes de volver a probar la GPU. Se mantienen los píxeles internos y las opciones de la partida. El mismo límite de reintentos se aplica si el propio controlador pide reiniciar durante la creación. Se conserva el resultado real de la copia por GDI, se comprueba el espacio de cada fila antes de copiar y se libera cada bloqueo adquirido.

[El ensayo de fotogramas](Runtime/tests/frames.cpp) compara la misma secuencia de liberación con las fuentes de v1.0.10 y con el código en desarrollo. Utiliza mapas de bits GDI reales y dobles de Direct3D con fallos controlados. [La ejecución del 26/12](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52001609372) reprodujo dos liberaciones de la misma textura y del dispositivo en la versión anterior frente a una por recurso con el cambio. Pasaron 16 fallos simulados, 500 cambios de tamaño y 400 fotogramas GDI. No se ha atribuido a este mecanismo un cierre de partida concreto.

Si durante un reinicio o desde otro hilo llega un segundo `GetDC`, la superficie del primer dibujo puede seguir ocupada. La variante pide a Windows un contexto de la propia ventana. Registra hasta ocho préstamos de reserva por hilo y devuelve cada uno a su ventana original, incluso si cambia el modo gráfico. Si falta la ventana o Windows tampoco puede entregar un contexto, la llamada falla sin dibujar en el escritorio. El [ensayo de ventanas](Runtime/tests/windows.cpp) comprueba el dibujo anterior y la recuperación tras el cambio. Este caso se añadió después de la [prueba de foco](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52022886533), que reprodujo cuatro márgenes visibles al perder el foco con el código original y superó 1.000 alternancias simuladas con la corrección.

### Pérdida de foco y cierre

Los [márgenes negros](Runtime/proxy/black_borders.cpp) se ocultan al minimizar o al pasar a otra ventana. Durante una notificación de Windows puede llegar [otro evento](https://learn.microsoft.com/en-us/windows/win32/winauto/guarding-against-reentrancy-in-hook-functions) antes de terminar el primero. La variante agrupa esos avisos y vuelve a comprobar el estado una vez. Si se destruye la ventana de juego o cambia su propietario, cierra los márgenes y finaliza el hilo auxiliar. [La prueba de foco](Runtime/tests/focus.cpp) simula estos avisos, incluidos la pérdida de foco y el cierre en mitad de la colocación de un margen.

### Compilar y comprobar la variante

En Windows con PowerShell 7, Visual Studio 2022 para C++ x86, Windows SDK y 7-Zip, ejecutar `./scripts/build-game-runtime.ps1 -OutputDirectory <directorio-nuevo>`. Para trabajar sin red se puede añadir `-UpstreamArchive <ruta-al-rar>`. Por defecto, el [script de compilación](../../scripts/build-game-runtime.ps1) verifica el SHA256 de [Syncrash v1.0.10](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.10) y extrae las fuentes de DxWnd, su licencia y el perfil con suavizado de los recursos, sin ejecutar el aplicador. Comprueba el hash del RAR en ambos casos.

La prueba del SDK intenta crear una ventana oculta y un dispositivo Direct3D 9. Cuando el entorno carece de ese dispositivo se indica `SKIP`. El script compila `bin/winmm.dll` y `bin/dxwnd.dll` por separado de las pruebas, y comprueba su arquitectura y las funciones requeridas. La [primera compilación completa](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52002285304) pasó las pruebas con Direct3D 9 de Windows, incluidos color, interpolación, estado de coma flotante y seis recreaciones, y verificó las 180 funciones multimedia con nombre y las cinco funciones usadas de DxWnd.

La [prueba de duración del contexto](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52002929529) registró una llamada exitosa a `DeleteDC` antes de devolver el contexto en el código original. La variante lo mantuvo válido durante el dibujo, incluso con dos adquisiciones y un cambio de ventana. Un hilo auxiliar pudo entregar el primer fotograma y ceder el siguiente al principal. El modo clásico acumuló 64 objetos GDI en 32 reinicios con las fuentes originales. La variante volvió al valor inicial tras 500. Los dos perfiles distribuidos usan la superficie persistente, de modo que la cifra del modo clásico no describe una partida normal.

[El ensayo de integración](Runtime/tests/windows.cpp) usa dos ventanas ocultas de Windows por perfil y un mensaje de prueba para solicitar el reinicio durante el dibujo. En la [prueba del 26/12](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003211884) se completaron 16 reinicios y 32 fotogramas por perfil con GDI y Direct3D 9 de Windows. La prueba de partida sigue pendiente.

### Repintado de ventanas

Los dos perfiles usan `GDIEMULATEDC`. En DxWnd 2.06.15, la ruta de pantalla completa intentaba borrar el contexto de `BeginPaint` y terminaba la operación sin entregárselo a [EndPaint](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-endpaint). El [cambio de repintado](Runtime/dxwnd/syncrash_paint.h) conserva los datos originales de Windows en el hilo que los recibió. Devuelve cada contexto incluso si cambia el modo de pantalla o falla la presentación. Si no puede prestar una superficie, deja el contexto original al juego. La compilación comprueba el SHA256 de `user32.cpp` antes de adaptar sus llamadas en la carpeta temporal.

El [ensayo de repintado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003648687) completó 112 parejas de `BeginPaint` y `EndPaint` por perfil, con anidamiento de hasta diez niveles y un reinicio durante el dibujo. Comprobó la estructura completa entregada a Windows en cada llamada. No se modifican las bibliotecas de Windows.

### Paquete de prueba x86

La opción `-Package` crea `package` en la carpeta de salida. El [flujo de Windows](../../.github/workflows/ci.yml) prepara `Syncrash-pantalla-x86` en GitHub Actions. Incluye las dos DLL, el perfil con suavizado, las fuentes correspondientes con sus licencias, las pruebas y `SHA256SUMS.txt`. Una segunda máquina descarga el paquete, verifica el manifiesto y vuelve a compilar las DLL solo con sus fuentes para comparar los hashes.

El [primer intento de empaquetado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003913877) se detuvo porque el perfil de Git no conservaba los mismos bytes que la versión publicada. Desde el 27/12 se extraen el perfil y la licencia originales sin ejecutar el aplicador. Se comprueban ambos hashes y las opciones del perfil frente a las usadas en los ensayos. La [primera generación del ZIP](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52021971926/job/160848189143) confirmó que las opciones coincidían. La [segunda máquina](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52021971926/job/160848682252) verificó sus 24 archivos y reprodujo ambas DLL byte por byte usando el contenido de `fuentes`. La [prueba de concurrencia del 27/12](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52022428994) repitió la reconstrucción en otra máquina y completó 115 repintados por perfil, incluidos los cambios de modo y la intervención simultánea de otro hilo.

**Variante para una copia aislada de prueba de Steam sin mods.** No sobrescribir una instalación existente. El aplicador v1.0.10 solo acepta los hashes publicados de su versión y no gestiona estas bibliotecas experimentales. El paquete no contiene el juego, el aplicador, partidas ni registros.

## Base upstream

Se necesita el [archivo oficial de fuentes de DxWnd 2.06.15](https://sourceforge.net/projects/dxwnd/files/Sources/v2_06_15_src.rar/),
SHA256 `c0f7632332c5389a1876b0c561286b82594729c192d72e5b9d815f1828f70d38`.
El EXE completo también contiene ese archivo, exportable desde «Licencias y
fuentes de pantalla». No se añade el archivo upstream ni sus bibliotecas
precompiladas a Git. Las herramientas Microsoft son requisitos externos.

| Archivo fuente | SHA256 |
| --- | --- |
| proxy-source.zip | `9ff1a14853c56f5d97102486e844e5e7184b9077b857c10f0e715a990d60f2d8` |
| syncrash-dxwnd-changes.zip | `a513116c3d82dc6a4d857b097f8ee23b10df3b341674c8cdd815c1e9620b6a26` |

La reconstrucción desde upstream más estos cambios se comprobó localmente.
No se ha comprobado que las compilaciones nativas sean idénticas con otras fechas o herramientas:
el build del aplicador exige las DLL exactas fijadas por hash. La [ficha del
candidato](../../docs/CANDIDATO_1.0.4.md) distingue esa limitación de la
reproducibilidad del EXE C# con sus entradas nativas verificadas.
