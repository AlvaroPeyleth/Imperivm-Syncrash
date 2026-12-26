using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

internal sealed class ScreenFile
{
    internal readonly string Name, Hash;
    internal byte[] Data;
    internal ScreenFile(string name, string hash) { Name = name; Hash = hash; }
}

internal static class ScreenCompatibility
{
    internal const string MarkerName = "syncrash-screen-installation.txt";
    private const string MarkerPrefix = "Syncrash-screen-";
    private const string SmoothProfileHash = "17992547c419d5a92f6aa445eb06cdc0be5bbbdbf439132fc93c9859744bc92a";

    private const string PreviousProxy = "34a17195617d5a3a5471807053b6d566a591278dfc8c531cc89d84ce077cbcd6";
    private const string PreviousRenderer = "829edcdfbc72e2c9b06d76f1ca64eed0279f0d01ab6bb54bde80cc53d66f7e89";

    internal static ScreenFile[] ProductionFiles(bool smooth = false)
    {
        // Install the loading proxy last so the game loads only after its dependencies are in place.
        var files = new[] {
            new ScreenFile("Syncrash-screen-LICENSE.txt", "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986"),
            new ScreenFile("dxwnd.dxw", "94bfff55becb095ed0730e2e65e5598cecdb02c0704a2c7165dcbd458eebb8b5"),
            new ScreenFile("dxwnd.dll", "e063b8701d96bdac00b95a7528f7c55d0ddee57ba44aef05f8ff1cadeab282d9"),
            new ScreenFile("winmm.dll", "a164cc059cb77321040eef626af9aeb2bf261c80d15bcd628497d36aab7ab34c")
        };
        if (smooth) files[1] = new ScreenFile(files[1].Name, SmoothProfileHash);
        return files;
    }

    private static ScreenFile[] PreviousFiles(bool smooth)
    {
        var files = ProductionFiles(smooth);
        files[2] = new ScreenFile(files[2].Name, PreviousRenderer);
        files[3] = new ScreenFile(files[3].Name, PreviousProxy);
        return files;
    }

    internal static ScreenFile[] InstalledFiles(string directory)
    {
        string marker = Path.Combine(directory, MarkerName);
        if (!Exists(marker)) return ProductionFiles();
        var legacy = PreviousFiles(false);
        legacy[1] = new ScreenFile(legacy[1].Name, "d22373941271d906e49a5d66dde020be2e3bdc49cc3020ceea954420d838592a");
        legacy[2] = new ScreenFile(legacy[2].Name, "d46109c8cfa9111e33cb4136f605407beef4bbd809047b3a06792ce0e8adabc3");
        string hash = PatchEngine.HashFile(marker);
        foreach (ScreenFile[] files in new[] { ProductionFiles(), ProductionFiles(true), PreviousFiles(false), PreviousFiles(true), legacy })
            if (Confirmed(files, hash) >= 0) return files;
        throw new IOException("El registro de pantalla no corresponde a una versión admitida. Usa su aplicador original para retirarla.");
    }

    // Called with the per-directory lock held. Do not adopt unregistered files,
    // even if they contain the same bytes as the standalone graphics trial.
    internal static ScreenFile[] PreviousInstallation(string directory)
    {
        ScreenFile[] files = InstalledFiles(directory);
        return files[3].Hash == PreviousProxy ? files : null;
    }

    private static string GameDirectory(string path)
    {
        string target = Path.GetFullPath(path);
        if (!string.Equals(Path.GetFileName(target), "gbr.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Selecciona el gbr.exe del juego.");
        return Path.GetDirectoryName(target);
    }

    internal static byte[] Marker(ScreenFile[] files)
    {
        return Marker(files, All(files));
    }

    // The four bits follow the published file order. A completed installation
    // keeps the v1 record with the exact hashes of its own generation.
    private static int All(ScreenFile[] files) { return (1 << files.Length) - 1; }

    private static byte[] Marker(ScreenFile[] files, int mask)
    {
        var text = new StringBuilder(MarkerPrefix);
        text.Append(mask == All(files) ? "v1" : "p" + mask.ToString("X")).Append('\n');
        foreach (ScreenFile file in files) text.Append(file.Name).Append(' ').Append(file.Hash).Append('\n');
        return new UTF8Encoding(false).GetBytes(text.ToString());
    }

    private static int Confirmed(ScreenFile[] files, string hash)
    {
        // Only the 16 canonical records for this specific profile are accepted.
        for (int mask = All(files); mask >= 0; mask--)
            if (PatchEngine.HashBytes(Marker(files, mask)) == hash) return mask;
        return -1;
    }

    private static bool Exists(string path, bool forRemoval = false)
    {
        if (Directory.Exists(path)) throw new IOException("Hay una carpeta donde se esperaba un archivo: " + Path.GetFileName(path));
        if (!File.Exists(path)) return false;
        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("No se modifican enlaces de archivos: " + Path.GetFileName(path));
        if (forRemoval && (attributes & FileAttributes.ReadOnly) != 0)
            throw new IOException("No se puede retirar la pantalla porque " + Path.GetFileName(path) + " es de solo lectura.");
        return true;
    }

    internal static bool Inspect(string directory, ScreenFile[] files, bool forRemoval = false)
    {
        int recorded;
        return InspectFiles(directory, files, forRemoval, out recorded) == All(files);
    }

    // Missing files can be repaired. An unconfirmed file belongs to someone else,
    // even if its content is identical to one of the packaged components.
    private static int InspectFiles(string directory, ScreenFile[] files, bool forRemoval, out int recorded)
    {
        string marker = Path.Combine(directory, MarkerName);
        recorded = -1;
        if (Exists(marker, forRemoval))
        {
            recorded = Confirmed(files, PatchEngine.HashFile(marker));
            if (recorded < 0)
                throw new IOException("Hay otra configuración de pantalla instalada. Desmarca pantalla y aplica para retirarla; después marca y aplica las nuevas opciones. Los archivos se han conservado.");
        }
        int present = 0;
        for (int i = 0; i < files.Length; i++)
        {
            ScreenFile file = files[i];
            string path = Path.Combine(directory, file.Name);
            if (!Exists(path, recorded >= 0 && forRemoval)) continue;
            if (recorded < 0 || (recorded & (1 << i)) == 0)
                throw new IOException("Ya existe " + file.Name + " sin un registro de Syncrash. No se ha sustituido. Retira primero el otro mod o ensayo de pantalla.");
            if (PatchEngine.HashFile(path) != file.Hash)
                throw new IOException("Ha cambiado " + file.Name + ". No se ha sustituido ni eliminado. Conserva el archivo y revisa la instalación.");
            present |= 1 << i;
        }
        return present;
    }

    private static void CheckProgress(string directory, ScreenFile[] files, int expected, bool forRemoval)
    {
        int recorded;
        int present = InspectFiles(directory, files, forRemoval, out recorded);
        if (recorded != expected)
            throw new IOException("Ha cambiado el registro de pantalla. Se ha detenido la operación.");
        for (int i = 0; i < files.Length; i++)
            if (((expected ^ present) & (1 << i)) != 0)
                throw new IOException("Ha desaparecido " + files[i].Name + " durante la operación de pantalla.");
    }

    private static void Record(string directory, ScreenFile[] files, int previous, int next)
    {
        if (previous != next)
            Publish(Path.Combine(directory, MarkerName), Marker(files, next), previous < 0 ? null : Marker(files, previous));
    }

    private static int PublishComponent(string directory, ScreenFile[] files, int confirmed, int index)
    {
        int next = confirmed | (1 << index);
        string marker = Path.Combine(directory, MarkerName);
        if (!Exists(marker, true)) throw new IOException("Falta el registro de pantalla.");
        // A shared reader can block replacement of the record. Acquire write access
        // before publishing anything and hold it while confirming the new file.
        using (var journal = File.Open(marker, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            byte[] expected = Marker(files, confirmed);
            byte[] updated = Marker(files, next);
            if (updated.Length != expected.Length || PatchEngine.HashStream(journal) != PatchEngine.HashBytes(expected))
                throw new IOException("Ha cambiado el registro de pantalla. Se conserva.");
            Publish(Path.Combine(directory, files[index].Name), files[index].Data);
            // Only the two ASCII bytes p0..pE or v1 differ. Leave the file list untouched.
            journal.Position = MarkerPrefix.Length;
            journal.Write(updated, MarkerPrefix.Length, 2);
            journal.Flush(true);
        }
        return next;
    }

    private static int RemoveFile(string directory, ScreenFile[] files, int confirmed, int index)
    {
        int next = confirmed & ~(1 << index);
        if (next == confirmed) return confirmed;
        string path = Path.Combine(directory, files[index].Name);
        // Withdraw the claim before deleting. Never claim a file created after a crash.
        Record(directory, files, confirmed, next);
        if (!Exists(path, true)) return next;
        if (PatchEngine.HashFile(path) != files[index].Hash)
            throw new IOException("Ha cambiado " + files[index].Name + ". Se conserva.");
        try { File.Delete(path); }
        catch (Exception error)
        {
            if ((error is IOException || error is UnauthorizedAccessException) &&
                Exists(path) && PatchEngine.HashFile(path) == files[index].Hash)
                Record(directory, files, next, confirmed);
            throw;
        }
        return next;
    }

    private static Mutex Lock(string directory)
    {
        return new Mutex(false, @"Local\Syncrash-Screen-" +
            PatchEngine.HashBytes(Encoding.UTF8.GetBytes(Path.GetFullPath(directory).ToUpperInvariant())));
    }

    private static void Acquire(Mutex mutex)
    {
        bool acquired;
        try { acquired = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new PatchBusyException();
    }

    private static void Publish(string path, byte[] data, byte[] previous = null)
    {
        string stage = path + ".syncrash-" + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(data, 0, data.Length);
                output.Flush(true);
            }
            if (PatchEngine.HashFile(stage) != PatchEngine.HashBytes(data))
                throw new IOException("No coincide el archivo temporal de pantalla.");
            if (previous == null) File.Move(stage, path);
            else
            {
                if (!Exists(path, true) || PatchEngine.HashFile(path) != PatchEngine.HashBytes(previous))
                    throw new IOException("Ha cambiado el registro de pantalla. No se ha sustituido.");
                File.Replace(stage, path, null);
            }
        }
        finally { if (created && File.Exists(stage)) File.Delete(stage); }
    }

    internal static bool HasEmbeddedScreen()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        var names = new HashSet<string>(assembly.GetManifestResourceNames());
        foreach (ScreenFile file in ProductionFiles())
            if (!names.Contains("Syncrash.Screen." + file.Name)) return false;
        return names.Contains("Syncrash.Screen.SmoothProfile") && names.Contains("Syncrash.ScreenSources") && names.Contains("Syncrash.ScreenSourcesHash");
    }

    private static byte[] ReadEmbedded(string name)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (stream == null)
                throw new IOException("Esta compilación no incluye pantalla adaptable. Usa el EXE completo de Syncrash para añadirla.");
            using (var output = new MemoryStream()) { stream.CopyTo(output); return output.ToArray(); }
        }
    }

    internal static void ExportScreenSources(string destination)
    {
        byte[] data = ReadEmbedded("Syncrash.ScreenSources");
        string expected = Encoding.ASCII.GetString(ReadEmbedded("Syncrash.ScreenSourcesHash")).Trim();
        if (PatchEngine.HashBytes(data) != expected) throw new IOException("No coincide el archivo interno de licencias y fuentes.");
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new IOException("El destino ya existe. Elige otro nombre para conservarlo.");
        Publish(Path.GetFullPath(destination), data);
    }

    private static void LoadBundle(ScreenFile[] files)
    {
        if (!HasEmbeddedScreen())
            throw new IOException("Esta compilación no incluye pantalla adaptable. Usa el EXE completo de Syncrash para añadirla.");
        foreach (ScreenFile file in files)
        {
            file.Data = ReadEmbedded(file.Name == "dxwnd.dxw" && file.Hash == SmoothProfileHash ?
                "Syncrash.Screen.SmoothProfile" : "Syncrash.Screen." + file.Name);
            if (PatchEngine.HashBytes(file.Data) != file.Hash)
                throw new IOException("El componente interno de pantalla " + file.Name + " no coincide con el admitido.");
        }
    }

    internal static string ApplyGame(string path)
    {
        bool changed;
        return ApplyGame(path, out changed);
    }

    internal static string ApplyGame(string path, out bool changed)
    {
        return ApplyGame(path, false, out changed);
    }

    internal static string ApplyGame(string path, bool smooth, out bool changed)
    {
        PatchEngine.CheckGame(path);
        ScreenFile[] files = ProductionFiles(smooth);
        LoadBundle(files); // Validate the complete bundle before patching the executable.
        changed = Install(GameDirectory(path), files, () => PatchEngine.ApplyGame(path),
            () => PatchEngine.CheckGame(path), null, PreviousInstallation);
        return changed ? "Syncrash y pantalla adaptable instalados" + (smooth ? " con suavizado" : "") + ". Abre Imperivm."
            : "Syncrash y pantalla adaptable ya están instalados. No se han modificado archivos.";
    }

    internal static string CheckGame(string path, out bool complete)
    {
        PatchStatus status = PatchEngine.CheckGame(path);
        string directory = GameDirectory(path);
        ScreenFile[] files = InstalledFiles(directory);
        bool screen = Inspect(directory, files);
        bool previous = files[3].Hash == PreviousProxy;
        complete = status == PatchStatus.AlreadyInstalled && screen && !previous;
        string game = status == PatchStatus.AlreadyInstalled ? "Parche LAA instalado." :
            status == PatchStatus.UpgradeAdmitted ? "Puedes actualizar esta versión anterior de Syncrash." : "La instalación original de Steam es compatible.";
        string detail = screen && previous ? " Pantalla anterior instalada. Marca pantalla y aplica para actualizarla." :
            screen ? " Pantalla adaptable instalada" + (files[1].Hash == SmoothProfileHash ? " con suavizado." : ".") :
            !Exists(Path.Combine(directory, MarkerName)) ? " Pantalla adaptable opcional no instalada." :
            NeedsProxyRepair(directory) ? " Pantalla incompleta con winmm.dll activo. Repara o retira la pantalla antes de abrir el juego." :
            " Pantalla adaptable incompleta. Vuelve a aplicar o retírala con el juego cerrado.";
        return game + detail + " No se ha modificado ningún archivo.";
    }

    internal static string RemoveGame(string path)
    {
        PatchEngine.CheckGame(path);
        string directory = GameDirectory(path);
        bool changed = Remove(directory, InstalledFiles(directory), () => PatchEngine.CheckGame(path), null);
        return changed ? "Archivos de pantalla retirados. Se conserva gbr.exe sin cambios." :
            "No hay pantalla de Syncrash registrada. No se ha modificado ningún archivo.";
    }

    internal static string ConfigureGame(string path, bool enabled, out bool changed)
    {
        if (enabled) return ApplyGame(path, true, out changed);
        PatchEngine.CheckGame(path);
        string directory = GameDirectory(path);
        changed = Remove(directory, InstalledFiles(directory), () => PatchEngine.CheckGame(path), null,
            () => PatchEngine.ApplyGame(path));
        return "Ampliación de memoria y protección de cierres instaladas. Pantalla adaptable desactivada.";
    }

    // Called after Inspect has validated ownership and the exact installed hashes.
    // An interrupted repair must not leave the loader enabled without its DLL or profile.
    private static bool NeedsProxyRepair(string directory)
    {
        return Exists(Path.Combine(directory, "winmm.dll")) &&
            (!Exists(Path.Combine(directory, "dxwnd.dll")) || !Exists(Path.Combine(directory, "dxwnd.dxw")));
    }

    // The old record must remain valid while individual old files are removed.
    // Replace it only after every retained file also belongs to the new manifest.
    private static int Migrate(string directory, ScreenFile[] previous, ScreenFile[] files, int confirmed, Action gameClosed)
    {
        for (int i = previous.Length - 1; i >= 0; i--)
        {
            if ((confirmed & (1 << i)) == 0 || previous[i].Hash == files[i].Hash) continue;
            gameClosed();
            CheckProgress(directory, previous, confirmed, false);
            confirmed = RemoveFile(directory, previous, confirmed, i);
        }
        gameClosed();
        CheckProgress(directory, previous, confirmed, false);
        Publish(Path.Combine(directory, MarkerName), Marker(files, confirmed), Marker(previous, confirmed));
        return confirmed;
    }

    // Tests pass fixture files; production uses the pinned hashes.
    internal static bool Install(string directory, ScreenFile[] files, Func<PatchStatus> patch,
        Action gameClosed, Action<int> beforePublish, Func<string, ScreenFile[]> detectPrevious = null)
    {
        using (Mutex mutex = Lock(directory))
        {
            Acquire(mutex);
            try
            {
                gameClosed();
                ScreenFile[] previous = detectPrevious == null ? null : detectPrevious(directory);
                ScreenFile[] installed = previous ?? files;
                int recorded;
                int present = InspectFiles(directory, installed, false, out recorded);
                if (previous != null)
                {
                    if (recorded < 0 || !Exists(Path.Combine(directory, MarkerName), true))
                        throw new IOException("Falta el registro anterior de pantalla.");
                    for (int i = 0; i < files.Length; i++)
                        if ((present & (1 << i)) != 0 && previous[i].Hash != files[i].Hash)
                            Exists(Path.Combine(directory, files[i].Name), true);
                }
                else if (present != All(files) && recorded >= 0)
                {
                    Exists(Path.Combine(directory, MarkerName), true);
                    if (NeedsProxyRepair(directory)) Exists(Path.Combine(directory, "winmm.dll"), true);
                }
                foreach (ScreenFile file in files)
                    if (file.Data == null || PatchEngine.HashBytes(file.Data) != file.Hash)
                        throw new IOException("Componente de pantalla incompleto o alterado: " + file.Name);
                PatchStatus patched = patch();
                try
                {
                    gameClosed();
                    int currentRecord;
                    int confirmed = InspectFiles(directory, installed, false, out currentRecord);
                    if (currentRecord != recorded || (confirmed & ~present) != 0)
                        throw new IOException("La configuración de pantalla cambió durante el parcheo. Revisa los archivos.");
                    if (previous == null && confirmed == All(files)) return patched != PatchStatus.AlreadyInstalled;
                    Record(directory, installed, recorded, confirmed);
                    if (previous != null) confirmed = Migrate(directory, previous, files, confirmed, gameClosed);
                    if (NeedsProxyRepair(directory))
                        confirmed = RemoveFile(directory, files, confirmed, files.Length - 1);
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (beforePublish != null) beforePublish(i);
                        gameClosed();
                        CheckProgress(directory, files, confirmed, false);
                        if ((confirmed & (1 << i)) != 0) continue;
                        confirmed = PublishComponent(directory, files, confirmed, i);
                    }
                    CheckProgress(directory, files, All(files), false);
                    return true;
                }
                catch (Exception error)
                {
                    throw new IOException("El parche del ejecutable quedó instalado, pero la pantalla no se completó. " +
                        "Vuelve a aplicar o desmarca pantalla y aplica para retirar los archivos registrados. Detalle: " + error.Message, error);
                }
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    internal static bool Remove(string directory, ScreenFile[] files, Action gameClosed, Action<int> beforeDelete,
        Func<PatchStatus> patch = null)
    {
        using (Mutex mutex = Lock(directory))
        {
            Acquire(mutex);
            try
            {
                gameClosed();
                int recorded;
                int present = InspectFiles(directory, files, true, out recorded);
                string marker = Path.Combine(directory, MarkerName);
                bool patched = patch != null && patch() != PatchStatus.AlreadyInstalled;
                int currentRecord;
                int confirmed = InspectFiles(directory, files, true, out currentRecord);
                if (currentRecord != recorded || (confirmed & ~present) != 0)
                    throw new IOException("La configuración de pantalla cambió durante el parcheo. Revisa los archivos.");
                if (recorded < 0) return patched;
                try
                {
                    gameClosed();
                    Record(directory, files, recorded, confirmed);
                    // Remove the loading proxy first; keep the record until removal finishes.
                    for (int i = files.Length - 1; i >= 0; i--)
                    {
                        if (beforeDelete != null) beforeDelete(i);
                        gameClosed();
                        CheckProgress(directory, files, confirmed, true);
                        confirmed = RemoveFile(directory, files, confirmed, i);
                    }
                    CheckProgress(directory, files, 0, true);
                    File.Delete(marker);
                    return true;
                }
                catch (Exception error)
                {
                    throw new IOException("La retirada de pantalla no se completó. Conserva el registro y vuelve a intentarlo con el juego cerrado. Detalle: " + error.Message, error);
                }
            }
            finally { mutex.ReleaseMutex(); }
        }
    }
}
