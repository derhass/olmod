using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class PatchDump
{
    static readonly string[] Kinds = { "Prefix", "Postfix", "Transpiler", "Finalizer" };

    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: patchdump.exe <GameMod.dll> <Overload_Data/Managed>");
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

        var assembly = Assembly.LoadFrom(args[0]);
        if (args.Length >= 4 && args[2] == "--il")
            return TranspilerIL.Dump(assembly, args[3]);
        var rows = new List<string[]>();
        int ordinal = 0;
        foreach (var type in AccessTools.GetTypesFromAssembly(assembly))
        {
            var attrs = HarmonyMethodExtensions.GetFromType(type);
            if (attrs == null || attrs.Count == 0)
                continue;
            var info = HarmonyMethod.Merge(attrs);
            var methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            string target = Describe(info, methods);
            int classPriority = info.priority;
            foreach (var method in methods)
            {
                string kind = KindOf(method);
                if (kind == null)
                    continue;
                var own = HarmonyMethod.Merge(HarmonyMethodExtensions.GetFromMethod(method));
                int priority = own.priority != -1 ? own.priority : classPriority != -1 ? classPriority : Priority.Normal;
                string before = string.Join(",", (own.before ?? info.before ?? new string[0]));
                string after = string.Join(",", (own.after ?? info.after ?? new string[0]));
                rows.Add(new[] { target, kind, priority.ToString("D4"), before, after, (ordinal++).ToString("D5"), type.Name, HasPrepare(methods) ? "prepare" : "" });
            }
        }

        foreach (var row in rows.OrderBy(r => r[0], StringComparer.Ordinal).ThenBy(r => Array.IndexOf(Kinds, r[1]))
                     .ThenByDescending(r => r[2]).ThenBy(r => r[5]))
            Console.WriteLine(string.Join(" | ", new[] { row[0], row[1], "p" + int.Parse(row[2]), row[3], row[4], row[6], row[7] }));
        return 0;
    }

    internal static string Describe(HarmonyMethod info, MethodInfo[] methods)
    {
        var targetMethod = methods.FirstOrDefault(m => m.Name == "TargetMethod" || m.Name == "TargetMethods");
        if (targetMethod != null)
            return "TargetMethod()@" + ResolveTargets(targetMethod);
        string args = info.argumentTypes == null ? "" : "(" + string.Join(",", info.argumentTypes.Select(t => t == null ? "null" : t.Name).ToArray()) + ")";
        string methodType = info.methodType.HasValue && info.methodType.Value != MethodType.Normal ? "[" + info.methodType.Value + "]" : "";
        return (info.declaringType != null ? info.declaringType.FullName : "?") + "." + info.methodName + args + methodType;
    }

    static string ResolveTargets(MethodInfo targetMethod)
    {
        try
        {
            var result = targetMethod.Invoke(null, targetMethod.GetParameters().Select(p => (object)null).ToArray());
            var targets = result is MethodBase ? new[] { (MethodBase)result } : ((IEnumerable<MethodBase>)result).ToArray();
            return string.Join("+", targets.Select(t => t == null ? "null" : t.DeclaringType.FullName + "." + t.Name).ToArray());
        }
        catch (Exception e)
        {
            return "?(" + (e.InnerException ?? e).GetType().Name + ")";
        }
    }

    static string KindOf(MethodInfo method)
    {
        foreach (var a in method.GetCustomAttributes(false))
        {
            string n = a.GetType().Name;
            if (n == "HarmonyPrefix") return "Prefix";
            if (n == "HarmonyPostfix") return "Postfix";
            if (n == "HarmonyTranspiler") return "Transpiler";
            if (n == "HarmonyFinalizer") return "Finalizer";
            if (n == "HarmonyReversePatch") return "ReversePatch";
        }
        return Kinds.Contains(method.Name) ? method.Name : null;
    }

    static bool HasPrepare(MethodInfo[] methods)
    {
        return methods.Any(m => m.Name == "Prepare" || m.GetCustomAttributes(false).Any(a => a.GetType().Name == "HarmonyPrepare"));
    }
}
