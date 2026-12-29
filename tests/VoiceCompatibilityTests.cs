using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;

internal static partial class SyncrashTests
{
    private static VoiceCatalog VoiceFixture()
    {
        var catalog = new VoiceCatalog { Format = 1, Languages = new List<VoiceLanguage>() };
        int value = 20;
        foreach (string name in new[] { "spanish", "italian", "english" })
        {
            var language = new VoiceLanguage { Language = name, Files = new List<VoiceFile>() };
            // English has an additional destination; exercise deleting surplus files on switching back.
            for (int i = 1; i <= (name == "english" ? 3 : 2); i++)
            {
                byte[] bytes = { (byte)value++, (byte)i, 42 };
                language.Files.Add(new VoiceFile { Destination = "CURRENTLANG/VOICES/TEST/" + i + ".WAV",
                    Source = "TEST/PHRASE" + i + ".WAV", Size = bytes.Length, Data = bytes, Hash = PatchEngine.HashBytes(bytes) });
            }
            catalog.Languages.Add(language);
        }
        return catalog;
    }

    private static bool Voices(Fixture f, VoiceCatalog c, string language, Action<int> fault = null)
    {
        return VoiceCompatibility.Configure(f.Root, c, language == null ? null : VoiceCompatibility.Language(c, language), delegate { }, delegate { }, fault);
    }

    private static string VoicePath(Fixture f, VoiceFile file) { return VoiceCompatibility.SafePath(f.Root, file.Destination); }

    private static void AssertVoices(Fixture f, VoiceCatalog c, string language)
    {
        foreach (VoiceFile file in VoiceCompatibility.Language(c, language).Files)
            Assert(PatchEngine.HashFile(VoicePath(f, file)) == file.Hash, "wrong language payload");
        Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData), "voices modified game resources");
    }

    private static void VoiceLifecycle()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            Assert(!Voices(f, c, null), "empty removal changed files");
            Assert(Voices(f, c, "spanish"), "first installation");
            AssertVoices(f, c, "spanish");
            string first = VoicePath(f, c.Languages[0].Files[0]);
            DateTime timestamp = new DateTime(2020, 1, 1);
            File.SetLastWriteTimeUtc(first, timestamp);
            Assert(!Voices(f, c, "spanish") && File.GetLastWriteTimeUtc(first) == timestamp, "idempotence wrote audio");
            foreach (string name in new[] { "english", "italian", "spanish" })
            {
                Assert(Voices(f, c, name), "language switch"); AssertVoices(f, c, name);
            }
            Assert(!File.Exists(VoicePath(f, c.Languages[2].Files[2])), "extra English file remained");
            Assert(Voices(f, c, null), "remove"); Assert(!Voices(f, c, null), "repeat remove");
            Assert(!File.Exists(first) && !File.Exists(Path.Combine(f.Root, VoiceCompatibility.Marker)), "owned files remain");
        }
    }

    private static void VoiceForeign()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); var lang = c.Languages[0]; string first = VoicePath(f, lang.Files[0]);
            Directory.CreateDirectory(Path.GetDirectoryName(first)); File.WriteAllBytes(first, lang.Files[0].Data);
            bool baseCalled = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, lang, delegate { }, () => baseCalled = true, null));
            Assert(!baseCalled && File.Exists(first), "adopted foreign identical file or patched base");
            Assert(!Voices(f, c, null) && File.Exists(first), "removed foreign file");
            File.Delete(first); Voices(f, c, "spanish");
            string second = VoicePath(f, lang.Files[1]); File.WriteAllText(second, "user edit");
            foreach (string name in new[] { "italian", "spanish", null }) Throws<IOException>(() => Voices(f, c, name));
            Assert(PatchEngine.HashFile(first) == lang.Files[0].Hash && File.ReadAllText(second) == "user edit", "partial removal before collision");
        }
    }

    private static void VoiceRecovery()
    {
        foreach (string next in new[] { "spanish", "italian", "english", null })
            for (int fail = 0; fail <= 2; fail++)
                using (var f = new Fixture())
                {
                    var c = VoiceFixture(); Voices(f, c, "spanish");
                    Throws<IOException>(() => Voices(f, c, "english", i => { if (i == fail) throw new IOException("power loss simulation"); }));
                    Assert(File.Exists(Path.Combine(f.Root, VoiceCompatibility.Marker)), "lost journal");
                    Voices(f, c, next);
                    if (next != null) AssertVoices(f, c, next);
                    else foreach (var lang in c.Languages) foreach (var file in lang.Files) Assert(!File.Exists(VoicePath(f, file)), "interrupted install/remove left files");
                }
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); Voices(f, c, "english");
            Throws<IOException>(() => Voices(f, c, null, i => { if (i == 1) throw new IOException("interrupted removal"); }));
            Voices(f, c, "italian"); AssertVoices(f, c, "italian");
        }
    }

    private static void InterruptVoices(Fixture f, VoiceCatalog c, string language, int step)
    {
        bool reached = false;
        Throws<IOException>(() => Voices(f, c, language, i => {
            if (i == step) { reached = true; throw new IOException("interrupted"); }
        }));
        Assert(reached, "operation failed before the interruption");
    }

    private static void PreserveOnRemoval(Fixture f, VoiceCatalog c, VoiceFile foreign)
    {
        string path = VoicePath(f, foreign);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, foreign.Data);
        Voices(f, c, null);
        Assert(File.Exists(path) && PatchEngine.HashFile(path) == foreign.Hash, "removed identical foreign WAV");
        foreach (var file in c.Languages[2].Files)
            if (file.Destination != foreign.Destination) Assert(!File.Exists(VoicePath(f, file)), "confirmed WAV left behind");
    }

    private static void VoiceUnwrittenFiles()
    {
        foreach (bool switching in new[] { false, true })
            for (int step = 0; step <= 1; step++)
                using (var f = new Fixture())
                {
                    var c = VoiceFixture();
                    if (switching) Voices(f, c, "spanish");
                    var target = c.Languages[switching ? 2 : 0];
                    InterruptVoices(f, c, target.Language, step);
                    var missing = target.Files.Find(file => !File.Exists(VoicePath(f, file)));
                    Assert(missing != null, "expected an unwritten destination");
                    PreserveOnRemoval(f, c, missing);
                }
    }

    private static void VoiceRetiredFiles()
    {
        foreach (bool removing in new[] { false, true })
            using (var f = new Fixture())
            {
                var c = VoiceFixture(); Voices(f, c, "spanish");
                var files = c.Languages[0].Files;
                if (!removing) File.Delete(VoicePath(f, files[0]));
                InterruptVoices(f, c, removing ? null : "english", removing ? 1 : 0);
                PreserveOnRemoval(f, c, files.Find(file => !File.Exists(VoicePath(f, file))));
            }
    }

    private static void VoicePendingContent()
    {
        foreach (bool changed in new[] { false, true })
            using (var f = new Fixture())
            {
                var c = VoiceFixture(); Voices(f, c, "spanish");
                InterruptVoices(f, c, "english", 1);
                var other = c.Languages[changed ? 0 : 2].Files.Find(file =>
                    File.Exists(VoicePath(f, file)) && PatchEngine.HashFile(VoicePath(f, file)) != file.Hash);
                string path = VoicePath(f, other);
                File.WriteAllBytes(path, other.Data);
                Throws<IOException>(() => Voices(f, c, null));
                Assert(PatchEngine.HashFile(path) == other.Hash, "accepted the other language at a shared path");
            }
    }

    private static void VoiceLateCollision()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); var lang = c.Languages[0];
            VoiceFile foreign = null;
            Throws<IOException>(() => Voices(f, c, "spanish", i => {
                if (i != 1) return;
                foreign = lang.Files.Find(file => !File.Exists(VoicePath(f, file)));
                File.WriteAllBytes(VoicePath(f, foreign), foreign.Data);
            }));
            bool patched = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, lang, delegate { }, () => patched = true, null));
            Assert(!patched, "retried over a foreign WAV");
            Voices(f, c, null);
            Assert(PatchEngine.HashFile(VoicePath(f, foreign)) == foreign.Hash, "adopted a late collision");
        }
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); Voices(f, c, "spanish");
            var foreign = c.Languages[2].Files[0];
            string path = VoicePath(f, foreign);
            Throws<IOException>(() => Voices(f, c, "english", i => {
                if (i == 0) File.WriteAllBytes(path, foreign.Data);
            }));
            Voices(f, c, null);
            Assert(PatchEngine.HashFile(path) == foreign.Hash, "adopted the new language before writing it");
        }
    }

    private static void VoiceBadProgress()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); Voices(f, c, "spanish");
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            InterruptVoices(f, c, "english", 0);
            string pending = File.ReadAllText(marker);
            foreach (string invalid in new[] {
                "{\"owner\":\"syncrash-voices-v2\",\"status\":\"pending\",\"languages\":[\"spanish\",\"english\"],\"target_language\":\"english\"}",
                pending.Replace("XX-----", "XX----"), pending.Replace("XX-----", "XX?----"),
                pending.Replace("XX-----", "XXX----") }) // Two entries for the same destination.
            {
                File.WriteAllText(marker, invalid);
                bool patched = false;
                Throws<InvalidDataException>(() => VoiceCompatibility.Configure(f.Root, c, null, delegate { }, () => patched = true, null));
                Assert(!patched && File.ReadAllText(marker) == invalid, "invalid progress changed the base or record");
                AssertVoices(f, c, "spanish");
            }
            File.WriteAllText(marker, pending);
            c.Languages[0].Files.Reverse();
            Throws<InvalidDataException>(() => Voices(f, c, null));
            AssertVoices(f, c, "spanish");
        }
    }

    private static void VoiceReadOnlyRemoval()
    {
        foreach (bool protectMarker in new[] { false, true })
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = VoiceFixture();
            VoiceLanguage language = catalog.Languages[0];
            Voices(f, catalog, language.Language);
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            string original = PatchEngine.HashFile(marker);
            string path = protectMarker ? marker : VoicePath(f, language.Files[1]);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            try
            {
                Assert(!Voices(f, catalog, language.Language), "read-only files prevented an unchanged install");
                foreach (VoiceLanguage target in new[] { catalog.Languages[1], null })
                {
                    bool called = false;
                    IOException error = Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, catalog, target,
                        delegate { }, () => called = true, null));
                    Assert(!called && error.Message.Contains("solo lectura") && error.Message.Contains(Path.GetFileName(path)),
                        "read-only conflict missed before patching");
                    Assert(PatchEngine.HashFile(marker) == original, "read-only conflict changed the record");
                    AssertVoices(f, catalog, language.Language);
                }
            }
            finally { File.SetAttributes(path, FileAttributes.Normal); }
            Assert(Voices(f, catalog, null), "voice removal did not resume");
        }
    }

    private static void VoiceBlockedDirectory()
    {
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = VoiceFixture();
            string blocker = Path.Combine(f.Root, "CURRENTLANG", "VOICES");
            Directory.CreateDirectory(Path.GetDirectoryName(blocker));
            File.WriteAllText(blocker, "user file");
            bool called = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, catalog, catalog.Languages[0],
                delegate { }, () => called = true, null));
            Assert(!called && File.ReadAllText(blocker) == "user file", "blocked folder patched the base or lost data");
            Assert(!File.Exists(Path.Combine(f.Root, VoiceCompatibility.Marker)), "blocked folder left a journal");
        }
    }

    private static void VoiceLockedDuringRemoval()
    {
        foreach (FileShare sharing in new[] { FileShare.None, FileShare.Read })
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = VoiceFixture();
            Voices(f, catalog, "spanish");
            string path = VoicePath(f, catalog.Languages[0].Files[0]);
            FileStream held = null;
            try
            {
                Throws<IOException>(() => Voices(f, catalog, null, step => {
                    if (step == 0) held = File.Open(path, FileMode.Open, FileAccess.Read, sharing);
                }));
                Assert(held != null, "did not reach the simulated sharing violation");
            }
            finally { if (held != null) held.Dispose(); }
            Assert(File.Exists(path), "locked voice disappeared");
            Assert(Voices(f, catalog, null) && !File.Exists(path), "lost a confirmed WAV after a temporary lock");
            Assert(!File.Exists(Path.Combine(f.Root, VoiceCompatibility.Marker)), "record left after retry");
        }
    }

    private static void VoiceMissingAndModifiedPending()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            Assert(!VoiceCompatibility.Check(f.Root, c, c.Languages[0]) &&
                !Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)), "query created voice state");
            Voices(f, c, "spanish");
            string first = VoicePath(f, c.Languages[0].Files[0]); File.Delete(first);
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            string original = PatchEngine.HashFile(marker);
            Assert(!VoiceCompatibility.Check(f.Root, c, c.Languages[0]) && PatchEngine.HashFile(marker) == original &&
                !File.Exists(first), "query updated a partial installation");
            Assert(Voices(f, c, "spanish"), "missing file not restored"); AssertVoices(f, c, "spanish");
            Throws<IOException>(() => Voices(f, c, "english", i => { if (i == 1) throw new IOException("fault"); }));
            File.WriteAllText(first, "preserve");
            Throws<IOException>(() => Voices(f, c, null)); Assert(File.ReadAllText(first) == "preserve", "removed changed pending file");
        }
    }

    private static void VoiceLegacyMigration()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); var lang = c.Languages[0];
            Voices(f, c, "spanish");
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            using (var output = File.Create(marker)) new DataContractJsonSerializer(typeof(VoiceRecord)).WriteObject(output,
                new VoiceRecord { Owner = "syncrash-voice-trial-v1", LegacyLanguage = "spanish", LegacyFiles = lang.Files });
            DateTime stamp = new DateTime(2020, 1, 1); string first = VoicePath(f, lang.Files[0]); File.SetLastWriteTimeUtc(first, stamp);
            Assert(Voices(f, c, "spanish"), "legacy not migrated");
            Assert(File.GetLastWriteTimeUtc(first) == stamp, "migration rewrote matching audio");
            AssertVoices(f, c, "spanish"); Voices(f, c, "english"); AssertVoices(f, c, "english");
        }
    }

    private static void VoiceBadRecord()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); Voices(f, c, "spanish");
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            foreach (string record in new[] { "{}", "{", "{\"owner\":\"other\"}",
                "{\"owner\":\"syncrash-voices-v2\",\"status\":\"installed\",\"languages\":[\"spanish\"],\"target_language\":\"english\"}" })
            {
                File.WriteAllText(marker, record);
                Throws<Exception>(() => Voices(f, c, null)); AssertVoices(f, c, "spanish");
            }
            Throws<InvalidDataException>(() => VoiceCompatibility.SafePath(f.Root, "../outside.wav"));
            Throws<InvalidDataException>(() => VoiceCompatibility.SafePath(f.Root, "Currentlang/voices/x:stream"));
        }
    }

    private static void VoiceClosedAndConcurrent()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); bool called = false;
            Throws<InvalidOperationException>(() => VoiceCompatibility.Configure(f.Root, c, c.Languages[0],
                () => { throw new InvalidOperationException("game open"); }, () => called = true, null));
            Assert(!called && !Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)), "running game changed");
            VoiceCompatibility.Configure(f.Root, c, c.Languages[0], delegate { }, delegate { }, i => {
                if (i == 0) Task.Run(() => Throws<PatchBusyException>(() => Voices(f, c, "italian"))).Wait();
            });
            AssertVoices(f, c, "spanish");
        }
    }

    private static void VoiceBlockedStateDirectory()
    {
        using (var f = new Fixture())
        {
            string path = Path.Combine(f.Root, VoiceCompatibility.StateDirectory);
            File.WriteAllText(path, "foreign");
            bool patched = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, VoiceFixture(), null,
                delegate { }, () => patched = true, null));
            Assert(!patched && File.ReadAllText(path) == "foreign", "state collision did not block the base patch");
            Assert(Cli("--remove-voices \"" + f.Target + "\"") == 1, "CLI claimed successful voice removal");
        }
    }

    private static void VoiceRecordChangedDuringPatch()
    {
        foreach (string operation in new[] { "remove", "switch", "repeat", "new" })
        using (var f = new Fixture())
        {
            var catalog = VoiceFixture();
            if (operation != "new") Voices(f, catalog, "spanish");
            var requested = operation == "remove" ? null :
                VoiceCompatibility.Language(catalog, operation == "repeat" ? "spanish" : "english");
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, catalog, requested, delegate { },
                () => File.WriteAllText(marker, "foreign"), null));
            Assert(File.ReadAllText(marker) == "foreign", "overwrote a changed marker");
            if (operation != "new") AssertVoices(f, catalog, "spanish");
            else Assert(!File.Exists(VoicePath(f, requested.Files[0])), "file published after a marker collision");
        }
    }

    private static void VoiceRecordChangedAfterWrites()
    {
        foreach (bool remove in new[] { false, true })
        using (var f = new Fixture())
        {
            var catalog = VoiceFixture();
            if (remove) Voices(f, catalog, "spanish");
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            bool replace = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, catalog, remove ? null : catalog.Languages[0],
                delegate { if (replace) File.WriteAllText(marker, "foreign"); }, delegate { },
                step => { if (step == catalog.Languages[0].Files.Count) replace = true; }));
            Assert(replace && File.ReadAllText(marker) == "foreign", "replaced or deleted another final marker");
        }
    }

    private static void AssertMissingVoiceInput(Fixture f, string relative, string advice)
    {
        bool ignored;
        var check = Throws<InvalidOperationException>(() => VoiceCompatibility.CheckGame(f.Target, out ignored));
        var apply = Throws<InvalidOperationException>(() => Syncrash.ConfigureOptions(f.Target, true, true, out ignored));
        Assert(check.Message == apply.Message && check.Message.Contains("No se encuentra " + relative) &&
            check.Message.Contains(advice) && !check.Message.Contains(f.Root), "missing voice input diagnostic");
        foreach (var error in new[] { check, apply })
            Assert(error.InnerException is FileNotFoundException || error.InnerException is DirectoryNotFoundException,
                "missing voice input lost its cause");
        Assert(!Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)) &&
            Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source) && f.Stages() == 0, "missing voice input changed installation");
    }

    private static void VoiceMissingSettings()
    {
        using (var f = new Fixture())
        {
            AssertMissingVoiceInput(f, "Settings.ini", "idioma");
            bool changed;
            VoiceCompatibility.ConfigureGame(f.Target, false, delegate { }, out changed);
            Assert(!changed && !File.Exists(Path.Combine(f.Root, "Settings.ini")) &&
                !Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)), "removal required or created settings");
        }
    }

    private static void VoiceMissingPaks()
    {
        using (var f = new Fixture())
        {
            string local = Path.Combine(f.Root, "local");
            var catalog = VoiceFixture();
            foreach (bool folder in new[] { false, true })
            {
                if (folder) Directory.CreateDirectory(local);
                foreach (var language in catalog.Languages)
                {
                    var error = Throws<InvalidOperationException>(() =>
                        VoiceCompatibility.LoadAudio(f.Root, language, PatchEngine.HashBytes(f.PakData)));
                    Assert(error.Message.Contains("No se encuentra local/" + language.Language + ".pak") &&
                        error.Message.Contains("idioma") && !error.Message.Contains(f.Root) &&
                        (error.InnerException is FileNotFoundException || error.InnerException is DirectoryNotFoundException),
                        "missing language pack diagnostic");
                }
                Assert(Directory.Exists(local) == folder && (!folder || Directory.GetFiles(local).Length == 0), "created voice pack");
            }
            File.WriteAllText(Path.Combine(f.Root, "Settings.ini"), "[Language]\nDefault=Spanish\n");
            File.Delete(f.Pak);
            AssertMissingVoiceInput(f, "Packs/data.pak", "Steam");
            Directory.Delete(Path.GetDirectoryName(f.Pak));
            AssertMissingVoiceInput(f, "Packs/data.pak", "Steam");
            Assert(!Directory.Exists(Path.GetDirectoryName(f.Pak)), "created Packs folder");
        }
    }

    private static void VoiceInputLocks()
    {
        using (var f = new Fixture())
        {
            string settings = Path.Combine(f.Root, "Settings.ini");
            File.WriteAllText(settings, "[Language]\nDefault=Spanish\n");
            using (File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.None))
                Throws<IOException>(() => VoiceCompatibility.SelectedLanguage(f.Root));
            var language = VoiceFixture().Languages[0];
            string local = Path.Combine(f.Root, "local", "spanish.pak");
            Directory.CreateDirectory(Path.GetDirectoryName(local));
            File.WriteAllBytes(local, f.PakData);
            string hash = PatchEngine.HashBytes(f.PakData);
            foreach (string file in new[] { f.Pak, local })
                using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
                    Throws<IOException>(() => VoiceCompatibility.LoadAudio(f.Root, language, hash));
            Throws<InvalidDataException>(() => VoiceCompatibility.LoadAudio(f.Root, language, "wrong"));
            Throws<InvalidDataException>(() => VoiceCompatibility.LoadAudio(f.Root, language, hash));
        }
    }

    private static void VoiceBoundedSettings()
    {
        using (var f = new Fixture())
        {
            string path = Path.Combine(f.Root, "Settings.ini");
            File.WriteAllText(path, "[Language]\r\nDefault=Spanish\r\n", Encoding.Unicode);
            Assert(VoiceCompatibility.SelectedLanguage(f.Root) == "spanish", "UTF-16 settings");
            using (var file = File.OpenWrite(path)) file.SetLength(1024 * 1024 + 1);
            Throws<InvalidDataException>(() => VoiceCompatibility.SelectedLanguage(f.Root));
        }
    }

    private static void VoiceSettings()
    {
        using (var f = new Fixture())
        {
            string ini = Path.Combine(f.Root, "Settings.ini");
            File.WriteAllText(ini, "; comment\n[Other]\nDefault=French\n[Language]\nDefault = Italian\n");
            Assert(VoiceCompatibility.SelectedLanguage(f.Root) == "italian", "wrong INI section");
            File.AppendAllText(ini, "Default=English\n"); Throws<InvalidDataException>(() => VoiceCompatibility.SelectedLanguage(f.Root));
            File.WriteAllText(ini, "[Other]\nDefault=Spanish\n"); Throws<InvalidDataException>(() => VoiceCompatibility.SelectedLanguage(f.Root));
            Throws<InvalidDataException>(() => VoiceCompatibility.Language(VoiceFixture(), "french"));
        }
    }

    private static byte[] VoicePakBytes(VoiceLanguage lang)
    {
        using (var mem = new MemoryStream())
        using (var writer = new BinaryWriter(mem))
        {
            byte[] header = new byte[40]; Array.Copy(Encoding.ASCII.GetBytes("HMMSYS PackFile\n\x1a"), header, 17);
            Array.Copy(BitConverter.GetBytes((uint)lang.Files.Count), 0, header, 32, 4); writer.Write(header);
            int offset = 40;
            foreach (var file in lang.Files) offset += 10 + file.Source.Length;
            foreach (var file in lang.Files)
            {
                writer.Write((byte)file.Source.Length); writer.Write((byte)0); writer.Write(Encoding.ASCII.GetBytes(file.Source));
                writer.Write((uint)offset); writer.Write((uint)file.Size); offset += file.Size;
            }
            foreach (var file in lang.Files) writer.Write(file.Data);
            return mem.ToArray();
        }
    }

    private static void VoicePakValidation()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); var lang = c.Languages[0];
            Directory.CreateDirectory(Path.Combine(f.Root, "local"));
            string pak = Path.Combine(f.Root, "local/spanish.pak");
            byte[] bytes = VoicePakBytes(lang);
            File.WriteAllBytes(pak, bytes); lang.PakHash = PatchEngine.HashBytes(bytes);
            VoiceCompatibility.LoadAudio(f.Root, lang, PatchEngine.HashBytes(f.PakData));
            lang.Files[0].Data = new byte[] { 7 };
            Throws<InvalidDataException>(() => Voices(f, c, "spanish"));
            VoiceCompatibility.LoadAudio(f.Root, lang, PatchEngine.HashBytes(f.PakData));
            Assert(Voices(f, c, "spanish"), "valid pack failed");
            bytes[40+2+lang.Files[0].Source.Length] = 0; File.WriteAllBytes(pak, bytes);
            Throws<InvalidDataException>(() => VoiceCompatibility.LoadAudio(f.Root, lang, PatchEngine.HashBytes(f.PakData)));
            lang.PakHash = PatchEngine.HashBytes(bytes); // Test bounds independently from the outer hash.
            Throws<InvalidDataException>(() => VoiceCompatibility.LoadAudio(f.Root, lang, PatchEngine.HashBytes(f.PakData)));
        }
    }

    private static void VoiceEmbeddedCatalog()
    {
        VoiceCatalog catalog = VoiceCompatibility.Catalog();
        Assert(catalog.Format == 1 && catalog.Languages.Count == 3, "embedded catalog schema");
        foreach (VoiceLanguage language in catalog.Languages)
        {
            Assert(language.Files.Count == (language.Language == "english" ? 393 : 188), "coverage changed");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (VoiceFile file in language.Files) Assert(names.Add(file.Destination) && file.Size > 0, "duplicate mapping");
        }
        using (var f = new Fixture())
        {
            Assert(Cli("--check-voices \"" + f.Target + "\"") == 1, "check accepted missing Settings");
            Assert(!Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)), "read-only check created state");
        }
    }

    private static void VoiceMissingBeforeBase()
    {
        foreach (string state in new[] { "installed", "pending", "trial" })
        foreach (bool retry in new[] { false, true })
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            var lang = c.Languages[0];
            Voices(f, c, lang.Language);
            string marker = Path.Combine(f.Root, VoiceCompatibility.Marker);
            if (state == "pending") InterruptVoices(f, c, "english", 0);
            if (state == "trial")
                using (var output = File.Create(marker))
                    new DataContractJsonSerializer(typeof(VoiceRecord)).WriteObject(output,
                        new VoiceRecord { Owner = "syncrash-voice-trial-v1", LegacyLanguage = lang.Language, LegacyFiles = lang.Files });
            string missing = VoicePath(f, lang.Files[0]);
            string remaining = VoicePath(f, lang.Files[1]);
            File.Delete(missing);
            bool called = false;
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, lang, delegate { },
                () => { called = true; throw new IOException("base failure"); }, null));
            Assert(called && !File.Exists(missing) && PatchEngine.HashFile(remaining) == lang.Files[1].Hash,
                "failed base changed audio or was never reached");
            File.WriteAllBytes(missing, lang.Files[0].Data);
            if (retry)
            {
                called = false;
                Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, lang, delegate { }, () => called = true, null));
                Assert(!called && File.Exists(remaining), "retried over a replacement WAV");
            }
            Assert(Voices(f, c, null) && !File.Exists(remaining) && !File.Exists(marker), "lost confirmed WAV on removal");
            Assert(File.Exists(missing) && PatchEngine.HashFile(missing) == lang.Files[0].Hash,
                "removed an identical replacement after base failure: " + state);
        }
    }

    private static void VoiceReinstallAfterGap()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            var english = c.Languages[2];
            VoiceFile extra = english.Files[2];
            Voices(f, c, english.Language);
            string path = VoicePath(f, extra);
            File.Delete(path);
            Throws<InvalidOperationException>(() => VoiceCompatibility.Configure(f.Root, c, english,
                delegate { }, delegate { throw new InvalidOperationException("base failure"); }, null));
            File.WriteAllBytes(path, extra.Data);
            Assert(Voices(f, c, "spanish"), "could not install a language without the missing destination");
            AssertVoices(f, c, "spanish");
            Assert(Voices(f, c, null) && !Voices(f, c, null), "removal did not finish");
            Assert(File.Exists(path) && PatchEngine.HashFile(path) == extra.Hash, "adopted the replacement English WAV");
        }
    }

    private static void VoiceMissingWithLock()
    {
        foreach (int index in new[] { 0, 1 })
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            var lang = c.Languages[0];
            Voices(f, c, lang.Language);
            string missing = VoicePath(f, lang.Files[index]);
            string remaining = VoicePath(f, lang.Files[1 - index]);
            File.Delete(missing);
            bool called = false;
            using (File.Open(remaining, FileMode.Open, FileAccess.Read, FileShare.None))
                Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, lang, delegate { }, () => called = true, null));
            Assert(!called && !File.Exists(missing) && PatchEngine.HashFile(remaining) == lang.Files[1 - index].Hash,
                "locked WAV did not block the base patch");
            PreserveOnRemoval(f, c, lang.Files[index]);
        }
    }

    private static void VoiceBaseFailure()
    {
        using (var f = new Fixture())
        {
            var c = VoiceFixture();
            Throws<IOException>(() => VoiceCompatibility.Configure(f.Root, c, c.Languages[0], delegate { },
                () => { throw new IOException("base failure"); }, null));
            Assert(!File.Exists(Path.Combine(f.Root, VoiceCompatibility.Marker)), "base failure published audio journal");
            foreach (VoiceFile file in c.Languages[0].Files) Assert(!File.Exists(VoicePath(f, file)), "base failure installed audio");
        }
    }

    private static void VoiceJunctionAndRace()
    {
        using (var f = new Fixture())
        using (var outside = new Fixture())
        {
            string junction = Path.Combine(f.Root, "CURRENTLANG");
            var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + junction + "\" \"" + outside.Root + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                process.StandardOutput.ReadToEnd(); process.StandardError.ReadToEnd(); process.WaitForExit();
                Assert(process.ExitCode == 0, "could not construct junction fixture");
            }
            try
            {
                var c = VoiceFixture(); Throws<IOException>(() => Voices(f, c, "spanish"));
                Assert(!Directory.Exists(Path.Combine(outside.Root, "VOICES")), "wrote through junction");
            }
            finally { Directory.Delete(junction); } // Delete only the link, never its target.
        }
        using (var f = new Fixture())
        {
            var c = VoiceFixture(); string first = VoicePath(f, c.Languages[0].Files[0]);
            Throws<IOException>(() => Voices(f, c, "spanish", i => {
                if (i == 0) { Directory.CreateDirectory(Path.GetDirectoryName(first)); File.WriteAllText(first, "racing user file"); }
            }));
            Assert(File.ReadAllText(first) == "racing user file", "late collision overwritten");
        }
    }
}
