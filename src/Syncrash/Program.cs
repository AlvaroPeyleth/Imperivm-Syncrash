using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Syncrash
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SyncrashWindow());
            return 0;
        }
        var utf8 = new UTF8Encoding(false);
        try { Console.OutputEncoding = utf8; }
        catch (IOException)
        {
            // A WinForms executable can have redirected streams without a console handle.
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
        }
        if (args.Length == 2 && !string.IsNullOrWhiteSpace(args[1]) && (CurseGuard.IsCommand(args[0]) || MenuGuard.IsCommand(args[0])))
        {
            try
            {
                PatchStatus state = MenuGuard.IsCommand(args[0]) ? MenuGuard.Execute(args[0], args[1]) : CurseGuard.Execute(args[0], args[1]);
                Console.WriteLine(GuardResult(args[0], state));
                return state == PatchStatus.AlreadyInstalled ? 3 : 0;
            }
            catch (PatchBusyException error) { Console.Error.WriteLine(error.Message); return 4; }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        if (args.Length == 2 && args[0] == "--check-all" && !string.IsNullOrWhiteSpace(args[1]))
            return CheckAll(args[1], PatchEngine.WithCheckedGame<int>, ScreenCompatibility.CheckGame,
                VoiceCompatibility.CheckGame, Console.Out, Console.Error);
        if (args.Length == 1 && args[0] == "--detect-only")
        {
            try
            {
                foreach (string path in FindSteamGames()) Console.WriteLine(path);
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        if (args.Length == 2 && !string.IsNullOrWhiteSpace(args[1]) &&
            (args[0] == "--check-voices" || args[0] == "--apply-voices" || args[0] == "--remove-voices" ||
             args[0] == "--apply-with-voices" || args[0] == "--apply-all"))
        {
            try
            {
                bool changed;
                if (args[0] == "--check-voices")
                {
                    bool complete;
                    Console.WriteLine(VoiceCompatibility.CheckGame(args[1], out complete));
                    return complete ? 3 : 0;
                }
                if (args[0] == "--apply-voices" || args[0] == "--remove-voices")
                {
                    if (args[0] == "--apply-voices") PatchEngine.CheckGame(args[1]);
                    Console.WriteLine(VoiceCompatibility.ConfigureGame(args[1], args[0] == "--apply-voices", delegate { }, out changed));
                }
                else Console.WriteLine(PatchGameWithVoices(args[1], args[0] == "--apply-all", true, out changed));
                return changed ? 0 : 3;
            }
            catch (PatchBusyException error) { Console.Error.WriteLine(error.Message); return 4; }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        if (args.Length == 2 && !string.IsNullOrWhiteSpace(args[1]) &&
            args[0] == "--export-screen-sources")
        {
            try { ScreenCompatibility.ExportScreenSources(args[1]); Console.WriteLine("Licencias y fuentes guardadas."); return 0; }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        if (args.Length == 2 && !string.IsNullOrWhiteSpace(args[1]) &&
            (args[0] == "--check" || args[0] == "--check-screen" || args[0] == "--apply" ||
             args[0] == "--apply-with-screen" || args[0] == "--apply-with-smoothing" || args[0] == "--remove-screen"))
        {
            try
            {
                if (args[0] == "--remove-screen")
                {
                    Console.WriteLine(ScreenCompatibility.RemoveGame(args[1]));
                    return 0;
                }
                if (args[0] == "--check")
                {
                    string verifiedHash;
                    PatchStatus state = PatchEngine.CheckGame(args[1], out verifiedHash);
                    Console.WriteLine(PatchEngine.DescribeProtection(verifiedHash));
                    Console.WriteLine(state == PatchStatus.AlreadyInstalled ? "Parche completo instalado. Comprobación sin cambios." :
                        "Instalación compatible. Aplica el parche para instalar las protecciones que faltan. Comprobación sin cambios.");
                    return state == PatchStatus.AlreadyInstalled ? 3 : 0;
                }
                if (args[0] == "--check-screen")
                {
                    bool complete;
                    Console.WriteLine(ScreenCompatibility.CheckGame(args[1], out complete));
                    return complete ? 3 : 0;
                }
                bool changed;
                Console.WriteLine(PatchGame(args[1], args[0] == "--apply-with-screen" || args[0] == "--apply-with-smoothing", args[0] == "--apply-with-smoothing", out changed));
                return changed ? 0 : 3;
            }
            catch (PatchBusyException error) { Console.Error.WriteLine(error.Message); return 4; }
            catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        Console.Error.WriteLine("Uso: Syncrash.exe [--detect-only | --check <gbr.exe> | --check-all <gbr.exe> | --apply <gbr.exe> | --apply-with-screen <gbr.exe> | --apply-with-smoothing <gbr.exe> | --apply-with-voices <gbr.exe> | --apply-all <gbr.exe> | --check-screen <gbr.exe> | --remove-screen <gbr.exe> | --check-voices <gbr.exe> | --apply-voices <gbr.exe> | --remove-voices <gbr.exe> | --export-screen-sources <nuevo.zip>]. --apply instala solo memoria y cierres; --apply-all incluye pantalla con suavizado y voces. --test ya no aplica el parche.");
        Console.Error.WriteLine("Protección de salida de sala y emparejamiento: --check-menu-guard <gbr.exe> | --apply-menu-guard <gbr.exe> | --remove-menu-guard <gbr.exe>. Requiere los hashes exactos admitidos de Syncrash con LAA y Steam vanilla o Community v12. La aplicación normal en Steam vanilla incluye esta protección.");
        Console.Error.WriteLine("Protección de maldición: --check-curse-guard <gbr.exe> | --apply-curse-guard <gbr.exe> | --remove-curse-guard <gbr.exe>. Requiere Syncrash con LAA ya instalado y los hashes admitidos. La aplicación normal en Steam vanilla incluye esta protección y la reinstala si se retira.");
        return 2;
    }

    internal delegate int CheckInstallation(string path, Func<PatchStatus, string, string, int> inspect);
    internal delegate string CheckOption<T>(string path, T verified, out bool complete);

    internal static int CheckAll(string path, CheckInstallation check, CheckOption<PatchStatus> screen,
        CheckOption<string> voices, TextWriter output, TextWriter errors)
    {
        try
        {
            return check(path, delegate(PatchStatus status, string hash, string dataHash) {
                output.WriteLine(PatchEngine.DescribeProtection(hash));
                // Keep both diagnostics available after an individual error, but stop if busy.
                int display = CheckComponent("Pantalla", path, status, screen, output, errors);
                int audio = CheckComponent("Voces", path, dataHash, voices, output, errors);
                if (display == 1 || audio == 1) return 1;
                bool complete = status == PatchStatus.AlreadyInstalled && display == 3 && audio == 3;
                output.WriteLine(complete ? "Protecciones, pantalla y voces verificadas. No necesitas aplicar cambios." :
                    "Hay elementos pendientes. Con el juego cerrado, elige en Syncrash las opciones que quieras aplicar.");
                return complete ? 3 : 0;
            });
        }
        catch (PatchBusyException error) { errors.WriteLine(error.Message); return 4; }
        catch (Exception error)
        {
            errors.WriteLine("Instalación: " + InstallationError(error) + " No se han comprobado pantalla ni voces.");
            return 1;
        }
    }

    // System exceptions and file conflicts can include private paths. Only print fixed advice.
    private static string InstallationError(Exception error)
    {
        if (error is FileNotFoundException || error is ArgumentException)
            return "Selecciona el gbr.exe de Imperivm en Steam.";
        if (error is InvalidOperationException)
        {
            if (error.Message.StartsWith("gbr.exe no coincide", StringComparison.Ordinal))
                return "gbr.exe no es compatible. Comprueba los archivos del juego en Steam.";
            if (error.Message.StartsWith("Packs/data.pak no coincide", StringComparison.Ordinal))
                return "Packs/data.pak no coincide con la versión de Steam admitida. Verifica los archivos en Steam.";
            if (error.Message.StartsWith("No se encuentra Packs/data.pak", StringComparison.Ordinal))
                return "Falta Packs/data.pak. Revisa la carpeta del juego en Steam.";
            if (error.Message.Contains("Imperivm"))
                return "Comprueba que Imperivm está cerrado y vuelve a intentarlo.";
        }
        if (error is InvalidDataException)
            return "No se pudo validar el parche. Comprueba la copia de Syncrash y los archivos de Steam.";
        return "No se pudo comprobar el juego. Revisa el acceso a gbr.exe y Packs/data.pak e inténtalo de nuevo.";
    }

    private static int CheckComponent<T>(string name, string path, T verified, CheckOption<T> check,
        TextWriter output, TextWriter errors)
    {
        bool complete;
        string detail;
        try { detail = check(path, verified, out complete); }
        catch (PatchBusyException) { throw; }
        catch (Exception error)
        {
            string advice = name == "Pantalla" ?
                "Revisa el registro y los archivos de pantalla antes de abrir el juego." :
                "Revisa el idioma de Settings.ini, el PAK de idioma y los archivos de voces.";
            if (error is UnauthorizedAccessException) advice = "Comprueba los permisos de lectura.";
            else if (error is InvalidOperationException && error.Message.StartsWith("No se encuentra Settings.ini.", StringComparison.Ordinal))
                advice = "Falta Settings.ini. Elige el idioma en el juego y ciérralo antes de reintentar.";
            else if (error is InvalidOperationException && error.Message.StartsWith("No se encuentra local/", StringComparison.Ordinal))
                advice = "Falta el PAK de idioma en local/. Comprueba que el idioma seleccionado está instalado.";
            errors.WriteLine(name + ": no se pudo verificar. " + advice);
            return 1;
        }
        output.WriteLine(detail);
        return complete ? 3 : 0;
    }

    internal static string GuardResult(string command, PatchStatus state)
    {
        string guard = MenuGuard.IsCommand(command) ? "Protección de salida de sala y emparejamiento" : "Protección de maldición";
        bool unchanged = state == PatchStatus.AlreadyInstalled;
        if (command.StartsWith("--check-", StringComparison.Ordinal))
            return guard + (unchanged ? " instalada. Comprobación sin cambios." : " aplicable. Comprobación sin cambios.");
        if (command.StartsWith("--remove-", StringComparison.Ordinal))
            return guard + (unchanged ? " ya ausente. No se ha modificado ningún archivo." :
                " retirada. Se conservan las demás protecciones instaladas.");
        return guard + (unchanged ? " ya instalada. No se ha modificado ningún archivo." :
            " instalada. No cambia pantalla, voces ni PAK.");
    }

    internal static string PatchGameWithVoices(string exePath, bool screen, bool voices, out bool changed)
    {
        return PatchGameWithVoices(exePath, screen, voices, false, out changed);
    }

    internal static string ConfigureOptions(string exePath, bool screen, bool voices, out bool changed)
    {
        return PatchGameWithVoices(exePath, screen, voices, true, out changed);
    }

    private static string PatchGameWithVoices(string exePath, bool screen, bool voices, bool configureScreen, out bool changed)
    {
        bool baseChanged = false, voiceChanged;
        string baseResult = "";
        string voiceResult;
        try
        {
            // Check voice sources and destination conflicts before applying the base patch.
            voiceResult = VoiceCompatibility.ConfigureGame(exePath, voices, delegate {
                baseResult = configureScreen ? ScreenCompatibility.ConfigureGame(exePath, screen, out baseChanged)
                    : PatchGame(exePath, screen, screen, out baseChanged);
            }, out voiceChanged);
        }
        catch (Exception error)
        {
            if (baseResult != "") throw new IOException(baseResult + "\nLa operación de voces no terminó: " + error.Message, error);
            throw;
        }
        changed = baseChanged || voiceChanged;
        return "Ampliación de memoria y protección de cierres instaladas." + (screen ? " Pantalla adaptable con suavizado instalada." :
            configureScreen ? " Pantalla adaptable desactivada." : " Pantalla sin cambios.") + "\n" + voiceResult;
    }

    internal static string PatchGame(string exePath, bool adaptiveScreen)
    {
        bool changed;
        return PatchGame(exePath, adaptiveScreen, out changed);
    }

    internal static string PatchGame(string exePath, bool adaptiveScreen, bool smooth)
    {
        bool changed;
        return PatchGame(exePath, adaptiveScreen, smooth, out changed);
    }

    internal static string PatchGame(string exePath, bool adaptiveScreen, out bool changed)
    {
        return PatchGame(exePath, adaptiveScreen, false, out changed);
    }

    internal static string PatchGame(string exePath, bool adaptiveScreen, bool smooth, out bool changed)
    {
        if (smooth && !adaptiveScreen) throw new ArgumentException("El suavizado necesita pantalla adaptable.");
        if (adaptiveScreen) return ScreenCompatibility.ApplyGame(exePath, smooth, out changed);
        // Leave existing screen files in place when applying only the base patch.
        changed = PatchEngine.ApplyGame(exePath) != PatchStatus.AlreadyInstalled;
        return (changed ? "Parche de memoria y cierres instalado." : "El parche de memoria y cierres ya está instalado.") +
            " La configuración de pantalla no se ha cambiado.";
    }

    private const string DefaultSteamFolder = "Imperivm - Great Battles of Rome HD";

    // An unavailable drive, registry value or file must not discard other entries.
    private static T TrySteamRead<T>(Func<T> read) where T : class
    {
        try { return read(); }
        catch (IOException) { }
        catch (InvalidDataException) { }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
        catch (ArgumentException) { }
        catch (NotSupportedException) { }
        return null;
    }

    private static bool VdfIndex(string name)
    {
        return !string.IsNullOrEmpty(name) && name.All(c => c >= '0' && c <= '9');
    }

    private static IEnumerable<string> VdfValues(string text, string key)
    {
        // Ignore braces in comments and quoted values, including escaped quotes.
        const string quoted = @"""([^""\\\r\n]*(?:\\[^\r\n][^""\\\r\n]*)*)""";
        const string pattern = @"//[^\r\n]*|[{}]|" + quoted + @"(?:[ \t]*" + quoted + @"[ \t]*(?=[\r\n}""]|//|$))?";
        bool libraries = key == "path";
        string root = libraries ? "LibraryFolders" : "AppState";
        string block = null;
        bool inRoot = false, inLibrary = false;
        int depth = 0;
        for (Match match = Regex.Match(text, pattern); match.Success; match = match.NextMatch())
        {
            if (match.Value == "{")
            {
                if (depth == 0) inRoot = string.Equals(block, root, StringComparison.OrdinalIgnoreCase);
                if (depth == 1) inLibrary = VdfIndex(block);
                block = null;
                depth++;
                continue;
            }
            if (match.Value == "}")
            {
                block = null;
                if (depth > 0) depth--;
                continue;
            }
            if (!match.Groups[1].Success) continue; // Comment between a block name and its brace.
            string name = match.Groups[1].Value;
            if (!match.Groups[2].Success) { block = name; continue; }
            block = null;

            // Flat pairs are also supported. In a block, only read direct fields of
            // AppState or numbered libraries. Older lists use the number as the key.
            if (depth != 0 && !inRoot) continue;
            bool legacy = libraries && depth == 1 && VdfIndex(name);
            bool direct = depth == 0 || (libraries ? depth == 2 && inLibrary : depth == 1);
            if (legacy || (direct && name.Equals(key, StringComparison.OrdinalIgnoreCase)))
                yield return match.Groups[2].Value.Replace("\\\\", "\\");
        }
    }

    private static void AddLibrary(HashSet<string> libraries, Queue<string> pending, string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl)) return;
        string apps = TrySteamRead(delegate {
            string root = Path.GetPathRoot(path);
            // Do not resolve relative paths (including C:folder and \folder) against the current directory.
            if (string.IsNullOrEmpty(root) || (Path.DirectorySeparatorChar == '\\' && root.Length < 3)) return null;
            string directory = Path.Combine(Path.GetFullPath(path), "steamapps");
            return Directory.Exists(directory) ? directory : null;
        });
        if (apps != null && libraries.Add(apps)) pending.Enqueue(apps);
    }

    internal static List<string> FindSteamGames()
    {
        var candidates = new List<string>();
        const string key = @"HKEY_CURRENT_USER\Software\Valve\Steam";
        foreach (string value in new[] { "SteamPath", "InstallPath" })
            candidates.Add(TrySteamRead(() => Registry.GetValue(key, value, null) as string));
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            candidates.Add(TrySteamRead(() => Path.Combine(Environment.GetFolderPath(folder), "Steam")));
        foreach (DriveInfo drive in TrySteamRead(DriveInfo.GetDrives) ?? new DriveInfo[0])
        {
            string[] paths = TrySteamRead(delegate {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) return null;
                string root = drive.RootDirectory.FullName;
                return new[] { Path.Combine(root, "SteamLibrary"), Path.Combine(root, "Steam") };
            });
            if (paths != null) candidates.AddRange(paths);
        }
        return FindSteamGames(candidates, ReadSteamMetadata);
    }

    internal static string ReadSteamMetadata(string path)
    {
        using (var stream = File.OpenRead(path))
        {
            // These are small text manifests. Skip a corrupt file without materialising it.
            if (stream.Length > 8 * 1024 * 1024) throw new InvalidDataException("Metadatos de Steam demasiado grandes.");
            using (var reader = new StreamReader(stream, Encoding.UTF8, true)) return reader.ReadToEnd();
        }
    }

    private static string ReadSteamFile(string apps, string name, Func<string, string> readText)
    {
        return TrySteamRead(delegate {
            string file = Path.Combine(apps, name);
            return File.Exists(file) ? readText(file) : null;
        }) ?? "";
    }

    private static bool ValidSteamFolder(string name)
    {
        // One Windows directory name, including on hosts with different filename rules.
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.EndsWith(".", StringComparison.Ordinal) ||
            name.EndsWith(" ", StringComparison.Ordinal) || name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".IndexOf(c) >= 0))
            return false;
        return !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[1-9\u00B9\u00B2\u00B3]) *(\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string SteamGame(string apps, string folder)
    {
        if (!ValidSteamFolder(folder)) return null;
        return TrySteamRead(delegate {
            string common = Path.Combine(apps, "common");
            if (!Directory.Exists(common) || (File.GetAttributes(common) & FileAttributes.ReparsePoint) != 0)
                return null;
            string directory = Path.GetFullPath(Path.Combine(common, folder));
            if (!string.Equals(Path.GetDirectoryName(directory), common, StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                return null;
            string game = Path.Combine(directory, "gbr.exe");
            return File.Exists(game) && (File.GetAttributes(game) & FileAttributes.ReparsePoint) == 0 ? game : null;
        });
    }

    internal static List<string> FindSteamGames(IEnumerable<string> candidates, Func<string, string> readText)
    {
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>();
        foreach (string path in candidates) AddLibrary(libraries, pending, path);
        while (pending.Count > 0)
        {
            string text = ReadSteamFile(pending.Dequeue(), "libraryfolders.vdf", readText);
            foreach (string path in VdfValues(text, "path")) AddLibrary(libraries, pending, path);
        }
        var games = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string apps in libraries)
        {
            string manifest = ReadSteamFile(apps, "appmanifest_752580.acf", readText);
            string appId = VdfValues(manifest, "appid").FirstOrDefault();
            string folder = appId == null || appId == "752580" ? VdfValues(manifest, "installdir").FirstOrDefault() : null;
            string game = SteamGame(apps, folder) ?? SteamGame(apps, DefaultSteamFolder);
            if (game != null) games.Add(game);
        }
        return new List<string>(games);
    }
}
