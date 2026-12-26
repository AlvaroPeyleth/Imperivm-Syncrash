# Fuentes de pantalla adaptable

Los dos ZIP de [Sources](Sources) conservan las fuentes de pantalla del 26/09/2026, con los mismos bytes y hashes que las incrustadas en Syncrash v1.0.10. Incluyen código y comandos de compilación. Los cambios para v1.0.11 del 26 y 27/12 están en [Runtime](Runtime).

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

**27/12/2026 · Pantalla integrada en Syncrash v1.0.11.** El usuario solo necesita [Syncrash.exe](../../docs/ENTREGA_ACTUAL.md). Las dos DLL mantienen los hashes comprobados en la prueba x86. Las [instrucciones de actualización](../../docs/FUNCIONAMIENTO.md#recuperación-de-pantalla) cubren la pantalla registrada por versiones anteriores. El cambio gráfico conserva `gbr.exe`, las partidas, la simulación y la red. Falta medir su efecto en partidas reales.

### Paquete de prueba x86

**[Histórico del ZIP de prueba](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/download/pantalla-x86-2026.12.27-rc.1/Syncrash-pantalla-x86-rc1.zip)** · [Versión y suma de comprobación](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/pantalla-x86-2026.12.27-rc.1) · [Código probado `b2803e6`](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/tree/b2803e6928580822a834b5bce8a0cd3f03dd6584/src/Screen)

| Archivo | SHA256 |
| --- | --- |
| `Syncrash-pantalla-x86-rc1.zip` (14.769.050 bytes) | `88ca24df92c63ac2049b5f57a4176d25970f698aba6edd8c0b1fe8b679572537` |
| `bin/winmm.dll` | `a164cc059cb77321040eef626af9aeb2bf261c80d15bcd628497d36aab7ab34c` |
| `bin/dxwnd.dll` | `e063b8701d96bdac00b95a7528f7c55d0ddee57ba44aef05f8ff1cadeab282d9` |

El 27/12/2026, [Windows x86](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52024172049/job/160855182054) completó 115 parejas `BeginPaint` y `EndPaint` por perfil, 16 fallos simulados de Direct3D, 500 cambios de tamaño, 400 fotogramas GDI y 1.000 alternancias de foco simuladas. También se ensayaron la pérdida de foco, la minimización y la sustitución de la ventana durante la segunda pasada. La [segunda máquina](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52024172049/job/160855640101) verificó los 26 archivos del manifiesto y reconstruyó ambas DLL con idénticos hashes a partir de las fuentes del paquete. La [comprobación de las descargas públicas](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52024512533/job/160856277639) comparó el ZIP y su suma byte por byte sin iniciar sesión.

El ZIP independiente se conserva para identificar las bibliotecas originales de la prueba. El [flujo actual de Windows](../../.github/workflows/ci.yml) prepara `Syncrash.exe`, la licencia y la suma de comprobación. El EXE incluye la pantalla, los dos perfiles y las fuentes nativas.

Si probaste el ZIP manualmente, mantén esa copia aislada de la instalación normal. Syncrash respeta los archivos sin registro. La prueba de márgenes puede escribir `syncrash-screen-trial.log` en la carpeta de ejecución. El juego y los registros de jugadores quedan fuera de la descarga.

### Arranque sin monitor disponible

El proxy original llamaba a `ExitProcess` si fallaba la detección del monitor, la escala DPI o la geometría. La [variante](Runtime/proxy/init.cpp) deja que Imperivm gestione su modo de pantalla. Se comprueba el monitor y la biblioteca antes de cambiar la escala del proceso. El [ensayo de arranque](Runtime/tests/startup.cpp) utiliza el perfil real con servicios gráficos simulados y comprueba también rutas largas, bibliotecas incompletas y llamadas repetidas al cierre.

### Pérdida de la imagen durante la partida

El [presentador](Runtime/dxwnd/syncrash_presenter.h) separa las referencias antes de liberar la textura y el dispositivo para que una notificación anidada no vuelva a liberarlos. Si falla Direct3D, intenta dibujar por GDI y espera un segundo antes de recrear el dispositivo. Comprueba los bytes disponibles en cada fila y libera los bloqueos aunque falle la transferencia.

La [capa de dibujo](Runtime/dxwnd/emulateddc.cpp) conserva el contexto mientras el juego lo usa. Si se pide un reinicio en ese intervalo, la limpieza se aplaza y el resto de hilos no se bloquea. Después de un reinicio durante el dibujo, la [imagen retenida](Runtime/dxwnd/syncrash_surface.h) sigue disponible para actualizar solo parte del siguiente fotograma si se mantienen la ventana principal y el tamaño de origen. Una ventana secundaria no reemplaza esa imagen. El modo clásico libera por separado el mapa de bits y el contexto.

### Repintado de ventanas

En pantalla completa con `GDIEMULATEDC`, DxWnd 2.06.15 intentaba borrar el contexto de `BeginPaint` y omitía devolverlo a [EndPaint](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-endpaint). El [cambio](Runtime/dxwnd/syncrash_paint.h) conserva la estructura original de Windows en el hilo que la recibió. Si no se puede prestar una superficie, se mantiene el contexto de Windows. La devolución se reconoce incluso al cambiar de modo o de ventana durante la operación.

Cuando otro `GetDC` coincide con un reinicio o un dibujo en curso en otro hilo, se intenta obtener un contexto de la propia ventana. Se registran hasta ocho préstamos de reserva por hilo. Cada uno se [devuelve desde ese hilo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-releasedc) a su ventana original. Si falta la ventana o Windows tampoco proporciona un contexto, la llamada falla sin dibujar en el escritorio.

### Pérdida de foco y cierre

Los [márgenes negros](Runtime/proxy/black_borders.cpp) se ocultan al minimizar o al pasar a otra ventana. Durante una notificación puede llegar [otro evento](https://learn.microsoft.com/en-us/windows/win32/winauto/guarding-against-reentrancy-in-hook-functions). La actualización agrupa los avisos en dos pasadas como máximo. Si llega otro aviso durante la segunda, se comprueba la visibilidad sin volver a colocar márgenes. Si se destruye la ventana de juego o cambia su proceso o hilo, el auxiliar retira los márgenes y termina. La [prueba de foco](Runtime/tests/focus.cpp) incluye sucesos anidados en ambas pasadas y el cierre en plena colocación.

### Compilar y comprobar la variante

Para generar el EXE completo en Windows necesitas PowerShell 7, .NET SDK 8.0.400, las referencias de .NET Framework 4.8, Visual Studio 2022 con C++ x86, Windows SDK y 7-Zip. Desde la raíz del repositorio usa directorios de salida nuevos.

```powershell
./scripts/build-game-runtime.ps1 -OutputDirectory ./work/nativa -Package
./src/Syncrash/build.ps1 -ScreenBundleDirectory ./work/nativa/package -OutputPath ./work/completa/Syncrash.exe
./scripts/test-unified-release.ps1 -NativeDirectory ./work/nativa -OutputDirectory ./work/comprobacion
```

El [script nativo](../../scripts/build-game-runtime.ps1) descarga [v1.0.10](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/releases/tag/v1.0.10), comprueba su SHA256 y extrae las fuentes de DxWnd, los perfiles y la licencia sin ejecutar el aplicador. Las DLL anteriores se guardan aparte como datos para las pruebas de actualización. Las bibliotecas de Windows permanecen intactas. Si el entorno carece de Direct3D 9, el [ensayo](../../scripts/test-game-runtime.ps1) indica `SKIP` para el dispositivo real.

Para recompilar las DLL sin conexión, exporta **Licencias y fuentes de pantalla** desde el EXE unificado o usa `--export-screen-sources <nuevo.zip>`. Extrae el ZIP y, desde su raíz, ejecuta el siguiente comando. La carpeta `salida/package` sirve de entrada a `-ScreenBundleDirectory` en una copia del repositorio de la misma versión.

```powershell
./scripts/build-game-runtime.ps1 -OutputDirectory ./salida -UpstreamArchive ./src/Screen/Sources/dxwnd-2.06.15-source.rar -Package
```

### Evidencia de las pruebas en Windows

- **26/12/2026.** El [ensayo de arranque](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52000921786) comprobó que el control volvía al juego tras un fallo simulado de monitor. Los [ensayos de fotogramas](Runtime/tests/frames.cpp) reprodujeron [dos liberaciones de una misma textura y dispositivo simulados](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52001609372) y [la eliminación anticipada del contexto de dibujo](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52002929529). El modo clásico acumuló 64 objetos GDI en 32 reinicios originales. Con la corrección volvió al valor inicial tras 500. Los perfiles distribuidos usan la superficie persistente.
- **26/12/2026.** La [primera compilación completa](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52002285304) comprobó 180 funciones multimedia y cinco de DxWnd. Las pruebas de Direct3D 9 comprobaron color, interpolación, coma flotante y seis recreaciones. La [integración con ventanas ocultas](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003211884) cubrió 16 reinicios y 32 fotogramas por perfil. El [primer ensayo de repintado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003648687) completó 112 parejas de llamadas por perfil.
- **27/12/2026.** El [primer empaquetado](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52003913877) se detuvo porque los saltos de línea del perfil de Git diferían de la versión publicada. Se conservan ahora los bytes originales y se comparan las opciones con las ensayadas. La [primera reconstrucción](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52021971926) reprodujo ambas DLL del ZIP de 24 archivos más el manifiesto. El [ensayo de concurrencia](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52022428994) amplió a 115 repintados por perfil la [prueba de Windows](Runtime/tests/windows.cpp). El [ensayo de foco](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52022886533) reprodujo cuatro márgenes visibles al perder el foco con el código original. La corrección superó 1.000 alternancias simuladas. La [prueba de reserva por ventana](https://github.com/AlvaroPeyleth/Imperivm-Syncrash/actions/runs/52023567806/job/160853282249) comprobó en ambos perfiles la devolución de ocho contextos nativos mientras cambiaba la ventana principal y la recuperación del dibujo.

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

La [prueba de 1.0.4](../../docs/CANDIDATO_1.0.4.md) registró la reconstrucción local de las bibliotecas originales. El aplicador exige las DLL concretas fijadas por hash. Que dos máquinas con las mismas herramientas reproduzcan las bibliotecas experimentales no garantiza que otra versión del compilador, del SDK o de las dependencias produzca los mismos bytes.
