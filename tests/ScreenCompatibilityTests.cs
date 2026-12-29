using System;
using System.IO;
using System.Threading.Tasks;

internal static partial class SyncrashTests
{
    private static void EmbeddedSources()
    {
        using (var f = new Fixture())
        {
            Throws<ArgumentException>(() => Syncrash.PatchGame(f.Target, false, true));
            string target = Path.Combine(f.Root, "sources.zip");
            bool embedded = Array.IndexOf(appAssembly.GetManifestResourceNames(), "Syncrash.ScreenSources") >= 0;
            Assert(Cli("--export-screen-sources \"" + target + "\"") == (embedded ? 0 : 1), "export exit code");
            if (embedded)
            {
                byte[] data = File.ReadAllBytes(target);
                using (Stream stream = appAssembly.GetManifestResourceStream("Syncrash.ScreenSourcesHash"))
                using (var reader = new StreamReader(stream))
                    Assert(PatchEngine.HashBytes(data) == reader.ReadToEnd().Trim(), "source archive hash mismatch");
                Assert(data.Length > 4 && data[0] == 'P' && data[1] == 'K', "not a source ZIP");
            }
            else Assert(!File.Exists(target), "base build left an export");
            File.WriteAllText(target, "user file");
            Assert(Cli("--export-screen-sources \"" + target + "\"") == 1, "overwrote existing target");
            Assert(File.ReadAllText(target) == "user file", "existing export was modified");
        }
    }

    private static ScreenFile[] ScreenFixture()
    {
        string[] names = { "Syncrash-screen-LICENSE.txt", "dxwnd.dxw", "dxwnd.dll", "winmm.dll" };
        var files = new ScreenFile[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            byte[] data = { 11, (byte)i, 29 };
            files[i] = new ScreenFile(names[i], PatchEngine.HashBytes(data)) { Data = data };
        }
        return files;
    }

    private static void ScreenLifecycle()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "not installed");
            Assert(ScreenCompatibility.Inspect(f.Root, files), "screen incomplete");
            DateTime old = new DateTime(2020, 1, 1);
            foreach (ScreenFile file in files) File.SetLastWriteTimeUtc(Path.Combine(f.Root,file.Name), old);
            Assert(!ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "idempotence");
            foreach (ScreenFile file in files) Assert(File.GetLastWriteTimeUtc(Path.Combine(f.Root,file.Name)) == old, "rewritten");
            ScreenCompatibility.Remove(f.Root, files, delegate { }, null);
            ScreenCompatibility.Remove(f.Root, files, delegate { }, null);
            Assert(!File.Exists(Path.Combine(f.Root,ScreenCompatibility.MarkerName)), "marker left");
            foreach (ScreenFile file in files) Assert(!File.Exists(Path.Combine(f.Root,file.Name)), "screen file left");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result) && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData), "game changed by removal");
        }
    }

    private static void ScreenDeselection()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null, () => f.Apply()), "base not applied without screen");
            Assert(!ScreenCompatibility.Remove(f.Root, files, delegate { }, null, () => f.Apply()), "unchecked repeat changed files");
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string voices = Path.Combine(f.Root, "CurrentLang", "voices");
            Directory.CreateDirectory(voices);
            File.WriteAllText(Path.Combine(voices, "owned.wav"), "voices remain");
            File.WriteAllText(Path.Combine(f.Root, "unrelated.txt"), "user file");
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null, () => f.Apply()), "screen not removed");
            Assert(!ScreenCompatibility.Remove(f.Root, files, delegate { }, null, () => f.Apply()), "removed twice");
            foreach (ScreenFile file in files) Assert(!File.Exists(Path.Combine(f.Root, file.Name)), "screen residue");
            Assert(!File.Exists(Path.Combine(f.Root, ScreenCompatibility.MarkerName)), "ownership residue");
            Assert(File.ReadAllText(Path.Combine(voices, "owned.wav")) == "voices remain", "voices changed");
            Assert(File.ReadAllText(Path.Combine(f.Root, "unrelated.txt")) == "user file", "unrelated changed");
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Result) && Hex(File.ReadAllBytes(f.Pak)) == Hex(f.PakData), "base or PAK changed");
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "cannot enable again");
        }
    }

    private static void ScreenDeselectionFailure()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            File.WriteAllBytes(Path.Combine(f.Root, "winmm.dll"), files[3].Data);
            bool patched = false;
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null,
                () => { patched = true; return f.Apply(); }));
            Assert(!patched && Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source), "foreign screen patched base");
            File.Delete(Path.Combine(f.Root, "winmm.dll"));
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null,
                () => { throw new IOException("base rejected"); }));
            Assert(ScreenCompatibility.Inspect(f.Root, files), "base failure removed screen");
            File.WriteAllText(Path.Combine(f.Root, "dxwnd.dxw"), "edited");
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null,
                () => { patched = true; return f.Apply(); }));
            Assert(!patched, "changed screen patched base");
            foreach (ScreenFile file in files) Assert(File.Exists(Path.Combine(f.Root, file.Name)), "partial removal");
        }
    }

    private static void ScreenMissingBeforeBase()
    {
        foreach (bool partial in new[] { false, true })
        foreach (string operation in new[] { "repair", "remove", "upgrade" })
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            if (partial)
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                    i => { if (i == 3) throw new IOException("interrupted"); }));
            else ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            string missing = Path.Combine(f.Root, files[2].Name);
            File.Delete(missing);
            string before = PatchEngine.HashFile(marker);
            Assert(!ScreenCompatibility.Inspect(f.Root, files) && PatchEngine.HashFile(marker) == before,
                "inspection changed a missing component's record");
            bool called = false;
            Func<PatchStatus> fail = delegate { called = true; throw new IOException("base rejected"); };
            if (operation == "remove")
                Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null, fail));
            else if (operation == "upgrade")
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, UpdatedScreenFixture(), fail, delegate { }, null, dir => files));
            else Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, fail, delegate { }, null));
            Assert(called && !File.Exists(missing) && File.Exists(Path.Combine(f.Root, files[3].Name)) == !partial,
                "failure changed components or did not reach the base patch");
            File.WriteAllBytes(missing, files[2].Data);
            string reduced = PatchEngine.HashFile(marker);
            called = false;
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null,
                delegate { called = true; return f.Apply(); }));
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, fail, delegate { }, null));
            Assert(!called && PatchEngine.HashFile(missing) == files[2].Hash && PatchEngine.HashFile(marker) == reduced,
                "identical replacement was claimed after " + operation);
            File.Move(missing, Path.Combine(f.Root, "user-backup.bin"));
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null) && !File.Exists(marker),
                "could not remove the remaining confirmed components");
        }
    }

    private static void ScreenMissingWithLock()
    {
        foreach (int missing in new[] { 0, 3 })
        using (var f = new Fixture())
        {
            var files = ScreenFixture();
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string path = Path.Combine(f.Root, files[missing].Name);
            string other = Path.Combine(f.Root, files[3 - missing].Name);
            File.Delete(path);
            bool patched = false;
            using (File.Open(other, FileMode.Open, FileAccess.Read, FileShare.None))
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files,
                    delegate { patched = true; return f.Apply(); }, delegate { }, null));
            Assert(!patched && !File.Exists(path) && PatchEngine.HashFile(other) == files[3 - missing].Hash,
                "locked component did not stop the patch");
            File.WriteAllBytes(path, files[missing].Data);
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null));
            Assert(PatchEngine.HashFile(path) == files[missing].Hash, "replacement lost after a lock");
        }
    }

    private static void ScreenBaseFailureRetry()
    {
        foreach (bool remove in new[] { false, true })
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            DateTime stamp = new DateTime(2020, 1, 1);
            File.SetLastWriteTimeUtc(marker, stamp);
            foreach (ScreenFile file in files) File.SetLastWriteTimeUtc(Path.Combine(f.Root, file.Name), stamp);
            Func<PatchStatus> fail = delegate { throw new IOException("base rejected"); };
            Action attempt = delegate {
                if (remove) ScreenCompatibility.Remove(f.Root, files, delegate { }, null, fail);
                else ScreenCompatibility.Install(f.Root, files, fail, delegate { }, null);
            };
            Throws<IOException>(attempt);
            Assert(ScreenCompatibility.Inspect(f.Root, files) && File.GetLastWriteTimeUtc(marker) == stamp,
                "base failure changed complete installation record");
            foreach (ScreenFile file in files)
                Assert(File.GetLastWriteTimeUtc(Path.Combine(f.Root, file.Name)) == stamp, "complete component rewritten");
            File.Delete(Path.Combine(f.Root, files[1].Name));
            Throws<IOException>(attempt);
            Assert(PatchEngine.HashFile(marker) != PatchEngine.HashBytes(ScreenCompatibility.Marker(files)),
                "missing component still claimed after base failure");
            if (!remove)
            {
                Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "repair retry failed");
                Assert(ScreenCompatibility.Inspect(f.Root, files), "incomplete repair");
            }
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null) && !File.Exists(marker), "removal retry failed");
        }
    }

    private static void ScreenForeignFiles()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string collision = Path.Combine(f.Root,"winmm.dll");
            File.WriteAllBytes(collision, files[3].Data); // Same bytes still need explicit ownership.
            bool called = false;
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files,
                () => { called = true; return f.Apply(); }, delegate { }, null));
            Assert(!called && Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source), "collision patched game");
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null));
            Assert(File.Exists(collision), "foreign file removed");
            File.Delete(collision);
            File.WriteAllText(Path.Combine(f.Root,ScreenCompatibility.MarkerName), "foreign marker");
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null));
            Assert(Hex(File.ReadAllBytes(f.Target)) == Hex(f.Source), "bad marker patched game");
        }
    }

    private static void ScreenInterrupted()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            IOException error = Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                i => { if (i == 2) throw new UnauthorizedAccessException("denied"); }));
            Assert(error.Message.Contains("ejecutable quedó instalado") && SyncrashWindow.DescribeApplyError(error).Contains("Acceso denegado"), "state/advice lost");
            Assert(!File.Exists(Path.Combine(f.Root,"winmm.dll")), "proxy installed before dependencies");
            Assert(!ScreenCompatibility.Inspect(f.Root,files), "partial called complete");
            Assert(Directory.GetFiles(f.Root,"*.tmp").Length == 0, "stage leaked");
            Assert(ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },null), "resume failed");
            ScreenCompatibility.Remove(f.Root,files,delegate { },null);
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { }, i => { throw new IOException("interrupted"); }));
            ScreenCompatibility.Remove(f.Root,files,delegate { },null);
            Assert(!File.Exists(Path.Combine(f.Root,ScreenCompatibility.MarkerName)), "partial removal failed");
        }
    }

    private static void ScreenInvalidPayload()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            files[2].Data[0]++;
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },null));
            Assert(Hex(File.ReadAllBytes(f.Target))==Hex(f.Source), "bad payload patched executable");
            files = ScreenFixture();
            Throws<InvalidOperationException>(() => ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),
                delegate { throw new InvalidOperationException("game running"); },null));
            Assert(!File.Exists(Path.Combine(f.Root,ScreenCompatibility.MarkerName)), "game-open check wrote");
        }
    }

    private static void ScreenChangedRemoval()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },null);
            File.WriteAllText(Path.Combine(f.Root,"dxwnd.dxw"),"changed config");
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root,files,delegate { },null));
            foreach (ScreenFile file in files) Assert(File.Exists(Path.Combine(f.Root,file.Name)),"partial removal before validation");
            Assert(File.ReadAllText(Path.Combine(f.Root,"dxwnd.dxw"))=="changed config","changed config lost");
        }
    }

    private static void ScreenInterruptedRemoval()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },null);
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root,files,delegate { },
                i => { if(i==2) throw new UnauthorizedAccessException("denied"); }));
            Assert(!File.Exists(Path.Combine(f.Root,"winmm.dll")),"proxy removal order");
            Assert(File.Exists(Path.Combine(f.Root,ScreenCompatibility.MarkerName)),"ownership lost");
            ScreenCompatibility.Remove(f.Root,files,delegate { },null);
            Assert(!ScreenCompatibility.Inspect(f.Root,files),"not removed");
        }
    }

    private static void ScreenReappearedDuringRemoval()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string proxy = Path.Combine(f.Root, files[3].Name);
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            IOException error = Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, i => {
                if (i != 2) return;
                Assert(!File.Exists(proxy), "proxy was not removed first");
                File.WriteAllBytes(proxy, files[3].Data);
            }));
            Assert(error.Message.Contains(files[3].Name) && PatchEngine.HashFile(proxy) == files[3].Hash, "unreported residue");
            for (int i = 0; i < 3; i++)
                Assert(PatchEngine.HashFile(Path.Combine(f.Root, files[i].Name)) == files[i].Hash, "removed a dependency under a reactivated proxy");
            Assert(File.Exists(marker), "lost record");
            Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null));
            Assert(PatchEngine.HashFile(proxy) == files[3].Hash, "retry removed the reappeared file");
            File.Move(proxy, Path.Combine(f.Root, "user-backup.dll"));
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null), "retry failed");
            Assert(!File.Exists(marker) && !File.Exists(proxy), "removal incomplete");
            Assert(!ScreenCompatibility.Remove(f.Root, files, delegate { }, null), "repeat changed files");
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "cannot reactivate");
        }
    }

    private static void ScreenReadOnlyRemoval()
    {
        foreach (string name in new[] { ScreenCompatibility.MarkerName, "dxwnd.dxw" })
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string path = Path.Combine(f.Root, name);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            try
            {
                bool called = false;
                Assert(!ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "read-only reinstall");
                IOException error = Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null,
                    () => { called = true; return f.Apply(); }));
                Assert(!called && error.Message.Contains(name) && error.Message.Contains("solo lectura"), "missing preflight");
                Assert(ScreenCompatibility.Inspect(f.Root, files), "partially removed read-only installation");
                Assert((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0, "read-only flag cleared");
            }
            finally { File.SetAttributes(path, FileAttributes.Normal); }
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null), "retry after restoring write access");
        }
    }

    private static void ScreenLateConflict()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string path = Path.Combine(f.Root, files[3].Name);
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, delegate {
                PatchStatus status = f.Apply();
                File.WriteAllBytes(path, files[3].Data);
                return status;
            }, delegate { }, null));
            Assert(!File.Exists(Path.Combine(f.Root, ScreenCompatibility.MarkerName)), "adopted a late foreign file");
            Assert(PatchEngine.HashFile(path) == files[3].Hash, "late foreign file lost");
            Assert(!File.Exists(Path.Combine(f.Root, files[0].Name)), "partial install after conflict");
        }
    }

    private static void ScreenMissingDependency()
    {
        foreach (int missing in new[] { 1, 2 })
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string dependency = Path.Combine(f.Root, files[missing].Name);
            IOException error = Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(),
                delegate { }, i => { if (i == 3) File.Delete(dependency); }));
            Assert(!File.Exists(Path.Combine(f.Root, "winmm.dll")), "proxy published despite a missing dependency");
            Assert(error.Message.Contains(files[missing].Name), "missing dependency was not identified");
            Assert(File.Exists(Path.Combine(f.Root, ScreenCompatibility.MarkerName)), "lost recovery record");
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "repair failed");
            Assert(ScreenCompatibility.Inspect(f.Root, files), "repair incomplete");
        }
    }

    private static void ScreenRepairOrder()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string proxy = Path.Combine(f.Root, "winmm.dll");
            File.Delete(Path.Combine(f.Root, "dxwnd.dll"));
            File.SetAttributes(proxy, FileAttributes.ReadOnly);
            bool patched = false;
            try
            {
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files,
                    () => { patched = true; return f.Apply(); }, delegate { }, null));
                Assert(!patched && File.Exists(proxy), "modified a read-only loader");
            }
            finally { File.SetAttributes(proxy, FileAttributes.Normal); }
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                i => { if (i == 2) throw new IOException("interrupted repair"); }));
            Assert(!File.Exists(proxy), "loader still enabled without its DLL");
            Assert(File.Exists(Path.Combine(f.Root, ScreenCompatibility.MarkerName)), "repair lost the record");
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "retry failed");
            Assert(ScreenCompatibility.Inspect(f.Root, files), "incomplete after retry");
        }
    }

    private static void ScreenMissingRecord()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                i => { if (i == 0) File.Delete(marker); }));
            foreach (ScreenFile file in files)
                Assert(!File.Exists(Path.Combine(f.Root, file.Name)), "installed without a record");
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "retry failed");
        }
    }

    private static void ScreenUnwrittenClaims()
    {
        for (int stop = 0; stop < 4; stop++)
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                i => { if (i == stop) throw new IOException("interrupted"); }));
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            string before = PatchEngine.HashFile(marker);
            for (int i = stop; i < files.Length; i++)
            {
                string path = Path.Combine(f.Root, files[i].Name);
                File.WriteAllBytes(path, files[i].Data);
                Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null));
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null));
                Assert(PatchEngine.HashFile(path) == files[i].Hash && PatchEngine.HashFile(marker) == before,
                    "unwritten file was claimed");
                File.Delete(path);
            }
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "could not resume");
            Assert(PatchEngine.HashFile(marker) == PatchEngine.HashBytes(ScreenCompatibility.Marker(files)), "changed v1 format");
        }
    }

    private static void ScreenLockedRemoval()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
            string dll = Path.Combine(f.Root, "dxwnd.dll");
            using (var locked = File.OpenRead(dll))
                Throws<IOException>(() => ScreenCompatibility.Remove(f.Root, files, delegate { }, null));
            Assert(File.Exists(dll), "removed locked DLL");
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null), "lost claim on locked component");
            Assert(!File.Exists(dll), "DLL remained after retry");
        }
    }

    private static void ScreenLockedRecord()
    {
        foreach (bool repair in new[] { false, true })
        for (int stop = 0; stop < 4; stop++)
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            string component = Path.Combine(f.Root, files[stop].Name);
            string marker = Path.Combine(f.Root, ScreenCompatibility.MarkerName);
            if (repair)
            {
                ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null);
                File.Delete(component);
            }
            FileStream reader = null;
            try
            {
                Throws<IOException>(() => ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { },
                    i => { if (i == stop) reader = File.OpenRead(marker); }));
                Assert(reader != null && !File.Exists(component), "published without writable record");
            }
            finally { if (reader != null) reader.Dispose(); }
            Assert(ScreenCompatibility.Install(f.Root, files, () => f.Apply(), delegate { }, null), "retry after lock failed");
            Assert(ScreenCompatibility.Inspect(f.Root, files), "incomplete after record lock");
            Assert(ScreenCompatibility.Remove(f.Root, files, delegate { }, null), "removal after lock failed");
        }
    }

    private static void ScreenConcurrent()
    {
        using (var f = new Fixture())
        {
            ScreenFile[] files = ScreenFixture();
            ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },i => {
                if(i != 0) return;
                Task other = Task.Run(() => Throws<PatchBusyException>(() =>
                    ScreenCompatibility.Install(f.Root,files,()=>f.Apply(),delegate { },null)));
                if(!other.Wait(5000)) throw new Exception("concurrent screen check timed out");
            });
            Assert(ScreenCompatibility.Inspect(f.Root,files),"concurrent check broke install");
        }
    }
}
