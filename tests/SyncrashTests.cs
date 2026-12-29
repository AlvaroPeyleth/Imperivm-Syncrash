using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static partial class SyncrashTests
{
    private static int passed;
    private static string appPath;
    private static System.Reflection.Assembly appAssembly;

    private static int Main(string[] args)
    {
        if (args.Length < 1 || args.Length > 2 || !File.Exists(args[0])) throw new ArgumentException("Provide the built Syncrash.exe path and optional previous DLL directory.");
        appPath = args[0];
        appAssembly = System.Reflection.Assembly.ReflectionOnlyLoad(File.ReadAllBytes(appPath));
        Run("Steam skips bad library entries and deduplicates games", SteamLibraries);
        Run("Steam follows linked libraries once and ignores unrelated app IDs", SteamLinkedLibraries);
        Run("Steam reads appid from AppState, ignoring nested values", SteamNestedAppId);
        Run("Steam reads installdir from AppState, ignoring nested values", SteamNestedInstallDir);
        Run("Steam reads paths only from numbered library entries or flat lists", SteamNestedLibraries);
        Run("Steam read failures stay local to each file", SteamReadFailures);
        Run("Steam skips oversized manifests and reads Unicode paths", SteamBoundedMetadata);
        Run("Steam rejects invalid installation names and falls back safely", SteamInstallFolders);
        Run("synthetic reconstruction and exact output", Reconstruction);
        Run("read-only check and installed check", ReadOnlyCheck);
        Run("apply and idempotence without writes", ApplyAndIdempotence);
        Run("upgrade routing, check, application and idempotence", Upgrade);
        Run("upgrade failure and source changes preserve actual state", UpgradeFailures);
        Run("missing PAK or Packs directory reported without writes", MissingDataPak);
        Run("locked PAK preserves the read error and allows retry", LockedDataPak);
        Run("bad source and PAK rejected", BadInputs);
        Run("truncated and out-of-range recipe rejected", BadRecipe);
        Run("wrong expected output rejected", BadOutput);
        Run("game open and failed process check rejected", ProcessFailures);
        Run("failure before replacement preserves original", BeforeReplaceFailure);
        Run("altered stage never replaces the executable", EngineChangedStage);
        Run("PAK remains protected during an installed check", EngineInstalledPak);
        Run("PAK changes before replacement abort and release locks", EngineChangedPak);
        Run("PAK stays protected until final verification", EngineFinalPak);
        Run("replacement blocked by a reader can be retried", EngineLockedTarget);
        Run("a reused stage path survives replacement", EngineReusedStagePath);
        Run("replacement denied preserves original", ReplaceDenied);
        Run("permission messages preserve file state and nested causes", PermissionMessages);
        Run("window file selection handles cancellation, shell errors and disposal", () => OnWindowThread(WindowSelection));
        Run("Steam detection never overwrites a manual choice or a later message", () => OnWindowThread(WindowDetection));
        Run("Steam detection handles missing games, errors and late closure", () => OnWindowThread(WindowDetectionFailure));
        Run("window blocks closure and repeat clicks until completion", () => OnWindowThread(WindowBusy));
        Run("window ignores late patch results and errors after disposal", () => OnWindowThread(WindowDisposed));
        Run("built window releases its icon and tolerates late events", () => OnWindowThread(WindowResources));
        Run("failure after replacement reports installed state", AfterReplaceFailure);
        Run("same-target concurrent application excluded", ConcurrentApply);
        Run("CLI --check and retired --test do not write", CliReadOnly);
        Run("menu and curse recipe graph pins and inverse deltas", MenuRecipeGraph);
        Run("all 18 embedded guard recipes reach their expected game states", AllGuardRecipes);
        Run("protection diagnostics identify all eight supported game states", ProtectionDiagnostics);
        Run("guard output distinguishes repeated removals and applications", GuardMessages);
        Run("curse guard commands reject unknown inputs without writes", CurseGuardRejection);
        Run("CLI redirected streams without console", CliRedirected);
        Run("combined check reports compatible, installed and partial states without writes", CheckAllStates);
        Run("combined check isolates optional errors and respects validated game data", CheckAllErrors);
        Run("combined check reports an occupied installation and permits retry", CheckAllBusy);
        Run("combined CLI rejects bad inputs without disclosing paths or hashes", CheckAllCli);
        Run("embedded MIT license preserves the text and release line endings", EmbeddedLicense);
        Run("screen install, idempotence and removal preserve game files", ScreenLifecycle);
        Run("screen repairs and removals forget gaps before the base patch", ScreenMissingBeforeBase);
        Run("screen repair forgets gaps even when another file is locked", ScreenMissingWithLock);
        Run("screen base failure preserves complete files and supports retry", ScreenBaseFailureRetry);
        Run("screen recognizes 80 current and historic journal states", ScreenGenerations);
        Run("screen migration recovers on either side of the journal switch", ScreenUpgradeRecovery);
        Run("screen migration protects modified, locked and unclaimed files", ScreenUpgradeConflicts);
        Run("screen retries interrupted file moves and deletions", ScreenPendingOperations);
        Run("screen rejects an identical replacement during a pending operation", ScreenPendingReplacement);
        if (args.Length == 2) Run("both v1.0.10 screen profiles upgrade to the embedded release and uninstall", () => ScreenReleaseUpgrade(args[1]));
        Run("screen deselection applies base, removes owned files and is idempotent", ScreenDeselection);
        Run("screen deselection validates before patch and preserves files on base failure", ScreenDeselectionFailure);
        Run("screen rejects foreign files and changed ownership before patching", ScreenForeignFiles);
        Run("screen incomplete install resumes and can be removed", ScreenInterrupted);
        Run("screen rejects altered payload and a running game", ScreenInvalidPayload);
        Run("screen changed file prevents any removal", ScreenChangedRemoval);
        Run("screen removal interruption retains ownership for recovery", ScreenInterruptedRemoval);
        Run("screen removal retains the record if a component reappears", ScreenReappearedDuringRemoval);
        Run("screen read-only files block removal before any changes", ScreenReadOnlyRemoval);
        Run("screen install rechecks conflicts after the base patch", ScreenLateConflict);
        Run("screen never activates after a dependency disappears", ScreenMissingDependency);
        Run("screen disables the registered loader before repairing missing dependencies", ScreenRepairOrder);
        Run("screen stops writing if the installation record disappears", ScreenMissingRecord);
        Run("screen recovery never claims a new identical file after interruption", ScreenUnwrittenClaims);
        Run("screen removal can retry a locked component", ScreenLockedRemoval);
        Run("screen waits for a writable record before publishing any component", ScreenLockedRecord);
        Run("screen concurrent install excluded", ScreenConcurrent);
        Run("embedded sources export and no overwrite", EmbeddedSources);
        Run("voice three-language lifecycle and idempotence", VoiceLifecycle);
        Run("voice collisions preserve foreign and edited files", VoiceForeign);
        Run("voice interruptions recover across language switches and removal", VoiceRecovery);
        Run("voice recovery preserves identical files at unwritten destinations", VoiceUnwrittenFiles);
        Run("voice recovery forgets removed and missing files", VoiceRetiredFiles);
        Run("voice recovery accepts only the confirmed language per file", VoicePendingContent);
        Run("voice late collisions cannot become owned", VoiceLateCollision);
        Run("voice ambiguous or inconsistent progress is rejected before patching", VoiceBadProgress);
        Run("voice read-only conflicts stop before patching", VoiceReadOnlyRemoval);
        Run("voice install refuses a file blocking a directory before patching", VoiceBlockedDirectory);
        Run("voice removal rejects a file blocking the state directory", VoiceBlockedStateDirectory);
        Run("voice operations preserve records changed during the base patch", VoiceRecordChangedDuringPatch);
        Run("voice operations preserve a replaced final journal", VoiceRecordChangedAfterWrites);
        Run("missing settings explain how to choose a language and permit removal", VoiceMissingSettings);
        Run("missing voice PAKs identify relative files without writes", VoiceMissingPaks);
        Run("voice read locks and incompatible content keep their own errors", VoiceInputLocks);
        Run("voice settings reject excessive sizes and accept UTF-16 BOM", VoiceBoundedSettings);
        Run("voice record survives read and delete locks during removal", VoiceLockedDuringRemoval);
        Run("voice missing files repair and changed pending files survive", VoiceMissingAndModifiedPending);
        Run("voice migration from private prototype", VoiceLegacyMigration);
        Run("voice invalid records and traversal refused", VoiceBadRecord);
        Run("voice running game and concurrent operations refused", VoiceClosedAndConcurrent);
        Run("voice language detection and unsupported settings", VoiceSettings);
        Run("voice PAK extraction validates hashes and bounds", VoicePakValidation);
        Run("voice embedded catalog and read-only CLI", VoiceEmbeddedCatalog);
        Run("voice junction targets and late collisions preserved", VoiceJunctionAndRace);
        Run("voice base failure occurs before audio writes", VoiceBaseFailure);
        Run("voice base failure forgets gaps in installed and pending records", VoiceMissingBeforeBase);
        Run("voice repair preserves a replacement through another language installation", VoiceReinstallAfterGap);
        Run("voice repair forgets gaps even when another WAV is locked", VoiceMissingWithLock);
        Console.WriteLine("PASS: " + passed + " synthetic/Windows tests");
        return 0;
    }

    private static void EmbeddedLicense()
    {
        var utf8 = new UTF8Encoding(false, true);
        using (var source = typeof(SyncrashTests).Assembly.GetManifestResourceStream("Syncrash.TestLicense"))
        using (var reader = new StreamReader(source, utf8))
        using (var embedded = appAssembly.GetManifestResourceStream("Syncrash.License"))
        using (var bytes = new MemoryStream())
        {
            string expected = reader.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n");
            embedded.CopyTo(bytes);
            Assert(utf8.GetString(bytes.ToArray()) == expected, "embedded license differs from the release format");
        }
    }

    private static void ProtectionDiagnostics()
    {
        string original = PatchEngine.SelectGameSpec("").SourceHash;
        string early = "752c95a475e62b0d61d88ec9fb7fabc07758cb217ab152d78651385a5de3d2cc";
        Assert(PatchEngine.DescribeProtection(original).StartsWith("0/6"), "unpatched game");
        string[] hashes = { early, CurseGuard.BeforeHash, MenuGuard.OldHash, MenuGuard.Rc1WithoutCurseHash,
            MenuGuard.Rc1Hash, MenuGuard.WithoutCurseHash, MenuGuard.NewHash };
        int[] counts = { 3, 3, 4, 4, 5, 5, 6 };
        for (int i = 0; i < hashes.Length; i++)
        {
            string message = PatchEngine.DescribeProtection(hashes[i]);
            Assert(message.StartsWith(counts[i] + "/6") && message.Contains("Objetos 3/3"), "wrong count");
            Assert(message.Contains("maldición " + (i == 2 || i == 4 || i == 6 ? "sí" : "no")), "curse");
            Assert(message.Contains("salida de sala " + (i >= 3 ? "sí" : "no")), "room");
            Assert(message.Contains("emparejamiento " + (i >= 5 ? "sí" : "no")), "matchmaking");
            Assert(message.Contains("(LAA) " + (i == 0 ? "no" : "sí")), "LAA");
        }
        Throws<InvalidDataException>(() => PatchEngine.DescribeProtection("unknown"));
    }

    private static void GuardMessages()
    {
        foreach (string group in new[] { "menu", "curse" })
        {
            string suffix = "-" + group + "-guard";
            string repeat = Syncrash.GuardResult("--remove" + suffix, PatchStatus.AlreadyInstalled);
            Assert(repeat.Contains("ya ausente") && !repeat.Contains("retirada"), "false removal");
            Assert(Syncrash.GuardResult("--remove" + suffix, PatchStatus.Applied).Contains("retirada"), "missing removal");
            Assert(Syncrash.GuardResult("--apply" + suffix, PatchStatus.AlreadyInstalled).Contains("ya instalada"), "false install");
            Assert(Syncrash.GuardResult("--check" + suffix, PatchStatus.UpgradeAdmitted).Contains("aplicable"), "missing upgrade");
        }
    }

    private static void MenuRecipeGraph()
    {
        Assert(MenuGuard.IsCommand("--apply-menu-guard"), "Menu CLI not recognized");
        Throws<ArgumentException>(() => MenuGuard.Execute("invalid", "missing"));
        string[] names = { "menu-guard", "menu-only", "curse-with-menu" };
        string[] sources = { MenuGuard.OldHash, CurseGuard.BeforeHash, MenuGuard.WithoutCurseHash };
        string[] results = { MenuGuard.NewHash, MenuGuard.WithoutCurseHash, MenuGuard.NewHash };
        for (int i = 0; i < names.Length; i++)
        {
            Recipe forward = null;
            for (int reverse = 0; reverse < 2; reverse++)
            {
                string name = names[i] + (reverse == 1 ? "-remove" : "");
                var spec = MenuGuard.Spec(reverse == 0 ? sources[i] : results[i], reverse == 0 ? results[i] : sources[i], "pak", name);
                byte[] raw;
                using (var stream = typeof(MenuGuard).Assembly.GetManifestResourceStream("Syncrash." + name))
                using (var ms = new MemoryStream()) { stream.CopyTo(ms); raw = ms.ToArray(); }
                Recipe recipe = PatchEngine.ReadRecipe(raw, spec);
                Assert(recipe.Patches.Count > 0, "Missing native delta");
                if (reverse == 0) forward = recipe;
                else
                {
                    Assert(forward.Patches.Count == recipe.Patches.Count, "Inverse count");
                    for (int j = 0; j < recipe.Patches.Count; j++)
                        Assert(forward.Patches[j].Offset == recipe.Patches[j].Offset && forward.Patches[j].Before == recipe.Patches[j].After && forward.Patches[j].After == recipe.Patches[j].Before, "Inverse delta");
                }
            }
        }
    }

    private static void Run(string name, Action test)
    {
        test();
        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T error) { return error; }
        throw new Exception("Expected " + typeof(T).Name);
    }

    private static string Hex(byte[] data) { return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant(); }

    private sealed class Fixture : IDisposable
    {
        internal readonly string Root, Target, Pak;
        internal readonly byte[] Source = { 1, 2, 3, 4 };
        internal readonly byte[] Result = { 1, 9, 3, 4, 7, 8 };
        internal readonly byte[] PakData = { 5, 6, 7 };
        internal Recipe Recipe;
        internal PatchSpec Spec;
        internal byte[] Raw;

        internal Fixture()
        {
            Root = Path.Combine(Path.GetTempPath(), "Syncrash ensayo ñ con espacios " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Root, "Packs"));
            Target = Path.Combine(Root, "gbr.exe");
            Pak = Path.Combine(Root, "Packs", "data.pak");
            File.WriteAllBytes(Target, Source);
            File.WriteAllBytes(Pak, PakData);
            Recipe = new Recipe {
                Schema = "syncrash-exact-delta-v1",
                SourceSha = PatchEngine.HashBytes(Source), ResultSha = PatchEngine.HashBytes(Result),
                SourceBytes = Source.Length, ResultBytes = Result.Length,
                Patches = new List<PatchEntry> { new PatchEntry { Offset = 1, Before = "02", After = "09" } },
                AppendNonzero = new List<PatchEntry> { new PatchEntry { Offset = 4, Before = "0000", After = "0708" } }
            };
            RefreshRecipe();
        }

        internal void RefreshRecipe()
        {
            using (var memory = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Recipe)).WriteObject(memory, Recipe);
                Raw = memory.ToArray();
            }
            Spec = new PatchSpec(PatchEngine.HashBytes(Source), Recipe.ResultSha,
                PatchEngine.HashBytes(PakData), PatchEngine.HashBytes(Raw), Source.Length, Result.Length);
        }

        internal int Stages() { return Directory.GetFiles(Root, "gbr.syncrash-stage-*.tmp").Length; }
        internal PatchStatus Check(Action process) { return PatchEngine.Check(Target, Spec, Raw, process); }
        internal PatchStatus Apply(Action process, Action before, Action after)
        {
            return PatchEngine.Apply(Target, Spec, Raw, process, before, after);
        }
        internal PatchStatus Apply() { return Apply(delegate { }, null, null); }

        public void Dispose()
        {
            if (!Path.GetFullPath(Root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unsafe fixture cleanup path");
            File.SetAttributes(Target, FileAttributes.Normal);
            Directory.Delete(Root, true);
        }
    }

    private const string SteamDefault = "Imperivm - Great Battles of Rome HD";
    private const string SteamManifest = "appmanifest_752580.acf";

    private static string SteamExe(string library, string folder)
    {
        string directory = Path.Combine(library, "steamapps", "common", folder);
        Directory.CreateDirectory(directory);
        string game = Path.Combine(directory, "gbr.exe");
        File.WriteAllText(game, "synthetic");
        return game;
    }

    private static string SteamPair(string key, string value)
    {
        return "\"" + key + "\"\t\"" + value.Replace("\\", "\\\\") + "\"\n";
    }

    private static void SteamLibraries()
    {
        using (var f = new Fixture())
        {
            string other = Path.Combine(f.Root, "Otra biblioteca ñ");
            string first = SteamExe(f.Root, SteamDefault);
            string second = SteamExe(other, "Juego español");
            SteamExe(other, SteamDefault); // The manifest takes priority when both exist.
            File.WriteAllText(Path.Combine(other, "steamapps", SteamManifest),
                "// " + SteamPair("installdir", SteamDefault) + SteamPair("INSTALLDIR", "Juego español"));
            File.WriteAllText(Path.Combine(f.Root, "steamapps", "libraryfolders.vdf"),
                SteamPair("path", f.Root.Replace('\\', '/') + "/") + SteamPair("path", f.Root.ToUpperInvariant()) +
                SteamPair("path", f.Root + "\0bad") +
                SteamPair("path", f.Root + new string('x', 33000)) + "\"path\" \"unterminated\n" +
                SteamPair("PaTh", other));

            var reads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var games = Syncrash.FindSteamGames(new[] { null, "", f.Root + "\0", f.Root, Path.Combine(f.Root, ".") },
                delegate(string file) {
                    Assert(reads.Add(file), "duplicate Steam metadata read");
                    return File.ReadAllText(file);
                });
            Assert(games.Count == 2 && games.Contains(first) && games.Contains(second), "lost or duplicated Steam game");
            Assert(File.ReadAllText(second) == "synthetic", "detection changed the game");
        }
    }

    private static void SteamLinkedLibraries()
    {
        using (var f = new Fixture())
        {
            string second = Path.Combine(f.Root, "B");
            string third = Path.Combine(f.Root, "C");
            string unrelated = Path.Combine(f.Root, "Other");
            string expected = SteamExe(third, SteamDefault);
            SteamExe(third, "Wrong game");
            SteamExe(unrelated, SteamDefault);
            Directory.CreateDirectory(Path.Combine(f.Root, "steamapps"));
            Directory.CreateDirectory(Path.Combine(second, "steamapps"));
            File.WriteAllText(Path.Combine(f.Root, "steamapps", "libraryfolders.vdf"),
                "\"LibraryFolders\"\n{\n" + SteamPair("1", second) + "}\n");
            File.WriteAllText(Path.Combine(second, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\"\n{\n\"0\" { " + SteamPair("path", f.Root) + "}\n" +
                "\"1\" { " + SteamPair("path", third) + "\"apps\" { " + SteamPair("752580", unrelated) + "} }\n}\n");
            File.WriteAllText(Path.Combine(third, "steamapps", SteamManifest),
                SteamPair("appid", "123") + SteamPair("installdir", "Wrong game"));
            var reads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var games = Syncrash.FindSteamGames(new[] { f.Root }, delegate(string path) {
                Assert(reads.Add(path), "Steam list read twice");
                return File.ReadAllText(path);
            });
            Assert(games.Count == 1 && games[0] == expected, "missed a linked game or accepted a different app");
        }
    }

    private static void SteamManifestScope(string nested, string appId, string expectedFolder)
    {
        using (var f = new Fixture())
        {
            SteamExe(f.Root, "Otra copia");
            SteamExe(f.Root, "Edición ñ");
            SteamExe(f.Root, SteamDefault);
            File.WriteAllText(Path.Combine(f.Root, "steamapps", SteamManifest),
                "\"AppState\" // { comment\n{\n\"UserConfig\" { " + nested + " }\n" +
                SteamPair("APPID", appId) + SteamPair("installdir", "Edición ñ") + "}\n");
            var games = Syncrash.FindSteamGames(new[] { f.Root }, File.ReadAllText);
            string expected = Path.Combine(f.Root, "steamapps", "common", expectedFolder, "gbr.exe");
            Assert(games.Count == 1 && games[0] == expected, "wrong Steam folder, expected " + expectedFolder);
        }
    }

    private static void SteamNestedAppId()
    {
        SteamManifestScope(SteamPair("appid", "123"), "752580", "Edición ñ");
        SteamManifestScope(SteamPair("appid", "752580"), "123", SteamDefault);
    }

    private static void SteamNestedInstallDir()
    {
        SteamManifestScope(SteamPair("installdir", "Otra copia"), "752580", "Edición ñ");
    }

    private static void SteamNestedLibraries()
    {
        using (var f = new Fixture())
        {
            string library = Path.Combine(f.Root, "Biblioteca ñ");
            string nested = Path.Combine(f.Root, "Apps");
            string other = Path.Combine(f.Root, "Otra biblioteca");
            string expected = SteamExe(library, SteamDefault);
            string unexpected = SteamExe(nested, SteamDefault);
            SteamExe(other, SteamDefault);
            Directory.CreateDirectory(Path.Combine(f.Root, "steamapps"));
            File.WriteAllText(Path.Combine(f.Root, "steamapps", "libraryfolders.vdf"),
                "\"LibraryFolders\"\n{\n\"0\" // library\n{\n\"apps\" { " + SteamPair("path", nested) + " }\n" +
                "\"label\" \"Disco \\\"} //\\\"\"\n" + SteamPair("PaTh", library) + "}\n" +
                "\"Other\" { " + SteamPair("path", other) + " }\n}\n");
            var games = Syncrash.FindSteamGames(new[] { f.Root }, File.ReadAllText);
            Assert(!games.Contains(unexpected), "accepted a library path inside apps");
            Assert(games.Count == 1 && games[0] == expected, "expected only the numbered library");
        }
    }

    private static void SteamBoundedMetadata()
    {
        using (var f = new Fixture())
        {
            string second = Path.Combine(f.Root, "otra");
            string firstGame = SteamExe(f.Root, SteamDefault);
            string secondGame = SteamExe(second, "Edición ñ");
            foreach (string file in new[] { "libraryfolders.vdf", SteamManifest })
            {
                string path = Path.Combine(f.Root, "steamapps", file);
                using (var stream = File.Create(path)) stream.SetLength(8 * 1024 * 1024 + 1);
                Throws<InvalidDataException>(() => Syncrash.ReadSteamMetadata(path));
            }
            File.WriteAllText(Path.Combine(second, "steamapps", SteamManifest), SteamPair("installdir", "Edición ñ"), Encoding.Unicode);
            var games = Syncrash.FindSteamGames(new[] { f.Root, second }, Syncrash.ReadSteamMetadata);
            Assert(games.Count == 2 && games.Contains(firstGame) && games.Contains(secondGame), "oversized metadata blocked detection");
        }
    }

    private static void SteamReadFailures()
    {
        using (var f = new Fixture())
        {
            string other = Path.Combine(f.Root, "B");
            string linked = Path.Combine(f.Root, "C");
            string first = SteamExe(f.Root, "Custom");
            string second = SteamExe(other, SteamDefault);
            string third = SteamExe(linked, SteamDefault);
            SteamExe(other, "Other");
            string vdf = Path.Combine(f.Root, "steamapps", "libraryfolders.vdf");
            string manifest = Path.Combine(other, "steamapps", SteamManifest);
            File.WriteAllText(vdf, "");
            File.WriteAllText(Path.Combine(other, "steamapps", "libraryfolders.vdf"), SteamPair("path", linked));
            File.WriteAllText(Path.Combine(f.Root, "steamapps", SteamManifest), SteamPair("installdir", "Custom"));
            File.WriteAllText(manifest, SteamPair("installdir", "Other"));
            string[] roots = { f.Root, other };
            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { first, second, third };
            foreach (Exception error in new Exception[] { new IOException(), new InvalidDataException(),
                new UnauthorizedAccessException(), new System.Security.SecurityException(),
                new ArgumentException(), new NotSupportedException() })
            {
                int failures = 0;
                var games = Syncrash.FindSteamGames(roots, delegate(string file) {
                    if (file == vdf || file == manifest) { failures++; throw error; }
                    return File.ReadAllText(file);
                });
                Assert(failures == 2 && games.Count == expected.Count && expected.SetEquals(games),
                    "Steam read failure lost a game: " + error.GetType().Name);
            }
            using (File.Open(manifest, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var games = Syncrash.FindSteamGames(roots, File.ReadAllText);
                Assert(games.Count == expected.Count && expected.SetEquals(games), "locked manifest lost a game");
            }
            Throws<InvalidOperationException>(() => Syncrash.FindSteamGames(roots,
                delegate { throw new InvalidOperationException("unexpected failure"); }));
        }
    }

    private static void SteamInstallFolders()
    {
        using (var f = new Fixture())
        {
            string apps = Path.Combine(f.Root, "steamapps");
            string manifest = Path.Combine(apps, SteamManifest);
            string[] roots = { f.Root };
            // Real decoys at the parent, common itself, a nested path and a control-character name.
            SteamExe(f.Root, "");
            File.WriteAllText(Path.Combine(apps, "gbr.exe"), "parent");
            SteamExe(f.Root, Path.Combine("sub", "game"));
            SteamExe(f.Root, "bad");
            SteamExe(f.Root, "bad\u007fname");
            File.WriteAllText(manifest, SteamPair("installdir", ".."));
            Assert(Syncrash.FindSteamGames(roots, File.ReadAllText).Count == 0, "accepted a parent directory");

            string expected = SteamExe(f.Root, SteamDefault);
            foreach (string value in new[] { "", " ", ".", "..", ".. ", "...", "../..", @"..\..", f.Root,
                @"C:game", "sub/game", @"sub\game", "bad:name", "bad*name", "bad\" name", "bad\0name",
                "bad\tname", "bad\r\nname", "bad\u007fname", "bad\u0085name", "NUL.txt", "LPT1",
                new string('x', 300), "No longer installed" })
            {
                File.WriteAllText(manifest, SteamPair("installdir", value));
                var games = Syncrash.FindSteamGames(roots, File.ReadAllText);
                Assert(games.Count == 1 && games[0] == expected, "missing or unsafe Steam fallback: " + value);
            }
        }
    }

    private static void Reconstruction()
    {
        using (var f = new Fixture())
        {
            Recipe parsed = PatchEngine.ReadRecipe(f.Raw, f.Spec);
            Assert(Hex(PatchEngine.BuildImage(f.Source, parsed, f.Spec)) == Hex(f.Result), "wrong output");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source), "reconstruction wrote source");
        }
    }

    private static void ReadOnlyCheck()
    {
        using (var f = new Fixture())
        {
            DateTime old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(f.Target, old);
            Assert(f.Check(delegate { }) == PatchStatus.OriginalAdmitted, "original check");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "check wrote files");
            File.WriteAllBytes(f.Target, f.Result);
            File.SetLastWriteTimeUtc(f.Target, old);
            Assert(f.Check(delegate { }) == PatchStatus.AlreadyInstalled, "installed check");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "installed check wrote files");
        }
    }

    private static void ApplyAndIdempotence()
    {
        using (var f = new Fixture())
        {
            Assert(f.Apply() == PatchStatus.Applied, "not applied");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result), "installed bytes differ");
            DateTime old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(f.Target, old);
            Assert(f.Apply() == PatchStatus.AlreadyInstalled, "not idempotent");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "reapply wrote files");
        }
    }

    private static PatchSpec UpgradeSpec(Fixture f)
    {
        return new PatchSpec(f.Spec.SourceHash, f.Spec.ResultHash, f.Spec.PakHash,
            f.Spec.RecipeHash, f.Spec.SourceBytes, f.Spec.ResultBytes, true);
    }

    private static void Upgrade()
    {
        using (var f = new Fixture())
        {
            PatchSpec upgrade = UpgradeSpec(f);
            var original = new PatchSpec("different-original", upgrade.ResultHash, upgrade.PakHash,
                upgrade.RecipeHash, 3, upgrade.ResultBytes);
            Assert(PatchEngine.SelectSpec(upgrade.SourceHash, original, upgrade) == upgrade, "upgrade not selected");
            Assert(PatchEngine.SelectSpec(original.SourceHash, original, upgrade) == original, "original not selected");
            Assert(PatchEngine.SelectSpec(upgrade.ResultHash, original, upgrade) == original, "installed route");
            DateTime old = File.GetLastWriteTimeUtc(f.Target);
            Assert(PatchEngine.Check(f.Target, upgrade, f.Raw, delegate { }) == PatchStatus.UpgradeAdmitted, "upgrade check");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "upgrade check wrote");
            Assert(PatchEngine.Apply(f.Target, upgrade, f.Raw, delegate { }, null, null) == PatchStatus.Applied, "upgrade apply");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result), "upgrade output");
            old = File.GetLastWriteTimeUtc(f.Target);
            Assert(PatchEngine.Apply(f.Target, upgrade, f.Raw, delegate { }, null, null) == PatchStatus.AlreadyInstalled, "upgrade repeated");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "repeated upgrade wrote");
        }
    }

    private static void UpgradeFailures()
    {
        using (var f = new Fixture())
        {
            PatchSpec upgrade = UpgradeSpec(f);
            PatchOperationException error = Throws<PatchOperationException>(delegate {
                PatchEngine.Apply(f.Target, upgrade, f.Raw, delegate { },
                    delegate { throw new UnauthorizedAccessException("denied"); }, null);
            });
            Assert(error.Message.Contains("versión anterior sigue intacta") &&
                SyncrashWindow.DescribeApplyError(error).Contains("Acceso denegado"), "upgrade lost state/advice");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "failed upgrade wrote");
            byte[] changed = { 8, 2, 3, 4 };
            Throws<PatchOperationException>(delegate {
                PatchEngine.Apply(f.Target, upgrade, f.Raw, delegate { },
                    delegate { File.WriteAllBytes(f.Target, changed); }, null);
            });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(changed) && f.Stages() == 0, "changed source overwritten");
            Throws<InvalidOperationException>(delegate {
                PatchEngine.Apply(f.Target, upgrade, f.Raw, delegate { }, null, null);
            });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(changed) && f.Stages() == 0, "unknown upgrade wrote");
        }
    }

    private static void MissingDataPak()
    {
        using (var f = new Fixture())
        {
            File.Delete(f.Pak);
            foreach (bool removeDirectory in new[] { false, true })
            {
                if (removeDirectory) Directory.Delete(Path.GetDirectoryName(f.Pak));
                var check = Throws<InvalidOperationException>(() => f.Check(delegate { }));
                var apply = Throws<InvalidOperationException>(() => f.Apply());
                Assert(check.Message.Contains("No se encuentra Packs/data.pak") && check.Message == apply.Message,
                    "missing PAK reported as incompatible");
                Assert(!File.Exists(f.Pak) && Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0,
                    "missing PAK changed the installation");
            }
        }
    }

    private static void LockedDataPak()
    {
        using (var f = new Fixture())
        {
            using (File.Open(f.Pak, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Throws<IOException>(() => f.Check(delegate { }));
                Throws<IOException>(() => f.Apply());
            }
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "locked PAK wrote");
            Assert(f.Apply() == PatchStatus.Applied, "retry after unlocking PAK failed");
        }
    }

    private static void BadInputs()
    {
        using (var f = new Fixture())
        {
            File.WriteAllBytes(f.Pak, new byte[] { 0 });
            var check = Throws<InvalidOperationException>(() => f.Check(delegate { }));
            var apply = Throws<InvalidOperationException>(() => f.Apply());
            Assert(check.Message.Contains("Packs/data.pak no coincide") && check.Message == apply.Message,
                "incompatible PAK diagnostic");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "bad PAK wrote");
            File.WriteAllBytes(f.Pak, f.PakData);
            File.WriteAllBytes(f.Target, new byte[] { 8, 2, 3, 4 });
            Throws<InvalidOperationException>(delegate { f.Apply(); });
            Assert(f.Stages() == 0, "bad source staged");
        }
    }

    private static void BadRecipe()
    {
        using (var f = new Fixture())
        {
            f.Raw = new byte[] { (byte)'{' };
            f.Spec = new PatchSpec(f.Spec.SourceHash, f.Spec.ResultHash, f.Spec.PakHash,
                PatchEngine.HashBytes(f.Raw), f.Source.Length, f.Result.Length);
            Throws<Exception>(delegate { f.Apply(); });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "truncated recipe wrote");
            f.Recipe.Patches[0].Offset = 999;
            f.RefreshRecipe();
            Throws<InvalidDataException>(delegate { f.Apply(); });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "out-of-range recipe wrote");
        }
    }

    private static void BadOutput()
    {
        using (var f = new Fixture())
        {
            f.Recipe.ResultSha = PatchEngine.HashBytes(new byte[] { 9 });
            f.RefreshRecipe();
            Throws<InvalidDataException>(delegate { f.Apply(); });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "bad output wrote");
        }
    }

    private static void ProcessFailures()
    {
        using (var f = new Fixture())
        {
            Throws<InvalidOperationException>(delegate { f.Apply(delegate { throw new InvalidOperationException("game open"); }, null, null); });
            Throws<IOException>(delegate { f.Apply(delegate { throw new IOException("process query failed"); }, null, null); });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "process failure wrote");
        }
    }

    private static void BeforeReplaceFailure()
    {
        using (var f = new Fixture())
        {
            PatchOperationException error = Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, delegate { throw new IOException("simulated pre-replace failure"); }, null);
            });
            Assert(error.Message.Contains("original sigue intacto"), "wrong pre-replace state");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "pre-replace failure wrote");
        }
    }

    private static void EngineChangedStage()
    {
        using (var f = new Fixture())
        {
            bool replaced = false;
            Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, delegate {
                    string stage = Directory.GetFiles(f.Root, "gbr.syncrash-stage-*.tmp")[0];
                    File.WriteAllBytes(stage, new byte[f.Result.Length]);
                }, delegate { replaced = true; });
            });
            Assert(!replaced && Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0,
                "altered stage replaced the original or was left behind");
        }
    }

    private static void EngineInstalledPak()
    {
        using (var f = new Fixture())
        {
            File.WriteAllBytes(f.Target, f.Result);
            Action tryWrite = delegate { Throws<IOException>(() => File.WriteAllBytes(f.Pak, new byte[] { 0 })); };
            Assert(f.Check(tryWrite) == PatchStatus.AlreadyInstalled, "installed check failed");
            Assert(f.Apply(tryWrite, null, null) == PatchStatus.AlreadyInstalled, "installed apply failed");
            Assert(Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData) && f.Stages() == 0, "installed PAK changed");
        }
    }

    private static void EngineChangedPak()
    {
        using (var f = new Fixture())
        {
            byte[] changed = { 9, 8, 7 };
            Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, delegate { File.WriteAllBytes(f.Pak, changed); }, null);
            });
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) &&
                Hex(File.ReadAllBytes(f.Pak)) == Hex(changed) && f.Stages() == 0, "changed PAK was ignored or overwritten");
            File.WriteAllBytes(f.Pak, f.PakData);
            Assert(f.Apply() == PatchStatus.Applied, "retry after PAK recovery failed");
        }
    }

    private static void EngineFinalPak()
    {
        using (var f = new Fixture())
        {
            bool blocked = false;
            PatchStatus result = f.Apply(delegate { }, null, delegate {
                try { File.WriteAllBytes(f.Pak, new byte[] { 0 }); }
                catch (IOException) { blocked = true; }
            });
            Assert(blocked && result == PatchStatus.Applied && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData),
                "reported success with an incompatible PAK");
            using (File.Open(f.Pak, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }
    }

    private static void EngineLockedTarget()
    {
        using (var f = new Fixture())
        {
            using (File.OpenRead(f.Target))
            {
                PatchOperationException error = Throws<PatchOperationException>(delegate { f.Apply(); });
                Assert(error.Message.Contains("original sigue intacto"), "locked destination lost the original state");
            }
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "lock left a partial patch");
            Assert(f.Apply() == PatchStatus.Applied, "retry after unlocking failed");
        }
    }

    private static void EngineReusedStagePath()
    {
        using (var f = new Fixture())
        {
            string stage = null;
            f.Apply(delegate { }, delegate { stage = Directory.GetFiles(f.Root, "gbr.syncrash-stage-*.tmp")[0]; },
                delegate { File.WriteAllText(stage, "foreign"); });
            Assert(File.Exists(stage) && File.ReadAllText(stage) == "foreign", "cleanup deleted an unrelated file");
        }
    }

    private static void AfterReplaceFailure()
    {
        using (var f = new Fixture())
        {
            PatchOperationException error = Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, null, delegate { throw new IOException("simulated post-replace failure"); });
            });
            Assert(error.Message.Contains("resultado parece instalado"), "wrong post-replace state");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result) && f.Stages() == 0, "post-replace state differs");
        }
    }

    private static void ReplaceDenied()
    {
        using (var f = new Fixture())
        {
            PatchOperationException error = Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, delegate { File.SetAttributes(f.Target, FileAttributes.ReadOnly); }, null);
            });
            Assert(error.Message.Contains("original sigue intacto"), "wrong replace-denied state");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "denied replace wrote");
        }
    }

    private static void PermissionMessages()
    {
        var direct = new UnauthorizedAccessException("denied");
        Assert(SyncrashWindow.DescribeApplyError(direct).Contains("Acceso denegado"), "direct denial missing");
        var ordinary = new IOException("ordinary failure");
        Assert(SyncrashWindow.DescribeApplyError(ordinary) == ordinary.Message, "unrelated error changed");
        using (var f = new Fixture())
        {
            PatchOperationException before = Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, delegate { throw direct; }, null);
            });
            string message = SyncrashWindow.DescribeApplyError(before);
            Assert(message.Contains(before.Message) && message.Contains("original sigue intacto") &&
                message.Contains("Acceso denegado"), "pre-replace denial lost state or advice");
            PatchOperationException after = Throws<PatchOperationException>(delegate {
                f.Apply(delegate { }, null, delegate { throw direct; });
            });
            message = SyncrashWindow.DescribeApplyError(after);
            Assert(message.Contains(after.Message) && message.Contains("resultado parece instalado") &&
                message.Contains("Acceso denegado"), "post-replace denial lost state or advice");
        }
        var cleanup = new PatchOperationException("No se pudo confirmar el estado de gbr.exe.",
            new AggregateException(ordinary, new IOException("cleanup", direct)));
        string combined = SyncrashWindow.DescribeApplyError(cleanup);
        Assert(combined.Contains(cleanup.Message) && combined.Contains("Acceso denegado"), "secondary denial lost");
    }

    private static void ConcurrentApply()
    {
        using (var f = new Fixture())
        using (var entered = new ManualResetEventSlim(false))
        using (var release = new ManualResetEventSlim(false))
        {
            Task<PatchStatus> first = Task.Run(delegate {
                return f.Apply(delegate { }, delegate { entered.Set(); release.Wait(); }, null);
            });
            Assert(entered.Wait(10000), "first apply did not reach stage");
            try
            {
                string alias = Path.Combine(f.Root, "Packs", "..", "gbr.exe");
                Throws<PatchBusyException>(delegate { PatchEngine.Apply(alias, f.Spec, f.Raw, delegate { }, null, null); });
            }
            finally { release.Set(); }
            Assert(first.Result == PatchStatus.Applied, "first apply failed");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result) && f.Stages() == 0, "concurrency result wrong");
        }
    }

    private static int Cli(string arguments)
    {
        var start = new ProcessStartInfo(appPath, arguments) { UseShellExecute = false, CreateNoWindow = true };
        using (Process child = Process.Start(start))
        {
            if (!child.WaitForExit(10000)) { child.Kill(); throw new Exception("CLI timed out"); }
            return child.ExitCode;
        }
    }

    private static void CurseGuardRejection()
    {
        using (var f = new Fixture())
        {
            DateTime old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(f.Target, old);
            foreach (string command in new[] { "--check-curse-guard", "--apply-curse-guard", "--remove-curse-guard", "--check-menu-guard", "--apply-menu-guard", "--remove-menu-guard" })
            {
                int expected = 1;
                Assert(Cli(command + " \"" + f.Target + "\"") == expected, "guard accepted unknown input");
                Assert(Cli(command) == 2, "guard accepted missing path");
            }
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData), "guard changed unknown files");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "guard rejection wrote files");
        }
    }

    private static void CliReadOnly()
    {
        using (var f = new Fixture())
        {
            DateTime old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(f.Target, old);
            string quoted = "\"" + f.Target + "\"";
            Assert(Cli("--test " + quoted) == 2, "--test accepted");
            Assert(Cli("--check " + quoted) == 1, "production check accepted synthetic input");
            Assert(Cli("--check-screen " + quoted) == 1, "screen check accepted synthetic input or was not recognized");
            Assert(Cli("--apply-with-screen " + quoted) == 1, "screen opt-in accepted synthetic input or was not recognized");
            Assert(Cli("--apply-with-smoothing " + quoted) == 1, "smoothing accepted synthetic input or was not recognized");
            Assert(Cli("--apply") == 2, "ambiguous apply accepted");
            Assert(Cli("--apply-with-screen") == 2, "ambiguous screen opt-in accepted");
            Assert(Cli("--apply-with-smoothing") == 2, "ambiguous smoothing accepted");
            Assert(Cli("--export-screen-sources") == 2, "missing export target accepted");
            Assert(Cli("--apply " + quoted + " --screen") == 2, "unknown option accepted");
            Assert(File.GetLastWriteTimeUtc(f.Target) == old && f.Stages() == 0, "CLI wrote synthetic input");
        }
    }

    private static void CliRedirected()
    {
        string output, error;
        int code = Redirected("--apply", out output, out error);
        Assert(code == 2 && output == "" && error.StartsWith("Uso: Syncrash.exe"),
            "redirected CLI failed or unexpected encoding");
    }

    private static int Redirected(string arguments, out string stdout, out string stderr)
    {
        var start = new ProcessStartInfo(appPath, arguments) {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false, true),
            StandardErrorEncoding = new UTF8Encoding(false, true)
        };
        using (Process child = Process.Start(start))
        {
            Task<string> output = child.StandardOutput.ReadToEndAsync();
            Task<string> error = child.StandardError.ReadToEndAsync();
            if (!child.WaitForExit(10000)) { child.Kill(); throw new Exception("redirected CLI timed out"); }
            stdout = output.Result;
            stderr = error.Result;
            return child.ExitCode;
        }
    }

    // Keep WinForms on its own STA thread. No window is shown and no real game is selected.
    private static void OnWindowThread(Action test)
    {
        Exception failure = null;
        var thread = new Thread(delegate()
        {
            try { test(); }
            catch (Exception error) { failure = error; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert(thread.Join(30000), "hidden window test timed out: " + test.Method.Name);
        if (failure != null) throw new Exception("Hidden window test failed", failure);
    }

    private static System.Windows.Forms.Control WindowControl(SyncrashWindow window, string name)
    {
        return (System.Windows.Forms.Control)typeof(SyncrashWindow).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(window);
    }

    private static void WindowDetection()
    {
        using (var window = new SyncrashWindow())
        {
            var path = WindowControl(window, "path");
            var status = WindowControl(window, "status");
            var pending = new TaskCompletionSource<List<string>>();
            Task scan = window.DetectGameAsync(() => pending.Task);
            Assert(!scan.IsCompleted && WindowControl(window, "browse").Enabled && status.Text.Contains("Buscando"), "blocked search");
            path.Text = "elección manual ñ";
            status.Text = "manual";
            pending.SetResult(new List<string> { "otra ruta" });
            System.Windows.Forms.Application.DoEvents();
            scan.GetAwaiter().GetResult();
            Assert(path.Text == "elección manual ñ" && status.Text == "manual", "manual selection lost");
            path.Text = "";
            window.DetectGameAsync(delegate {
                status.Text = "otro aviso";
                return Task.FromResult(new List<string> { "encontrado" });
            }).GetAwaiter().GetResult();
            Assert(path.Text == "encontrado" && status.Text == "otro aviso", "replaced a more recent status");
        }
    }

    private static void WindowDetectionFailure()
    {
        using (var window = new SyncrashWindow())
        {
            var path = WindowControl(window, "path");
            var status = WindowControl(window, "status");
            window.DetectGameAsync(() => Task.FromResult(new List<string>())).GetAwaiter().GetResult();
            Assert(path.Text == "" && status.Text.Contains("No se encontró"), "no game feedback");
            window.DetectGameAsync(() => Task.FromResult(new List<string> { "uno", "dos" })).GetAwaiter().GetResult();
            Assert(path.Text == "" && status.Text.Contains("varias"), "ambiguous automatic selection");
            window.DetectGameAsync(delegate { throw new UnauthorizedAccessException(); }).GetAwaiter().GetResult();
            Assert(path.Text == "" && status.Text.Contains("Elegir"), "no recovery after access denial");
            var pending = new TaskCompletionSource<List<string>>();
            Task scan = window.DetectGameAsync(() => pending.Task);
            window.Dispose();
            pending.SetResult(new List<string> { "late" });
            System.Windows.Forms.Application.DoEvents();
            scan.GetAwaiter().GetResult();
            Assert(!window.IsHandleCreated && path.Text != "late", "late result updated closed window");
        }
    }

    private static void WindowSelection()
    {
        using (var window = new SyncrashWindow())
        {
            var status = WindowControl(window, "status");
            string before = status.Text;
            Assert(window.SelectFile(() => null) == null && status.Text == before, "cancellation changed state");
            Assert(window.SelectFile(delegate { throw new System.ComponentModel.Win32Exception("A&B"); }) == null &&
                status.Text.Contains("A&B") && !((System.Windows.Forms.Label)status).UseMnemonic, "shell error lost");
            Throws<ApplicationException>(() => window.SelectFile(delegate { throw new ApplicationException(); }));
            Assert(window.SelectFile(() => "prueba ñ") == "prueba ñ", "selection could not be retried");
            Assert(window.SelectFile(delegate { window.Dispose(); return "late"; }) == null, "late selection accepted");
            Assert(window.SelectFile(delegate { throw new ApplicationException(); }) == null, "picker opened after disposal");
        }
    }

    private static void WindowBusy()
    {
        using (var window = new SyncrashWindow())
        {
            Assert(window.Handle != IntPtr.Zero && !window.Visible, "expected a hidden window");
            var apply = WindowControl(window, "apply");
            var status = WindowControl(window, "status");
            var pending = new TaskCompletionSource<string>();
            Task first = window.RunApplyAsync(() => pending.Task);
            bool selected = false;
            Assert(window.SelectFile(delegate { selected = true; return "unexpected"; }) == null && !selected,
                "file picker opened while applying");
            var repo = WindowControl(window, "repo");
            var sources = WindowControl(window, "sourceLink");
            Assert(!repo.Enabled && !sources.Enabled, "links can replace the patch status while applying");
            bool repeated = false;
            window.RunApplyAsync(delegate { repeated = true; return Task.FromResult("duplicate"); }).GetAwaiter().GetResult();
            window.Close();
            Assert(!window.IsDisposed && !first.IsCompleted && !apply.Enabled && !repeated, "busy guard failed");
            pending.SetResult("done");
            System.Windows.Forms.Application.DoEvents();
            first.GetAwaiter().GetResult();
            Assert(apply.Enabled && repo.Enabled && sources.Enabled && WindowControl(window, "browse").Enabled &&
                WindowControl(window, "repairVoices").Enabled &&
                !WindowControl(window, "adaptiveScreen").Enabled && status.Text == "done", "controls not restored");
            window.RunApplyAsync(delegate { throw new PatchBusyException(); }).GetAwaiter().GetResult();
            Assert(apply.Enabled && repo.Enabled && sources.Enabled && status.Text == new PatchBusyException().Message,
                "busy error blocked retry");
            window.Close();
            Assert(window.IsDisposed, "close remained blocked");
        }
    }

    private static void WindowDisposed()
    {
        using (var window = new SyncrashWindow())
        {
            var status = WindowControl(window, "status");
            bool started = false;
            status.TextChanged += delegate { window.Dispose(); };
            window.RunApplyAsync(delegate { started = true; return Task.FromResult("late"); }).GetAwaiter().GetResult();
            Assert(window.IsDisposed && !started, "patch started after disposal during the initial status update");
        }
        foreach (Exception error in new Exception[] { null, new PatchBusyException(), new IOException("missing file"), new ApplicationException() })
        using (var window = new SyncrashWindow())
        {
            var status = WindowControl(window, "status");
            var pending = new TaskCompletionSource<string>();
            Task work = window.RunApplyAsync(() => pending.Task);
            window.Dispose();
            string before = status.Text;
            if (error == null) pending.SetResult("late");
            else pending.SetException(error);
            System.Windows.Forms.Application.DoEvents();
            if (error is ApplicationException) Throws<ApplicationException>(() => work.GetAwaiter().GetResult());
            else work.GetAwaiter().GetResult();
            Assert(status.Text == before, "late update reached a disposed control");
            window.RunApplyAsync(delegate { throw new ApplicationException(); }).GetAwaiter().GetResult();
        }
        using (var window = new SyncrashWindow())
        {
            var status = WindowControl(window, "status");
            status.TextChanged += delegate { if (status.Text == "missing file") window.Dispose(); };
            window.RunApplyAsync(delegate { throw new IOException("missing file"); }).GetAwaiter().GetResult();
            Assert(window.IsDisposed, "error notification did not exercise owner disposal");
        }
    }

    private static void WindowResources()
    {
        // Only the application binary embeds the icon and images.
        var type = System.Reflection.Assembly.LoadFile(Path.GetFullPath(appPath)).GetType("SyncrashWindow", true);
        using (var window = (System.Windows.Forms.Form)Activator.CreateInstance(type, true))
        {
            var icon = window.Icon;
            Assert(!window.Visible && icon.Handle != IntPtr.Zero, "missing window icon");
            window.Dispose();
            Throws<ObjectDisposedException>(() => icon.Handle.ToString());
            typeof(System.Windows.Forms.Form).GetMethod("OnShown", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(window, new object[] { EventArgs.Empty });
            Assert(!window.IsHandleCreated, "late event recreated the window");
        }
    }
}
