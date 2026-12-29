using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal enum PatchStatus { OriginalAdmitted, AlreadyInstalled, Applied, UpgradeAdmitted }

internal sealed class PatchSpec
{
    internal readonly string SourceHash, ResultHash, PakHash, RecipeHash;
    internal readonly int SourceBytes, ResultBytes;
    internal readonly bool IsUpgrade;

    internal PatchSpec(string sourceHash, string resultHash, string pakHash,
        string recipeHash, int sourceBytes, int resultBytes, bool isUpgrade = false)
    {
        SourceHash = sourceHash;
        ResultHash = resultHash;
        PakHash = pakHash;
        RecipeHash = recipeHash;
        SourceBytes = sourceBytes;
        ResultBytes = resultBytes;
        IsUpgrade = isUpgrade;
    }
}

internal sealed class PatchBusyException : IOException
{
    internal PatchBusyException() : base("Otra instancia de Syncrash está aplicando el parche a esta ruta. Espera a que termine.") { }
}

internal sealed class PatchOperationException : IOException
{
    internal PatchOperationException(string message, Exception cause) : base(message, cause) { }
}

internal static class PatchEngine
{
    // Keep production hashes fixed; tests pass their own spec to Check/Apply.
    private static readonly PatchSpec Production = new PatchSpec(
        "72b09d1abd4f311efe4213a9a1110185519bde4db4ee57769d346b475c748473",
        "f34b4684bf65eab26fa7e6f65ec5ffd196846d7fb4f0c0501a620cf9f280db04",
        "6926c286b8e44dba9244723fbcd153a3ee8fc28633e3c22cc49c27d206c96d50",
        "c4a11d6a7b3fb4f935be0f338e3d57c8b4fe676b51ea7204d4d2569c5eaf7bea",
        4456448, 4460544);

    private static readonly PatchSpec UpgradeV2 = new PatchSpec(
        "752c95a475e62b0d61d88ec9fb7fabc07758cb217ab152d78651385a5de3d2cc",
        Production.ResultHash, Production.PakHash,
        "d1706177fb230899c89a268611b5d097420c40f27d1d149471ba38af17b55447",
        4460544, 4460544, true);

    private static readonly PatchSpec UpgradeLaa = new PatchSpec(
        CurseGuard.BeforeHash, Production.ResultHash, Production.PakHash,
        "e32b83296a76b6b762ff0021a6afbdb1565ed0a1faa32a399b668c529c28363c",
        4460544, 4460544, true);

    internal static PatchSpec SelectGameSpec(string currentHash)
    {
        if (currentHash == MenuGuard.Rc1Hash) return MenuGuard.Spec(currentHash, MenuGuard.NewHash, Production.PakHash, "menu-rc1");
        if (currentHash == MenuGuard.Rc1WithoutCurseHash) return MenuGuard.Spec(currentHash, MenuGuard.NewHash, Production.PakHash, "upgrade-rc1-minus");
        return currentHash == MenuGuard.OldHash ? MenuGuard.Upgrade(Production.PakHash) : currentHash == MenuGuard.WithoutCurseHash ? MenuGuard.RestoreCurse(Production.PakHash) : currentHash == UpgradeLaa.SourceHash ? UpgradeLaa : SelectSpec(currentHash, Production, UpgradeV2);
    }

    internal static PatchSpec SelectSpec(string currentHash, PatchSpec original, PatchSpec upgrade)
    {
        return currentHash == upgrade.SourceHash ? upgrade : original;
    }

    internal static PatchStatus CheckGame(string path)
    {
        string hash;
        return CheckGame(path, out hash);
    }

    internal static PatchStatus CheckGame(string path, out string verifiedHash)
    {
        string target = TargetPath(path);
        PatchSpec spec = SelectGameSpec(HashFile(target));
        PatchStatus status = Check(target, spec, LoadEmbeddedRecipe(spec), RequireGameClosed);
        verifiedHash = status == PatchStatus.AlreadyInstalled ? spec.ResultHash : spec.SourceHash;
        return status;
    }

    // Keep the validated PAK open for all parts of one read-only diagnosis.
    internal static T WithCheckedGame<T>(string path, Func<PatchStatus, string, string, T> inspect)
    {
        return WithCheckedGame(path, null, null, RequireGameClosed, inspect);
    }

    internal static T WithCheckedGame<T>(string path, PatchSpec spec, byte[] rawRecipe, Action gameClosed,
        Func<PatchStatus, string, string, T> inspect)
    {
        string target = TargetPath(path);
        using (var mutex = new Mutex(false, MutexName(target)))
        {
            Acquire(mutex);
            try
            {
                string hash = HashFile(target);
                if (spec == null) spec = SelectGameSpec(hash);
                // Reject unrelated executables before opening any game data.
                RequireKnownExecutable(hash, spec);
                return CheckCore(target, spec, rawRecipe ?? LoadEmbeddedRecipe(spec), gameClosed, inspect);
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    // Report the state that actually passed CheckCore, including partial RC1 installations.
    internal static string DescribeProtection(string verifiedHash)
    {
        if (verifiedHash == Production.SourceHash)
            return "0/6 protecciones de Syncrash. El ejecutable de Steam sigue sin parchear.";
        bool curse = verifiedHash == MenuGuard.OldHash || verifiedHash == MenuGuard.Rc1Hash || verifiedHash == Production.ResultHash;
        bool match = verifiedHash == MenuGuard.WithoutCurseHash || verifiedHash == Production.ResultHash;
        bool room = match || verifiedHash == MenuGuard.Rc1Hash || verifiedHash == MenuGuard.Rc1WithoutCurseHash;
        bool laa = curse || room || verifiedHash == UpgradeLaa.SourceHash;
        if (!laa && verifiedHash != UpgradeV2.SourceHash)
            throw new InvalidDataException("No se conoce el estado de las protecciones de este ejecutable.");
        int total = 3 + (curse ? 1 : 0) + (room ? 1 : 0) + (match ? 1 : 0);
        return total + "/6 protecciones de Syncrash. Objetos 3/3, maldición " + (curse ? "sí" : "no") +
            ", salida de sala " + (room ? "sí" : "no") + ", emparejamiento " + (match ? "sí" : "no") +
            ". Memoria ampliada (LAA) " + (laa ? "sí." : "no.");
    }

    internal static PatchStatus ApplyGame(string path)
    {
        string target = TargetPath(path);
        PatchSpec spec = SelectGameSpec(HashFile(target));
        // Apply checks the selected source again inside its mutex and before replacement.
        return Apply(target, spec, LoadEmbeddedRecipe(spec), RequireGameClosed, null, null);
    }

    internal static byte[] LoadEmbeddedRecipe(PatchSpec spec)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(spec.SourceHash == MenuGuard.Rc1Hash ? "Syncrash.menu-rc1" : spec.SourceHash == MenuGuard.Rc1WithoutCurseHash ? "Syncrash.upgrade-rc1-minus" : spec.SourceHash == MenuGuard.OldHash ? "Syncrash.menu-guard" : spec.SourceHash == MenuGuard.WithoutCurseHash ? "Syncrash.curse-with-menu" : spec == UpgradeLaa ? "Syncrash.upgrade-laa" : spec == UpgradeV2 ? "Syncrash.UpgradeV2" : "Syncrash.Recipe"))
        {
            if (stream == null) throw new InvalidDataException("Falta la receta interna de Syncrash.");
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }
    }

    internal static string HashFile(string path)
    {
        using (var stream = File.OpenRead(path)) return HashStream(stream);
    }

    internal static string HashStream(Stream stream)
    {
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream));
    }

    internal static string HashBytes(byte[] bytes)
    {
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(bytes));
    }

    private static string Hex(byte[] bytes)
    {
        return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }

    private static byte[] HexBytes(string hex)
    {
        if (hex == null || hex.Length % 2 != 0 || !Regex.IsMatch(hex, "^[0-9a-f]*$"))
            throw new InvalidDataException("Receta de parche inválida.");
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return bytes;
    }

    internal static Recipe ReadRecipe(byte[] raw, PatchSpec spec)
    {
        if (raw == null || HashBytes(raw) != spec.RecipeHash)
            throw new InvalidDataException("La receta interna no coincide con la versión admitida.");
        using (var memory = new MemoryStream(raw))
        {
            var serializer = new DataContractJsonSerializer(typeof(Recipe));
            Recipe recipe;
            try { recipe = serializer.ReadObject(memory) as Recipe; }
            catch (SerializationException error) { throw new InvalidDataException("Receta interna truncada o inválida.", error); }
            if (recipe == null || recipe.Schema != "syncrash-exact-delta-v1" ||
                recipe.SourceSha != spec.SourceHash || recipe.ResultSha != spec.ResultHash ||
                recipe.SourceBytes != spec.SourceBytes || recipe.ResultBytes != spec.ResultBytes ||
                recipe.Patches == null || recipe.AppendNonzero == null)
                throw new InvalidDataException("Receta interna incompatible.");
            return recipe;
        }
    }

    internal static byte[] BuildImage(byte[] source, Recipe recipe, PatchSpec spec)
    {
        if (source.Length != spec.SourceBytes || HashBytes(source) != spec.SourceHash)
            throw new InvalidDataException("El ejecutable no coincide con el archivo de entrada admitido.");
        if (recipe.ResultBytes < source.Length || recipe.ResultBytes != spec.ResultBytes)
            throw new InvalidDataException("Longitud de salida inválida.");
        var result = new byte[recipe.ResultBytes];
        Buffer.BlockCopy(source, 0, result, 0, source.Length);
        int lastEnd = 0;
        var all = new List<PatchEntry>();
        all.AddRange(recipe.Patches);
        all.AddRange(recipe.AppendNonzero);
        foreach (PatchEntry entry in all)
        {
            if (entry == null) throw new InvalidDataException("Entrada de receta vacía.");
            byte[] before = HexBytes(entry.Before);
            byte[] after = HexBytes(entry.After);
            if (entry.Offset < lastEnd || entry.Offset < 0 || before.Length != after.Length ||
                (long)entry.Offset + after.Length > result.Length)
                throw new InvalidDataException("Rangos de receta inválidos o solapados.");
            for (int i = 0; i < after.Length; i++)
            {
                if (result[entry.Offset + i] != before[i])
                    throw new InvalidDataException("Los bytes originales no coinciden con la receta.");
                result[entry.Offset + i] = after[i];
            }
            lastEnd = entry.Offset + after.Length;
        }
        if (HashBytes(result) != spec.ResultHash)
            throw new InvalidDataException("La imagen reconstruida no coincide con el hash verificado.");
        return result;
    }

    internal static void RequireGameClosed()
    {
        Process[] processes;
        try { processes = Process.GetProcessesByName("gbr"); }
        catch (Exception error) { throw new InvalidOperationException("No se pudo comprobar si Imperivm está cerrado. No se ha aplicado el parche.", error); }
        try
        {
            if (processes.Length != 0)
                throw new InvalidOperationException("Cierra Imperivm antes de aplicar el parche.");
        }
        finally { foreach (Process process in processes) process.Dispose(); }
    }

    private static string TargetPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Indica la ruta de gbr.exe.");
        string target = Path.GetFullPath(path);
        if (!string.Equals(Path.GetFileName(target), "gbr.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target))
            throw new FileNotFoundException("Selecciona el gbr.exe de Imperivm Steam.");
        return target;
    }

    private static FileStream OpenDataPak(string path)
    {
        try { return File.OpenRead(path); }
        catch (IOException error)
        {
            if (!(error is FileNotFoundException) && !(error is DirectoryNotFoundException)) throw;
            throw new InvalidOperationException("No se encuentra Packs/data.pak. Comprueba que has elegido el gbr.exe de la instalación de Steam. No se ha parcheado nada.", error);
        }
    }

    private static void RequireKnownExecutable(string hash, PatchSpec spec)
    {
        if (hash != spec.SourceHash && hash != spec.ResultHash)
            throw new InvalidOperationException("gbr.exe no coincide con el Steam original, Syncrash anterior o el resultado admitido. No se ha parcheado nada.");
    }

    private static PatchStatus CheckCore(string target, PatchSpec spec, byte[] rawRecipe, Action gameClosed)
    {
        return CheckCore(target, spec, rawRecipe, gameClosed, (status, hash, pakHash) => status);
    }

    private static T CheckCore<T>(string target, PatchSpec spec, byte[] rawRecipe, Action gameClosed,
        Func<PatchStatus, string, string, T> inspect)
    {
        string pak = Path.Combine(Path.GetDirectoryName(target), "Packs", "data.pak");
        // AlreadyInstalled has no second check. Keep the validated PAK open until the decision.
        using (var data = OpenDataPak(pak))
        {
            if (HashStream(data) != spec.PakHash)
                throw new InvalidOperationException("Packs/data.pak no coincide con Steam vanilla admitido. No se ha parcheado nada.");
            gameClosed();
            string current = HashFile(target);
            RequireKnownExecutable(current, spec);
            Recipe recipe = ReadRecipe(rawRecipe, spec);
            if (current == spec.SourceHash)
                BuildImage(File.ReadAllBytes(target), recipe, spec);
            PatchStatus status = current == spec.ResultHash ? PatchStatus.AlreadyInstalled :
                spec.IsUpgrade ? PatchStatus.UpgradeAdmitted : PatchStatus.OriginalAdmitted;
            return inspect(status, current, spec.PakHash);
        }
    }

    internal static PatchStatus Check(string path, PatchSpec spec, byte[] rawRecipe, Action gameClosed)
    {
        return CheckCore(TargetPath(path), spec, rawRecipe, gameClosed);
    }

    private static string MutexName(string target)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Path.GetFullPath(target).ToUpperInvariant());
        return @"Local\Syncrash-" + HashBytes(bytes);
    }

    private static string StateAfterFailure(string target, PatchSpec spec)
    {
        try
        {
            string current = HashFile(target);
            if (current == spec.SourceHash) return spec.IsUpgrade ? "La versión anterior sigue intacta." : "El original sigue intacto.";
            if (current == spec.ResultHash) return "El resultado parece instalado, pero hubo un error: comprueba el archivo antes de jugar.";
        }
        catch (Exception) { }
        return "No se pudo confirmar el estado de gbr.exe. Compruébalo y, si es necesario, restaura los archivos con Steam.";
    }

    private static void Acquire(Mutex mutex)
    {
        bool acquired;
        try { acquired = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new PatchBusyException();
    }

    // Tests use these hooks to simulate failures and concurrent writes. Production passes null.
    internal static PatchStatus Apply(string path, PatchSpec spec, byte[] rawRecipe,
        Action gameClosed, Action beforeReplace, Action afterReplace)
    {
        string target = TargetPath(path);
        using (var mutex = new Mutex(false, MutexName(target)))
        {
            Acquire(mutex);
            try
            {
                PatchStatus status = CheckCore(target, spec, rawRecipe, gameClosed);
                if (status == PatchStatus.AlreadyInstalled) return status;

                Recipe recipe = ReadRecipe(rawRecipe, spec);
                byte[] source = File.ReadAllBytes(target);
                byte[] image = BuildImage(source, recipe, spec);
                string pak = Path.Combine(Path.GetDirectoryName(target), "Packs", "data.pak");
                string stage = Path.Combine(Path.GetDirectoryName(target),
                    "gbr.syncrash-stage-" + Guid.NewGuid().ToString("N") + ".tmp");
                bool stageCreated = false;
                Exception failure = null;
                try
                {
                    using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stageCreated = true;
                        output.Write(image, 0, image.Length);
                        output.Flush(true);
                    }
                    if (beforeReplace != null) beforeReplace();
                    using (var data = File.OpenRead(pak))
                    {
                        if (HashStream(data) != spec.PakHash)
                            throw new IOException("Packs/data.pak cambió durante el parcheo. No se ha sustituido gbr.exe.");
                        gameClosed();
                        // Check both files after the slow PAK read. Deny writes and renames
                        // until we must close the two handles for File.Replace.
                        using (var original = File.OpenRead(target))
                        {
                            if (HashStream(original) != spec.SourceHash)
                                throw new IOException("gbr.exe cambió durante el parcheo. No se ha sustituido.");
                            if (HashFile(stage) != spec.ResultHash)
                                throw new IOException("El archivo temporal no coincide con el resultado verificado.");
                        }
                        File.Replace(stage, target, null);
                        stageCreated = false; // The name is free again. Never delete a new file there.
                        if (afterReplace != null) afterReplace();
                        if (HashFile(target) != spec.ResultHash)
                            throw new IOException("El archivo final no coincide con el resultado verificado.");
                    }
                }
                catch (Exception error) { failure = error; }
                if (stageCreated)
                {
                    try { File.Delete(stage); }
                    catch (Exception cleanup)
                    {
                        failure = failure == null ? cleanup : new AggregateException(failure, cleanup);
                    }
                }
                if (failure != null)
                    throw new PatchOperationException("No se pudo completar el parche. " +
                        StateAfterFailure(target, spec) + " Detalle: " + failure.Message, failure);
                return PatchStatus.Applied;
            }
            finally { mutex.ReleaseMutex(); }
        }
    }
}

[DataContract]
public sealed class Recipe
{
    [DataMember(Name = "schema")] public string Schema { get; set; }
    [DataMember(Name = "source_sha256")] public string SourceSha { get; set; }
    [DataMember(Name = "result_sha256")] public string ResultSha { get; set; }
    [DataMember(Name = "source_bytes")] public int SourceBytes { get; set; }
    [DataMember(Name = "result_bytes")] public int ResultBytes { get; set; }
    [DataMember(Name = "patches")] public List<PatchEntry> Patches { get; set; }
    [DataMember(Name = "append_nonzero")] public List<PatchEntry> AppendNonzero { get; set; }
}

[DataContract]
public sealed class PatchEntry
{
    [DataMember(Name = "offset")] public int Offset { get; set; }
    [DataMember(Name = "before")] public string Before { get; set; }
    [DataMember(Name = "after")] public string After { get; set; }
}
