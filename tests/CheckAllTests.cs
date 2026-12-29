using System;
using System.IO;
using System.Threading.Tasks;

internal static partial class SyncrashTests
{
    private static VoiceCatalog CheckAllCatalog(Fixture f)
    {
        VoiceCatalog catalog = VoiceFixture();
        catalog.DataHash = f.Spec.PakHash;
        byte[] bytes = VoicePakBytes(catalog.Languages[0]);
        catalog.Languages[0].PakHash = PatchEngine.HashBytes(bytes);
        Directory.CreateDirectory(Path.Combine(f.Root, "local"));
        File.WriteAllBytes(Path.Combine(f.Root, "local", "spanish.pak"), bytes);
        File.WriteAllText(Path.Combine(f.Root, "Settings.ini"), "[Language]\nDefault=Spanish\n");
        return catalog;
    }

    private static string Diagnose(Fixture f, VoiceCatalog catalog, int expected)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int code = Syncrash.CheckAll(f.Target, (path, inspect) =>
            PatchEngine.WithCheckedGame(path, f.Spec, f.Raw, delegate { }, (status, hash, pakHash) => {
                // Only the display names use production states. Validate the synthetic files first.
                bool installed = status == PatchStatus.AlreadyInstalled;
                Assert(hash == (installed ? f.Spec.ResultHash : f.Spec.SourceHash) && pakHash == f.Spec.PakHash,
                    "incorrect verified inputs");
                PatchSpec game = PatchEngine.SelectGameSpec("");
                return inspect(status, installed ? game.ResultHash : game.SourceHash, pakHash);
            }),
            delegate(string path, PatchStatus status, out bool complete) {
                return ScreenCompatibility.Check(Path.GetDirectoryName(path), ScreenFixture(), status, out complete);
            },
            delegate(string path, string dataHash, out bool complete) {
                return VoiceCompatibility.CheckLanguage(Path.GetDirectoryName(path), catalog, dataHash, out complete);
            }, output, errors);
        string text = output.ToString() + errors.ToString();
        Assert(!text.Contains(f.Root) && !text.Contains(f.Spec.PakHash) && !text.Contains(f.Spec.SourceHash),
            "private diagnostic output");
        Assert(code == expected && (errors.ToString().Length != 0) == (expected == 1 || expected == 4),
            "unexpected combined result " + code + " " + text);
        return text;
    }

    private static void CheckAllStates()
    {
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = CheckAllCatalog(f);
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            string audio = Path.Combine(f.Root, VoiceCompatibility.Marker);
            string text = Diagnose(f, catalog, 0);
            Assert(text.Contains("0/6") && text.Contains("no instalada") && text.Contains("español"), "pending options");
            Assert(!File.Exists(marker) && !Directory.Exists(Path.GetDirectoryName(audio)) &&
                !Directory.Exists(Path.Combine(f.Root, "CURRENTLANG")) && PatchEngine.HashFile(f.Target) == f.Spec.SourceHash,
                "diagnosis created state");
            ScreenFile[] files = ScreenFixture();
            f.Apply();
            foreach (var file in files) File.WriteAllBytes(Path.Combine(f.Root, file.Name), file.Data);
            File.WriteAllBytes(marker, ScreenCompatibility.Marker(files));
            Assert(Diagnose(f, catalog, 0).Contains("Voces pendientes"), "missing voices ignored");
            Voices(f, catalog, "spanish");
            DateTime stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            foreach (string file in Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories))
                File.SetLastWriteTimeUtc(file, stamp);
            text = Diagnose(f, catalog, 3);
            Assert(text.Contains("6/6") && text.Contains("instaladas y verificadas"), "complete state");
            File.Delete(Path.Combine(f.Root, files[2].Name));
            File.Delete(VoicePath(f, catalog.Languages[0].Files[0]));
            text = Diagnose(f, catalog, 0);
            Assert(text.Contains("winmm.dll activo") && text.Contains("Voces pendientes"), "partial state");
            foreach (string file in Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories))
                Assert(File.GetLastWriteTimeUtc(file) == stamp, "combined check wrote a file");
            Assert(File.Exists(audio) && File.Exists(marker) && !File.Exists(Path.Combine(f.Root, files[2].Name)) &&
                !File.Exists(VoicePath(f, catalog.Languages[0].Files[0])) && f.Stages() == 0, "combined check repaired files");
        }
    }

    private static void CheckAllErrors()
    {
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = CheckAllCatalog(f);
            string foreign = Path.Combine(f.Root, "winmm.dll");
            File.WriteAllBytes(foreign, ScreenFixture()[3].Data);
            string text = Diagnose(f, catalog, 1);
            Assert(text.Contains("Pantalla:") && text.Contains("Voces pendientes") &&
                PatchEngine.HashFile(foreign) == ScreenFixture()[3].Hash, "foreign screen component");
            File.Delete(foreign);
            catalog.DataHash = f.Spec.ResultHash;
            Assert(Diagnose(f, catalog, 1).Contains("Voces:"), "ignored voice catalog data hash");
            catalog.DataHash = f.Spec.PakHash;
            File.Delete(Path.Combine(f.Root, "local", "spanish.pak"));
            Assert(Diagnose(f, catalog, 1).Contains("local/"), "missing language pack");
            File.Delete(Path.Combine(f.Root, "Settings.ini"));
            text = Diagnose(f, catalog, 1);
            Assert(text.Contains("Settings.ini") && text.Contains("no instalada"), "missing settings hid screen state");
            File.WriteAllBytes(f.Pak, f.Source);
            text = Diagnose(f, catalog, 1);
            Assert(text.Contains("Packs/data.pak") && !text.Contains("Settings.ini"), "checked options on incompatible data");
            Assert(!Directory.Exists(Path.Combine(f.Root, VoiceCompatibility.StateDirectory)) &&
                PatchEngine.HashFile(f.Target) == f.Spec.SourceHash, "failure wrote state");
        }
    }

    private static void CheckAllBusy()
    {
        using (var f = new Fixture())
        {
            VoiceCatalog catalog = CheckAllCatalog(f);
            PatchEngine.WithCheckedGame(f.Target, f.Spec, f.Raw, delegate { }, (status, hash, pakHash) => {
                Throws<IOException>(() => File.OpenWrite(f.Pak).Dispose());
                return Task.Run(() => Diagnose(f, catalog, 4)).Result;
            });
            Voices(f, catalog, "spanish");
            string gate = Path.Combine(f.Root, VoiceCompatibility.StateDirectory, "lock");
            using (File.Open(gate, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                Diagnose(f, catalog, 4);
            Diagnose(f, catalog, 0);
        }
    }

    private static void CheckAllCli()
    {
        using (var f = new Fixture())
        {
            string output, error;
            string args = "--check-all \"" + f.Target + "\"";
            foreach (string invalid in new[] { "--check-all", "--check-all \" \"", args + " extra" })
                Assert(Redirected(invalid, out output, out error) == 2 && output == "" && error.Contains("--check-all"),
                    "invalid arguments accepted");
            File.Delete(f.Pak);
            Assert(Redirected(args, out output, out error) == 1 && output == "" && error.Contains("gbr.exe") &&
                !error.Contains("data.pak") && !error.Contains(f.Root) && !error.Contains(f.Spec.SourceHash),
                "unknown executable: leaked data or checked the PAK first");
            Assert(PatchEngine.HashFile(f.Target) == f.Spec.SourceHash && Directory.GetFiles(f.Root, "*",
                SearchOption.AllDirectories).Length == 1, "CLI changed the installation");
            args = "--check-all \"" + Path.Combine(f.Root, "missing", "gbr.exe") + "\"";
            Assert(Redirected(args, out output, out error) == 1 && output == "" && error.Contains("gbr.exe") &&
                !error.Contains(f.Root), "missing executable disclosure");
        }
    }
}
