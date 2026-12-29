using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

[DataContract]
internal sealed class VoiceFile
{
    [DataMember(Name = "destination")] public string Destination { get; set; }
    [DataMember(Name = "source")] public string Source { get; set; }
    [DataMember(Name = "size")] public int Size { get; set; }
    [DataMember(Name = "sha256")] public string Hash { get; set; }
    internal byte[] Data;
}

[DataContract]
internal sealed class VoiceLanguage
{
    [DataMember(Name = "language")] public string Language { get; set; }
    [DataMember(Name = "pak_sha256")] public string PakHash { get; set; }
    [DataMember(Name = "files")] public List<VoiceFile> Files { get; set; }
}

[DataContract]
internal sealed class VoiceCatalog
{
    [DataMember(Name = "format")] public int Format { get; set; }
    [DataMember(Name = "data_pak_sha256")] public string DataHash { get; set; }
    [DataMember(Name = "languages")] public List<VoiceLanguage> Languages { get; set; }
}

[DataContract]
internal sealed class VoiceRecord
{
    [DataMember(Name = "owner")] public string Owner { get; set; }
    [DataMember(Name = "status")] public string Status { get; set; }
    [DataMember(Name = "languages")] public List<string> Languages { get; set; }
    [DataMember(Name = "target_language")] public string Target { get; set; }
    // Only used to validate and migrate the earlier private prototype.
    [DataMember(Name = "language", EmitDefaultValue = false)] public string LegacyLanguage { get; set; }
    [DataMember(Name = "files", EmitDefaultValue = false)] public List<VoiceFile> LegacyFiles { get; set; }
    internal Dictionary<string, VoiceFile> Owned;
    internal string RecordHash;
}

internal static class VoiceCompatibility
{
    internal const string StateDirectory = ".syncrash-voices";
    internal const string Marker = StateDirectory + "/manifest.json";
    private const string Owner = "syncrash-voices-v2";
    private const string PendingOwner = "syncrash-voices-v3";
    private const string CatalogHash = "d5d347d4d7184fce57b002c7ea696dcac42d6deaed4a3510e111bcfd7b3e96d2";

    private static T ReadJson<T>(byte[] bytes)
    {
        using (var stream = new MemoryStream(bytes))
            return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
    }

    private static byte[] Json<T>(T value)
    {
        using (var stream = new MemoryStream())
        {
            new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
            return stream.ToArray();
        }
    }

    internal static VoiceCatalog Catalog()
    {
        using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Syncrash.Voices"))
        using (var memory = new MemoryStream())
        {
            if (resource == null) throw new InvalidDataException("Faltan las correspondencias de voces.");
            resource.CopyTo(memory);
            byte[] bytes = memory.ToArray();
            if (PatchEngine.HashBytes(bytes) != CatalogHash) throw new InvalidDataException("El mapa de voces no coincide con el revisado.");
            return ReadJson<VoiceCatalog>(bytes);
        }
    }

    internal static VoiceLanguage Language(VoiceCatalog catalog, string name)
    {
        foreach (VoiceLanguage language in catalog.Languages)
            if (language.Language == name) return language;
        throw new InvalidDataException("Idioma de voces no admitido. Selecciona español, italiano o inglés en el juego.");
    }

    // Check every ancestor, including the installation directory and dangling links.
    internal static string SafePath(string directory, string relative)
    {
        // Windows drive prefixes and alternate streams are never relative voice names.
        if (string.IsNullOrEmpty(relative) || relative.Contains("\\") || relative.Contains(":"))
            throw new InvalidDataException("Ruta de voces inválida.");
        foreach (string part in relative.Split('/'))
            if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Ruta de voces inválida.");
        string full = Path.GetFullPath(Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar)));
        string current = Path.GetPathRoot(full);
        foreach (string part in full.Substring(current.Length).Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            try
            {
                FileAttributes attributes = File.GetAttributes(current);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("No se modifican voces a través de enlaces o junctions: " + current);
                if ((attributes & FileAttributes.Directory) == 0 && !current.Equals(full, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Hay un archivo donde se necesita una carpeta de voces: " + current);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        return full;
    }

    private static bool Exists(string path)
    {
        if (Directory.Exists(path)) throw new IOException("Hay una carpeta donde se esperaba un archivo: " + path);
        return File.Exists(path);
    }

    private static FileStream OpenVoiceInput(string directory, string relative, string advice)
    {
        string path = SafePath(directory, relative);
        try { return File.OpenRead(path); }
        catch (IOException error)
        {
            if (!(error is FileNotFoundException) && !(error is DirectoryNotFoundException)) throw;
            throw new InvalidOperationException("No se encuentra " + relative + ". " + advice, error);
        }
    }

    private static FileStream OpenSettings(string directory)
    {
        return OpenVoiceInput(directory, "Settings.ini", "Abre el juego, elige el idioma y ciérralo antes de reintentar.");
    }

    internal static string SelectedLanguage(string directory)
    {
        using (var settings = OpenSettings(directory))
            return ReadLanguage(settings);
    }

    private static string ReadLanguage(FileStream settings)
    {
        if (settings.Length > 1024 * 1024) throw new InvalidDataException("Settings.ini es demasiado grande. Revisa la configuración del juego.");
        string selected = null, section = "";
        string raw;
        using (var reader = new StreamReader(settings, Encoding.UTF8, true, 1024, true))
        while ((raw = reader.ReadLine()) != null)
        {
            string line = raw.Trim();
            if (line.StartsWith(";") || line.StartsWith("#")) continue;
            if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
            int equals = line.IndexOf('=');
            if (section.Equals("Language", StringComparison.OrdinalIgnoreCase) && equals >= 0 &&
                line.Substring(0, equals).Trim().Equals("Default", StringComparison.OrdinalIgnoreCase))
            {
                if (selected != null) throw new InvalidDataException("Settings.ini contiene varios idiomas predeterminados.");
                selected = line.Substring(equals + 1).Trim().ToLowerInvariant();
            }
        }
        if (string.IsNullOrEmpty(selected)) throw new InvalidDataException("No se encuentra el idioma en Settings.ini. Configúralo en el juego antes de reparar las voces.");
        return selected;
    }

    // Allow other readers, but block writes to the PAK during extraction.
    internal static void LoadAudio(string directory, VoiceLanguage language, string dataHash)
    {
        using (var data = OpenVoiceInput(directory, "Packs/data.pak", "Comprueba que has elegido el gbr.exe de la instalación de Steam."))
            VerifyData(PatchEngine.HashStream(data), dataHash);
        LoadLanguagePack(directory, language);
    }

    private static void VerifyData(string verifiedHash, string expectedHash)
    {
        if (string.IsNullOrEmpty(verifiedHash) || verifiedHash != expectedHash)
            throw new InvalidDataException("data.pak no coincide con la versión de voces admitida.");
    }

    private static void LoadLanguagePack(string directory, VoiceLanguage language)
    {
        using (var stream = OpenVoiceInput(directory, "local/" + language.Language + ".pak", "Comprueba que el idioma seleccionado está instalado."))
        using (var reader = new BinaryReader(stream, Encoding.GetEncoding(28591)))
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != language.PakHash)
                    throw new InvalidDataException("El PAK de " + language.Language + " está modificado o no es compatible. No se han cambiado las voces.");
            stream.Position = 0;
            byte[] header = reader.ReadBytes(40);
            if (header.Length != 40 || Encoding.ASCII.GetString(header, 0, 17) != "HMMSYS PackFile\n\x1a")
                throw new InvalidDataException("Cabecera PAK inválida.");
            uint count = BitConverter.ToUInt32(header, 32);
            if (count == 0 || count > 100000) throw new InvalidDataException("Índice PAK inválido.");
            var index = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
            string previous = "";
            for (int i = 0; i < count; i++)
            {
                int length = reader.ReadByte(), prefix = reader.ReadByte();
                if (prefix > length || prefix > previous.Length) throw new InvalidDataException("Nombre PAK inválido.");
                byte[] tail = reader.ReadBytes(length - prefix);
                if (tail.Length != length - prefix) throw new EndOfStreamException();
                string name = previous.Substring(0, prefix) + Encoding.GetEncoding(28591).GetString(tail);
                long offset = reader.ReadUInt32(), size = reader.ReadUInt32();
                if (offset + size > stream.Length || index.ContainsKey(name)) throw new InvalidDataException("Recurso PAK inválido.");
                index.Add(name, new[] { offset, size });
                previous = name;
            }
            foreach (long[] entry in index.Values)
                if (entry[0] < stream.Position) throw new InvalidDataException("El contenido invade el índice PAK.");
            foreach (VoiceFile file in language.Files)
            {
                long[] entry;
                if (!index.TryGetValue(file.Source, out entry) || entry[1] != file.Size || file.Size <= 0 || file.Size > 16 * 1024 * 1024)
                    throw new InvalidDataException("No coincide el recurso de voz: " + file.Source);
                stream.Position = entry[0];
                file.Data = reader.ReadBytes(file.Size);
                if (file.Data.Length != file.Size || PatchEngine.HashBytes(file.Data) != file.Hash)
                    throw new InvalidDataException("La grabación no coincide con la correspondencia revisada.");
            }
        }
    }

    // Fixed-width JSON while pending. Each ASCII flag identifies one exact catalog
    // entry (destination and content). Bind the offsets to the ordered catalog.
    private sealed class Progress
    {
        private readonly string header;
        private readonly Dictionary<VoiceFile, int> offsets = new Dictionary<VoiceFile, int>();

        internal Progress(VoiceCatalog catalog)
        {
            header = "{\"owner\":\"" + PendingOwner + "\",\"status\":\"pending\",\"catalog\":\"" +
                PatchEngine.HashBytes(Json(catalog)) + "\",\"owned\":\"";
            foreach (var language in catalog.Languages)
                foreach (var file in language.Files) offsets.Add(file, header.Length + offsets.Count);
        }

        internal byte[] Snapshot(IEnumerable<VoiceFile> owned)
        {
            byte[] data = Encoding.ASCII.GetBytes(header + new string('-', offsets.Count) + "\"}");
            foreach (var file in owned) data[offsets[file]] = (byte)'X';
            return data;
        }

        internal Dictionary<string, VoiceFile> Read(byte[] data)
        {
            string text = Encoding.ASCII.GetString(data);
            if (text.Length != header.Length + offsets.Count + 2 || !text.StartsWith(header, StringComparison.Ordinal) ||
                !text.EndsWith("\"}", StringComparison.Ordinal))
                throw new InvalidDataException("El registro pendiente no corresponde al catálogo de voces.");
            var owned = Files();
            foreach (var entry in offsets)
            {
                char flag = text[entry.Value];
                if (flag == '-') continue;
                if (flag != 'X' || owned.ContainsKey(entry.Key.Destination))
                    throw new InvalidDataException("Registro pendiente de voces inválido o duplicado.");
                owned.Add(entry.Key.Destination, entry.Key);
            }
            return owned;
        }

        internal void Set(FileStream stream, VoiceFile file, bool owned)
        {
            stream.Position = offsets[file];
            stream.WriteByte((byte)(owned ? 'X' : '-'));
            stream.Flush(true);
        }
    }

    private static VoiceRecord ReadRecord(string directory, VoiceCatalog catalog)
    {
        string path = SafePath(directory, Marker);
        if (!Exists(path)) return new VoiceRecord { Owned = Files() };
        byte[] data;
        using (var input = new BinaryReader(File.OpenRead(path)))
        {
            long length = input.BaseStream.Length;
            if (length > 512 * 1024) throw new InvalidDataException("Registro de voces demasiado grande.");
            data = input.ReadBytes((int)length);
            if (data.Length != length) throw new EndOfStreamException("Registro de voces incompleto.");
        }
        VoiceRecord record = ReadJson<VoiceRecord>(data);
        if (record == null) throw new InvalidDataException("Registro de voces vacío.");
        record.RecordHash = PatchEngine.HashBytes(data);
        if (record.Owner == PendingOwner)
        {
            record.Owned = new Progress(catalog).Read(data);
            return record;
        }
        if (record.Owner == "syncrash-voice-trial-v1")
        {
            VoiceLanguage legacy = Language(catalog, record.LegacyLanguage);
            if (record.LegacyLanguage == "english" || record.LegacyFiles == null || record.LegacyFiles.Count != legacy.Files.Count)
                throw new InvalidDataException("Ensayo anterior no reconocido.");
            var expected = Files(legacy);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (VoiceFile file in record.LegacyFiles)
            {
                VoiceFile candidate;
                if (file == null || file.Destination == null || !seen.Add(file.Destination) || !expected.TryGetValue(file.Destination, out candidate) ||
                    file.Hash != candidate.Hash || file.Source != candidate.Source || file.Size != candidate.Size)
                    throw new InvalidDataException("El ensayo anterior no coincide con las voces revisadas.");
            }
            return new VoiceRecord { Owner = record.Owner, Status = "installed", Target = legacy.Language,
                Owned = expected, RecordHash = record.RecordHash };
        }
        if (record.Owner == Owner && record.Status == "pending")
            throw new InvalidDataException("El registro pendiente anterior no identifica qué voces se escribieron. Se conservan para revisión manual.");
        if (record.Owner != Owner || record.Status != "installed" || record.LegacyLanguage != null || record.LegacyFiles != null ||
            record.Languages == null || record.Languages.Count != 1 || string.IsNullOrEmpty(record.Target) || record.Languages[0] != record.Target)
            throw new InvalidDataException("Registro de voces desconocido. Se han conservado los archivos.");
        record.Owned = Files(Language(catalog, record.Target));
        return record;
    }

    private static Dictionary<string, VoiceFile> Files(VoiceLanguage language = null)
    {
        var result = new Dictionary<string, VoiceFile>(StringComparer.OrdinalIgnoreCase);
        if (language != null) foreach (var file in language.Files) result.Add(file.Destination, file);
        return result;
    }

    private static void RequireWritable(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            throw new IOException("No se pueden cambiar las voces porque " + Path.GetFileName(path) + " es de solo lectura.");
    }

    // An observed gap can be filled by a foreign WAV, even one with the same hash.
    // Persist only the remaining claims before a locked WAV or the base patch can
    // interrupt an update. Read-only checks must never publish a journal.
    private static bool Inspect(string directory, VoiceCatalog catalog, VoiceRecord record, VoiceLanguage target, bool forUpdate = false)
    {
        var owned = record.Owned;
        var wanted = Files(target);
        var present = new Dictionary<VoiceFile, string>();
        foreach (var file in owned.Values)
        {
            string path = SafePath(directory, file.Destination);
            if (Exists(path)) present.Add(file, path);
        }
        if (present.Count != owned.Count)
        {
            owned.Clear();
            foreach (var file in present.Keys) owned.Add(file.Destination, file);
            if (forUpdate)
            {
                RequireWritable(SafePath(directory, Marker));
                byte[] pending = new Progress(catalog).Snapshot(owned.Values);
                Publish(directory, Marker, pending, record.RecordHash);
                record.RecordHash = PatchEngine.HashBytes(pending);
                record.Owner = PendingOwner;
                record.Status = "pending";
            }
        }
        foreach (var entry in present)
        {
            VoiceFile file = entry.Key;
            string path = entry.Value;
            if (PatchEngine.HashFile(path) != file.Hash)
                throw new IOException("Se ha modificado una voz registrada. Se conserva: " + file.Destination);
            VoiceFile desired;
            if (forUpdate && (!wanted.TryGetValue(file.Destination, out desired) || desired.Hash != file.Hash))
                RequireWritable(path);
        }
        bool complete = record.Status == "installed" && target != null && record.Target == target.Language;
        if (target != null)
            foreach (VoiceFile file in target.Files)
            {
                if (owned.ContainsKey(file.Destination)) continue;
                complete = false;
                if (Exists(SafePath(directory, file.Destination)))
                    throw new IOException("Ya existe una voz ajena a Syncrash. Se conserva: " + file.Destination);
            }
        if (forUpdate && record.Owner != null && (!complete || record.Owner != Owner))
            RequireWritable(SafePath(directory, Marker));
        return complete;
    }

    private static void CheckRecord(string directory, string expectedHash)
    {
        string path = SafePath(directory, Marker);
        if ((Exists(path) ? PatchEngine.HashFile(path) : null) != expectedHash)
            throw new IOException("El registro de voces ha cambiado durante la operación. Revisa los archivos antes de reintentar.");
    }

    private static void Publish(string directory, string relative, byte[] data, string previousHash)
    {
        string target = SafePath(directory, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string stage = SafePath(directory, StateDirectory + "/stage-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(data, 0, data.Length);
                output.Flush(true);
            }
            if (PatchEngine.HashFile(stage) != PatchEngine.HashBytes(data)) throw new IOException("Fallo al preparar el archivo de voces.");
            SafePath(directory, relative);
            if (previousHash != null)
            {
                CheckRecord(directory, previousHash);
                File.Replace(stage, target, null);
            }
            else File.Move(stage, target); // Refuse an unowned file appearing after inspection.
        }
        finally { if (created && File.Exists(stage)) File.Delete(stage); }
    }

    private static string UpdateFiles(string directory, VoiceCatalog catalog, VoiceRecord record, VoiceLanguage target,
        Action checkClosed, Action<int> afterWrite)
    {
        var wanted = Files(target);
        var paths = new HashSet<string>(record.Owned.Keys, StringComparer.OrdinalIgnoreCase);
        paths.UnionWith(wanted.Keys);
        var progress = new Progress(catalog);
        byte[] initial = progress.Snapshot(record.Owned.Values);
        Publish(directory, Marker, initial, record.RecordHash);
        using (var journal = new FileStream(SafePath(directory, Marker), FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            if (PatchEngine.HashStream(journal) != PatchEngine.HashBytes(initial))
                throw new IOException("El registro de voces cambió antes de escribir.");
            int step = 0;
            if (afterWrite != null) afterWrite(step++);
            foreach (string key in paths)
            {
                checkClosed();
                string path = SafePath(directory, key);
                VoiceFile previous, desired;
                wanted.TryGetValue(key, out desired);
                bool exists = Exists(path);
                if (record.Owned.TryGetValue(key, out previous))
                {
                    if (exists)
                    {
                        // Keep the claim if a temporary lock prevents reading the file.
                        if (PatchEngine.HashFile(SafePath(directory, key)) != previous.Hash)
                        {
                            progress.Set(journal, previous, false);
                            throw new IOException("Una voz cambió durante la operación: " + key);
                        }
                        if (desired != null && previous.Hash == desired.Hash) continue;
                    }
                    // A crash between journal and file writes must never claim a foreign WAV.
                    progress.Set(journal, previous, false);
                    if (exists)
                    {
                        try { File.Delete(path); }
                        catch (Exception error)
                        {
                            // A reader may allow hashing but deny deletion. Only restore
                            // the original claim if that same content is still present.
                            if ((error is IOException || error is UnauthorizedAccessException) &&
                                Exists(SafePath(directory, key)) && PatchEngine.HashFile(path) == previous.Hash)
                                progress.Set(journal, previous, true);
                            throw;
                        }
                    }
                }
                else if (exists) throw new IOException("Ya existe una voz ajena a Syncrash. Se conserva: " + key);
                if (desired != null)
                {
                    Publish(directory, key, desired.Data, null);
                    progress.Set(journal, desired, true);
                }
                if (afterWrite != null) afterWrite(step++);
            }
            journal.Position = 0;
            return PatchEngine.HashStream(journal);
        }
    }

    // Tests supply their own catalog and failure hooks; production uses the embedded catalog.
    internal static bool Configure(string directory, VoiceCatalog catalog, VoiceLanguage target,
        Action checkClosed, Action applyBase, Action<int> afterWrite)
    {
        checkClosed();
        string folder = SafePath(directory, StateDirectory);
        if (File.Exists(folder)) throw new IOException("Un archivo impide acceder a la carpeta " + StateDirectory + ".");
        if (target == null && !Directory.Exists(folder)) { applyBase(); CheckRecord(directory, null); return false; }
        Directory.CreateDirectory(folder);
        using (var gate = new FileStream(SafePath(directory, StateDirectory + "/lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            try { gate.Lock(0, 1); }
            catch (IOException) { throw new PatchBusyException(); }
            try
            {
                checkClosed();
                VoiceRecord record = ReadRecord(directory, catalog);
                Inspect(directory, catalog, record, target, true);
                if (target != null)
                    foreach (VoiceFile file in target.Files)
                        if (file.Data == null || PatchEngine.HashBytes(file.Data) != file.Hash)
                            throw new InvalidDataException("Contenido de voz incompleto o alterado.");
                applyBase();
                checkClosed();
                CheckRecord(directory, record.RecordHash);
                if (record.Owner == null && target == null) return false;
                if (Inspect(directory, catalog, record, target, true) && record.Owner == Owner) return false;
                try
                {
                    string journalHash = UpdateFiles(directory, catalog, record, target, checkClosed, afterWrite);
                    checkClosed();
                    if (target == null)
                    {
                        CheckRecord(directory, journalHash);
                        File.Delete(SafePath(directory, Marker));
                    }
                    else
                    {
                        // Mark the installation complete only after checking every requested file.
                        foreach (VoiceFile file in target.Files)
                            if (PatchEngine.HashFile(SafePath(directory, file.Destination)) != file.Hash) throw new IOException("Verificación final de voces fallida.");
                        Publish(directory, Marker, Json(new VoiceRecord { Owner = Owner, Status = "installed", Languages = new List<string> { target.Language }, Target = target.Language }), journalHash);
                    }
                    return true;
                }
                catch (Exception error)
                {
                    throw new IOException("La operación de voces quedó incompleta. Mantén el juego cerrado y vuelve a aplicar. Para retirar solo las voces confirmadas, desmarca Reparar voces de unidades y aplica. " + error.Message, error);
                }
            }
            finally { gate.Unlock(0, 1); }
        }
    }

    private static string GameDirectory(string path)
    {
        string full = Path.GetFullPath(path);
        if (!Path.GetFileName(full).Equals("gbr.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            throw new FileNotFoundException("Selecciona el gbr.exe de Imperivm.");
        return Path.GetDirectoryName(full);
    }

    internal static string ConfigureGame(string path, bool enabled, Action applyBase, out bool changed)
    {
        string directory = GameDirectory(path);
        PatchEngine.RequireGameClosed();
        VoiceCatalog catalog = Catalog();
        // Keep the selected language stable on Windows without reopening Settings.ini
        // for every WAV. Removing voices must also work if the INI no longer exists.
        using (var settings = enabled ? OpenSettings(directory) : null)
        {
            VoiceLanguage target = enabled ? Language(catalog, ReadLanguage(settings)) : null;
            if (target != null) LoadAudio(directory, target, catalog.DataHash);
            changed = Configure(directory, catalog, target, PatchEngine.RequireGameClosed, applyBase, null);
            return enabled ? "Voces reparadas: " + DisplayLanguage(target.Language) + ". Si cambias de idioma, vuelve a aplicar Syncrash antes de jugar." :
                "Reparación de voces desactivada. Se han retirado los archivos registrados por Syncrash.";
        }
    }

    private static string DisplayLanguage(string value)
    {
        return value == "spanish" ? "español" : value == "italian" ? "italiano" : "inglés";
    }

    internal static bool Check(string directory, VoiceCatalog catalog, VoiceLanguage target)
    {
        return Inspect(directory, catalog, ReadRecord(directory, catalog), target);
    }

    internal static string CheckGame(string path, out bool complete)
    {
        return CheckGame(path, null, out complete);
    }

    internal static string CheckGame(string path, string verifiedDataHash, out bool complete)
    {
        return CheckLanguage(GameDirectory(path), Catalog(), verifiedDataHash, out complete);
    }

    internal static string CheckLanguage(string directory, VoiceCatalog catalog, string verifiedDataHash, out bool complete)
    {
        using (var gate = verifiedDataHash == null ? null : OpenExistingGate(directory))
        using (var settings = OpenSettings(directory))
        {
            VoiceLanguage target = Language(catalog, ReadLanguage(settings));
            if (verifiedDataHash == null) LoadAudio(directory, target, catalog.DataHash);
            else
            {
                // WithCheckedGame keeps this PAK open. Still enforce the voice path and catalog.
                SafePath(directory, "Packs/data.pak");
                VerifyData(verifiedDataHash, catalog.DataHash);
                LoadLanguagePack(directory, target);
            }
            complete = Check(directory, catalog, target);
            return complete ? "Voces instaladas y verificadas: " + DisplayLanguage(target.Language) + "." :
                "Voces pendientes de aplicar o actualizar para " + DisplayLanguage(target.Language) + ". No se ha modificado ningún archivo.";
        }
    }

    // Take exclusive read access to the existing coordination file. Configure
    // holds a shared writer, and a diagnostic must never create missing state.
    private static FileStream OpenExistingGate(string directory)
    {
        string path = SafePath(directory, StateDirectory + "/lock");
        try { return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (IOException error)
        {
            if ((error.HResult & 0xffff) == 32) throw new PatchBusyException();
            throw;
        }
    }
}
