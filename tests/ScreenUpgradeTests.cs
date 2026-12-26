using System;
using System.IO;
using System.Text;

internal static partial class SyncrashTests
{
    // Pin historical inputs independently of the current production table.
    private static ScreenFile[] PriorScreen(bool smooth, bool legacy = false)
    {
        var files = ScreenCompatibility.ProductionFiles(smooth);
        files[3] = new ScreenFile("winmm.dll", "34a17195617d5a3a5471807053b6d566a591278dfc8c531cc89d84ce077cbcd6");
        files[2] = new ScreenFile("dxwnd.dll", legacy ?
            "d46109c8cfa9111e33cb4136f605407beef4bbd809047b3a06792ce0e8adabc3" :
            "829edcdfbc72e2c9b06d76f1ca64eed0279f0d01ab6bb54bde80cc53d66f7e89");
        if (legacy) files[1] = new ScreenFile("dxwnd.dxw", "d22373941271d906e49a5d66dde020be2e3bdc49cc3020ceea954420d838592a");
        return files;
    }

    private static void ScreenGenerations()
    {
        var generations = new[] { ScreenCompatibility.ProductionFiles(false), ScreenCompatibility.ProductionFiles(true),
            PriorScreen(false), PriorScreen(true), PriorScreen(false,true) };
        using (var f = new Fixture())
        {
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            for (int group = 0; group < generations.Length; ++group)
            for (int mask = 0; mask < 16; ++mask)
            {
                ScreenFile[] files = generations[group];
                string record = Encoding.UTF8.GetString(ScreenCompatibility.Marker(files));
                if (mask != 15) record = record.Replace("screen-v1\n", "screen-p" + mask.ToString("X") + "\n");
                File.WriteAllBytes(marker, Encoding.UTF8.GetBytes(record));
                var found = ScreenCompatibility.InstalledFiles(f.Root);
                Assert(Hex(ScreenCompatibility.Marker(found)) == Hex(ScreenCompatibility.Marker(files)), "wrong generation");
                Assert((ScreenCompatibility.PreviousInstallation(f.Root) != null) == (group >= 2), "wrong upgrade policy");
                Assert(ScreenCompatibility.Remove(f.Root,found,delegate {},null) && !File.Exists(marker), "incomplete record left");
            }
            File.WriteAllText(marker, "unrecognized record");
            Throws<IOException>(() => ScreenCompatibility.PreviousInstallation(f.Root));
            Assert(File.ReadAllText(marker) == "unrecognized record", "unknown record changed");
        }
    }

    private static ScreenFile[] UpdatedScreenFixture()
    {
        var files = ScreenFixture();
        for (int i = 2; i < files.Length; i++)
        {
            byte[] data = { 66, (byte)i, 56, 12 };
            files[i] = new ScreenFile(files[i].Name, PatchEngine.HashBytes(data)) { Data = data };
        }
        return files;
    }

    private static void ScreenUpgradeRecovery()
    {
        // Fail after each old component is removed, after switching the record,
        // and after the new renderer is published. Retry or remove the remainder.
        for (int stop = 0; stop < 4; ++stop)
        foreach (bool remove in new[] { false, true })
        using (var f = new Fixture())
        {
            var old = ScreenFixture();
            var next = UpdatedScreenFixture();
            ScreenCompatibility.Install(f.Root, old, () => f.Apply(), delegate {}, null);
            string proxy = Path.Combine(f.Root, "winmm.dll");
            string renderer = Path.Combine(f.Root, "dxwnd.dll");
            string shared = Path.Combine(f.Root, "dxwnd.dxw");
            DateTime stamp = new DateTime(2020,1,1);
            File.SetLastWriteTimeUtc(shared, stamp);
            bool triggered = false;
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, next, () => f.Apply(), delegate {
                if (stop < 2 && !File.Exists(proxy) && File.Exists(renderer) == (stop == 0))
                {
                    triggered = true;
                    throw new IOException("pause before journal switch");
                }
            }, i => {
                if ((stop == 2 && i == 0) || (stop == 3 && i == 3))
                {
                    triggered = true;
                    throw new IOException("pause after journal switch");
                }
            }, dir => old));
            Assert(triggered && !File.Exists(proxy), "old proxy was not withdrawn first");
            Assert(!ScreenCompatibility.Inspect(f.Root,stop < 2 ? old : next), "inconsistent partial record");
            if (!remove)
            {
                Assert(ScreenCompatibility.Install(f.Root,next,() => f.Apply(),delegate {},null,
                    dir => stop < 2 ? old : null), "migration retry failed");
                Assert(ScreenCompatibility.Inspect(f.Root,next) && File.GetLastWriteTimeUtc(shared) == stamp, "retained data changed");
            }
            Assert(ScreenCompatibility.Remove(f.Root, remove && stop < 2 ? old : next,delegate {},null), "cleanup failed");
            Assert(!File.Exists(shared) && !File.Exists(renderer) && !File.Exists(proxy), "incomplete removal");
        }
    }

    private static void ScreenUpgradeConflicts()
    {
        for (int scenario = 0; scenario < 5; scenario++)
        using (var f = new Fixture())
        {
            var old = ScreenFixture();
            var next = UpdatedScreenFixture();
            ScreenCompatibility.Install(f.Root,old,() => f.Apply(),delegate {},null);
            string renderer = Path.Combine(f.Root,"dxwnd.dll");
            string proxy = Path.Combine(f.Root,"winmm.dll");
            string marker = Path.Combine(f.Root,ScreenCompatibility.MarkerName);
            if (scenario == 0) File.WriteAllText(renderer,"foreign");
            if (scenario == 1) File.SetAttributes(renderer,FileAttributes.ReadOnly);
            if (scenario == 2) File.Delete(marker);
            if (scenario == 3) File.WriteAllBytes(marker,Encoding.UTF8.GetBytes(
                Encoding.UTF8.GetString(ScreenCompatibility.Marker(old)).Replace("screen-v1\n","screen-pB\n")));
            string original = PatchEngine.HashFile(renderer);
            bool patched = false;
            try
            {
                using (var held = scenario == 4 ? File.OpenRead(renderer) : null)
                    Throws<IOException>(() => ScreenCompatibility.Install(f.Root,next,delegate {
                        patched = true;
                        return f.Apply();
                    },delegate {},null,dir => old));
                Assert(PatchEngine.HashFile(renderer) == original, "other file changed");
                if (scenario < 4) Assert(!patched && File.Exists(proxy), "conflict detected after writing");
                else
                {
                    Assert(!File.Exists(proxy), "partial migration left old proxy active");
                    Assert(ScreenCompatibility.Install(f.Root,next,() => f.Apply(),delegate {},null,dir => old),
                           "locked renderer lost its claim");
                }
            }
            finally { if (scenario == 1) File.SetAttributes(renderer,FileAttributes.Normal); }
        }
    }

    // Reconstruct the on-disk states on both sides of each individual move
    // and deletion. Merely checking a record must never rewrite it.
    private static void ScreenPendingOperations()
    {
        foreach (bool adding in new[] { true, false })
        foreach (bool completed in new[] { false, true })
        foreach (bool remove in new[] { false, true })
        for (int i = 0; i < 4; i++)
        using (var f = new Fixture())
        {
            var files = ScreenFixture();
            string marker = Path.Combine(f.Root,ScreenCompatibility.MarkerName);
            string path = Path.Combine(f.Root,files[i].Name);
            string stage = Path.Combine(f.Root,"in-flight.tmp");
            int mask = (1 << i) - 1;
            for (int j = 0; j < i; j++) File.WriteAllBytes(Path.Combine(f.Root,files[j].Name),files[j].Data);
            string origin = adding ? stage : path;
            File.WriteAllBytes(origin,files[i].Data);
            byte[] pending = ScreenCompatibility.PendingMarker(files,mask,i,origin);
            Assert(Encoding.UTF8.GetString(pending).Contains("\npending "), "file identity not available");
            File.WriteAllBytes(marker,pending);
            if (completed)
            {
                if (adding) File.Move(stage,path);
                else File.Delete(path);
            }
            Assert(!ScreenCompatibility.Inspect(f.Root,files) && Hex(File.ReadAllBytes(marker)) == Hex(pending),
                "check modified or completed a pending record");
            if (!remove)
            {
                ScreenCompatibility.Install(f.Root,files,() => f.Apply(),delegate {},null);
                Assert(ScreenCompatibility.Inspect(f.Root,files), "did not resume publication");
                Assert(Hex(File.ReadAllBytes(marker)) == Hex(ScreenCompatibility.Marker(files)), "pending record not cleared");
            }
            Assert(ScreenCompatibility.Remove(f.Root,files,delegate {},null), "pending removal failed");
            Assert(!File.Exists(path) && !File.Exists(marker), "incomplete recovery");
        }
    }

    private static void ScreenPendingReplacement()
    {
        foreach (bool identical in new[] { false, true })
        using (var f = new Fixture())
        {
            var files = ScreenFixture();
            ScreenCompatibility.Install(f.Root,files,() => f.Apply(),delegate {},null);
            string marker = Path.Combine(f.Root,ScreenCompatibility.MarkerName);
            string proxy = Path.Combine(f.Root,files[3].Name);
            var pending = ScreenCompatibility.PendingMarker(files,15,3,proxy);
            File.WriteAllBytes(marker,pending);
            if (identical)
            {
                File.Move(proxy,Path.Combine(f.Root,"original.bin"));
                File.WriteAllBytes(proxy,files[3].Data);
            }
            else File.WriteAllText(proxy,"other bytes");
            string before = PatchEngine.HashFile(proxy);
            bool patched = false;
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root,files,delegate {
                patched = true;
                return f.Apply();
            },delegate {},null));
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root,files,delegate {},null));
            Assert(!patched && PatchEngine.HashFile(proxy) == before && Hex(File.ReadAllBytes(marker)) == Hex(pending),
                "adopted a replacement from a pending record");
        }
    }

    private static byte[] ScreenPayload(string name)
    {
        using (Stream stream = appAssembly.GetManifestResourceStream("Syncrash.Screen." + name))
        using (var copy = new MemoryStream())
        {
            Assert(stream != null, "resource missing: " + name);
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }

    private static void ScreenReleaseUpgrade(string previousDirectory)
    {
        foreach (bool fromSmooth in new[] { false,true })
        foreach (bool toSmooth in new[] { false,true })
        for (int interrupted = 0; interrupted < 4; ++interrupted)
        using (var f = new Fixture())
        {
            var old = PriorScreen(fromSmooth);
            var next = ScreenCompatibility.ProductionFiles(toSmooth);
            for (int i = 0; i < next.Length; i++)
            {
                next[i].Data = ScreenPayload(i == 1 && toSmooth ? "SmoothProfile" : next[i].Name);
                old[i].Data = i >= 2 ? File.ReadAllBytes(Path.Combine(previousDirectory, old[i].Name)) :
                    ScreenPayload(i == 1 && fromSmooth ? "SmoothProfile" : old[i].Name);
            }
            if (interrupted == 1)
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root,old,() => f.Apply(),delegate {},
                    i => { if (i == 3) throw new IOException("previous install interrupted"); }));
            else ScreenCompatibility.Install(f.Root,old,() => f.Apply(),delegate {},null);
            if (interrupted >= 2)
            {
                string proxy = Path.Combine(f.Root,old[3].Name);
                File.WriteAllBytes(Path.Combine(f.Root,ScreenCompatibility.MarkerName),
                    ScreenCompatibility.PendingMarker(old,15,3,proxy));
                if (interrupted == 3) File.Delete(proxy);
            }
            Assert(ScreenCompatibility.PreviousInstallation(f.Root) != null, "old profile not recognized");
            Assert(ScreenCompatibility.Install(f.Root,next,() => f.Apply(),delegate {},null,
                ScreenCompatibility.PreviousInstallation), "upgrade not applied");
            Assert(ScreenCompatibility.PreviousInstallation(f.Root) == null &&
                   ScreenCompatibility.Inspect(f.Root,next), "upgrade incomplete");
            Assert(!ScreenCompatibility.Install(f.Root,next,() => f.Apply(),delegate {},null,
                ScreenCompatibility.PreviousInstallation), "repeat changed files");
            Assert(ScreenCompatibility.Remove(f.Root,ScreenCompatibility.InstalledFiles(f.Root),delegate {},null),
                "release removal failed");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result) && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData),
                "migration changed game files");
        }
    }
}
