using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class Inventory
{
    static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Usage: inventory.exe <GameMod.dll> <Overload_Data/Managed> <output directory>");
            return 2;
        }
        string managed = args[1];
        string modDir = Path.GetDirectoryName(Path.GetFullPath(args[0]));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (var dir in new[] { managed, modDir })
                if (File.Exists(Path.Combine(dir, name)))
                    return Assembly.LoadFrom(Path.Combine(dir, name));
            return null;
        };
        var mod = Assembly.LoadFrom(args[0]);
        string outDir = args[2];
        Directory.CreateDirectory(outDir);

        var failures = new List<string>();
        var harmony = OfflinePatcher.PatchAll(mod, failures);
        File.WriteAllLines(Path.Combine(outDir, "patches.txt"), HarmonyState.SortedPatches(harmony).ToArray());
        File.WriteAllLines(Path.Combine(outDir, "transpiled-il.txt"), HarmonyState.TranspiledIL(harmony, failures).ToArray());
        File.WriteAllLines(Path.Combine(outDir, "offline-failures.txt"), failures.OrderBy(f => f, StringComparer.Ordinal).ToArray());
        var readFailures = new List<string>();
        File.WriteAllLines(Path.Combine(outDir, "original-il.txt"), HarmonyState.OriginalIL(harmony, readFailures).Concat(readFailures).ToArray());

        var calls = new CallScan(mod);
        File.WriteAllLines(Path.Combine(outDir, "console-commands.txt"), CallScan.Sorted(calls.ConsoleCommands));
        File.WriteAllLines(Path.Combine(outDir, "cli-flags.txt"), CallScan.Sorted(calls.CliFlags));
        File.WriteAllLines(Path.Combine(outDir, "pref-keys.txt"), CallScan.Sorted(calls.PrefKeys));
        File.WriteAllLines(Path.Combine(outDir, "message-handlers.txt"), CallScan.Sorted(calls.MessageHandlers));
        File.WriteAllLines(Path.Combine(outDir, "string-literals.txt"), CallScan.Sorted(calls.StringLiterals));
        File.WriteAllLines(Path.Combine(outDir, "message-types.txt"), MessageTypes(mod).ToArray());
        Console.WriteLine("inventory: {0} patched methods, {1} offline failures -> {2}", harmony.GetPatchedMethods().Count(), failures.Count, outDir);
        return 0;
    }

    static IEnumerable<string> MessageTypes(Assembly mod)
    {
        var type = AccessTools.GetTypesFromAssembly(mod).First(t => t.Name == "MessageTypes");
        return type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => f.Name + " = " + f.GetRawConstantValue())
            .OrderBy(line => line, StringComparer.Ordinal);
    }
}
