using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

internal static partial class SyncrashTests
{
    private const string GuardPak = "6926c286b8e44dba9244723fbcd153a3ee8fc28633e3c22cc49c27d206c96d50";

    private static void AllGuardRecipes()
    {
        const string steam = "72b09d1abd4f311efe4213a9a1110185519bde4db4ee57769d346b475c748473";
        const string withoutLaa = "752c95a475e62b0d61d88ec9fb7fabc07758cb217ab152d78651385a5de3d2cc";
        const string three = CurseGuard.BeforeHash, four = CurseGuard.AfterHash;
        const string rc1 = MenuGuard.Rc1Hash, rc1WithoutCurse = MenuGuard.Rc1WithoutCurseHash;
        const string full = MenuGuard.NewHash, withoutCurse = MenuGuard.WithoutCurseHash;
        Assert(four == MenuGuard.OldHash, "Inconsistent four-guard state");

        var recipes = new Dictionary<string, Recipe>();
        Action<string, string, string> route = (name, from, to) => recipes.Add(name, ReadGuardRecipe(name, from, to));
        route("Recipe", steam, full);
        route("UpgradeV2", withoutLaa, full);
        route("upgrade-laa", three, full);
        route("menu-guard", four, full);
        route("curse-with-menu", withoutCurse, full);
        route("menu-rc1", rc1, full);
        route("upgrade-rc1-minus", rc1WithoutCurse, full);

        route("CurseGuard", three, four);
        route("CurseGuardRemove", four, three);
        route("menu-guard-remove", full, four);
        route("curse-with-menu-remove", full, withoutCurse);
        route("menu-only", three, withoutCurse);
        route("menu-only-remove", withoutCurse, three);

        // RC1 has room exit only. Removing it is not the inverse of upgrading it.
        route("curse-rc1", rc1WithoutCurse, rc1);
        route("curse-rc1-remove", rc1, rc1WithoutCurse);
        route("menu-only-rc1", rc1WithoutCurse, withoutCurse);
        route("menu-rc1-remove", rc1, four);
        route("menu-only-rc1-remove", rc1WithoutCurse, three);
        Assert(recipes.Count == 18, "Incomplete guard recipe coverage");

        PatchSpec installed = PatchEngine.SelectGameSpec(full);
        Assert(installed.ResultHash == full && installed.PakHash == GuardPak, "Already installed route");
        PatchEngine.ReadRecipe(PatchEngine.LoadEmbeddedRecipe(installed), installed);
        CheckGuardImages(recipes);
    }

    private static byte[] GuardResource(Assembly assembly, string name)
    {
        using (var stream = assembly.GetManifestResourceStream("Syncrash." + name))
        using (var bytes = new MemoryStream())
        {
            Assert(stream != null, "Missing " + name + " in " + assembly.GetName().Name);
            stream.CopyTo(bytes);
            return bytes.ToArray();
        }
    }

    private static Recipe ReadGuardRecipe(string name, string from, string to)
    {
        byte[] raw = GuardResource(typeof(SyncrashTests).Assembly, name);
        byte[] embedded = GuardResource(appAssembly, name);
        Assert(raw.SequenceEqual(embedded), name + " differs in the built application");
        PatchSpec spec;
        if (to == MenuGuard.NewHash)
        {
            spec = PatchEngine.SelectGameSpec(from);
            Assert(raw.SequenceEqual(PatchEngine.LoadEmbeddedRecipe(spec)), name + " selected the wrong resource");
        }
        else if (name == "CurseGuard" || name == "CurseGuardRemove")
        {
            // These two pins are local to the file-based CurseGuard.Execute command.
            string pin = name == "CurseGuard" ? "2c57f63766cae3ed4936f1fd16954e0a1b9ec606b3261bfe0c577f2a0a447d42"
                : "5267caa51427dc679d9cc4e5be0a3351bc702dab98d1a1949b980bb276ed3c32";
            spec = new PatchSpec(from, to, GuardPak, pin, 4460544, 4460544, true);
        }
        else spec = MenuGuard.Spec(from, to, GuardPak, name);

        Assert(spec.SourceHash == from && spec.ResultHash == to && spec.PakHash == GuardPak &&
            spec.SourceBytes == (name == "Recipe" ? 4456448 : 4460544) && spec.ResultBytes == 4460544 &&
            spec.IsUpgrade == (name != "Recipe"), name + " unexpected specification");
        Assert(PatchEngine.HashBytes(embedded) == spec.RecipeHash, name + " wrong embedded SHA256");
        var wrongPin = new PatchSpec(from, to, GuardPak, spec.SourceHash, spec.SourceBytes, spec.ResultBytes, spec.IsUpgrade);
        Throws<InvalidDataException>(() => PatchEngine.ReadRecipe(raw, wrongPin));
        return PatchEngine.ReadRecipe(raw, spec);
    }

    private static void CopyGuardBytes(byte[] image, int offset, string hex)
    {
        for (int i = 0; i < hex.Length; i += 2)
            image[offset + i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
    }

    private static void CheckGuardImages(Dictionary<string, Recipe> recipes)
    {
        // Only published ranges in zero-filled arrays. Derive each input from its direct route to full.
        Recipe original = recipes["Recipe"];
        var full = new byte[original.ResultBytes];
        foreach (var entry in original.Patches.Concat(original.AppendNonzero))
            CopyGuardBytes(full, entry.Offset, entry.After);
        var states = new Dictionary<string, byte[]> { { original.ResultSha, full } };
        foreach (var recipe in recipes.Values.Where(r => r.ResultSha == original.ResultSha))
        {
            var source = new byte[recipe.SourceBytes];
            Array.Copy(full, source, source.Length);
            foreach (var entry in recipe.Patches) CopyGuardBytes(source, entry.Offset, entry.Before);
            states.Add(recipe.SourceSha, source);
        }

        var hashes = states.ToDictionary(s => s.Key, s => PatchEngine.HashBytes(s.Value));
        Assert(hashes.Values.Distinct().Count() == 8, "Expected eight distinct synthetic states");
        foreach (var pair in recipes)
        {
            Recipe recipe = pair.Value;
            byte[] source = states[recipe.SourceSha];
            var spec = new PatchSpec(hashes[recipe.SourceSha], hashes[recipe.ResultSha], GuardPak, "",
                recipe.SourceBytes, recipe.ResultBytes);
            byte[] result = PatchEngine.BuildImage(source, recipe, spec);
            Assert(result.SequenceEqual(states[recipe.ResultSha]), pair.Key + " inconsistent target");
            Assert(PatchEngine.HashBytes(source) == spec.SourceHash, pair.Key + " changed its input");
        }
    }
}
