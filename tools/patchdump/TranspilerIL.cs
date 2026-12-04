using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static class TranspilerIL
{
    public static int Dump(Assembly assembly, string target)
    {
        int dot = target.LastIndexOf('.');
        var type = Assembly.Load("Assembly-CSharp").GetType(target.Substring(0, dot)) ?? AccessTools.TypeByName(target.Substring(0, dot));
        if (type == null)
        {
            Console.Error.WriteLine("ERROR: type not found: " + target.Substring(0, dot));
            return 1;
        }
        var originals = AccessTools.GetDeclaredMethods(type).Where(m => m.Name == target.Substring(dot + 1)).ToList();
        if (originals.Count != 1)
        {
            Console.Error.WriteLine("ERROR: " + originals.Count + " methods match " + target + " (overloads are not supported)");
            return 1;
        }
        var original = originals[0];
        ILGenerator generator;
        var baseline = PatchProcessor.GetOriginalInstructions(original, out generator);
        Console.WriteLine("=== original " + target + " (" + baseline.Count + " instructions)");
        Print(baseline);

        foreach (var patchType in AccessTools.GetTypesFromAssembly(assembly))
        {
            var attrs = HarmonyMethodExtensions.GetFromType(patchType);
            if (attrs == null || attrs.Count == 0)
                continue;
            var info = HarmonyMethod.Merge(attrs);
            if (info.declaringType != type || info.methodName != original.Name)
                continue;
            var transpiler = patchType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .FirstOrDefault(m => m.Name == "Transpiler" || m.GetCustomAttributes(false).Any(a => a.GetType().Name == "HarmonyTranspiler"));
            if (transpiler == null)
                continue;
            ILGenerator gen;
            var input = PatchProcessor.GetOriginalInstructions(original, out gen);
            var before = input.Select(Format).ToList();
            List<string> after;
            try
            {
                var args = transpiler.GetParameters().Select(p =>
                    p.ParameterType == typeof(ILGenerator) ? (object)gen :
                    typeof(MethodBase).IsAssignableFrom(p.ParameterType) ? (object)original :
                    (object)input.Select(c => new CodeInstruction(c)).ToList()).ToArray();
                var result = (IEnumerable<CodeInstruction>)transpiler.Invoke(null, args);
                after = result.Select(Format).ToList();
            }
            catch (Exception e)
            {
                Console.WriteLine("=== " + patchType.Name + ": THROWS " + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message);
                continue;
            }
            Console.WriteLine("=== " + patchType.Name + (before.SequenceEqual(after) ? ": NO CHANGE (pattern did not match)" : ": changes"));
            PrintDiff(before, after);
        }
        return 0;
    }

    static string Format(CodeInstruction c)
    {
        string operand = c.operand == null ? "" :
            c.operand is MethodBase ? ((MethodBase)c.operand).DeclaringType.Name + "::" + ((MethodBase)c.operand).Name :
            c.operand is FieldInfo ? ((FieldInfo)c.operand).DeclaringType.Name + "::" + ((FieldInfo)c.operand).Name :
            c.operand is Label ? "L" + ((Label)c.operand).GetHashCode() :
            c.operand is string ? "\"" + c.operand + "\"" :
            c.operand.ToString();
        string labels = c.labels.Count > 0 ? string.Join(",", c.labels.Select(l => "L" + l.GetHashCode()).ToArray()) + ": " : "";
        return labels + c.opcode + " " + operand;
    }

    static void Print(List<CodeInstruction> codes)
    {
        for (int i = 0; i < codes.Count; i++)
            Console.WriteLine(i.ToString("D4") + "  " + Format(codes[i]));
    }

    static void PrintDiff(List<string> a, List<string> b)
    {
        int prefix = 0;
        while (prefix < a.Count && prefix < b.Count && a[prefix] == b[prefix]) prefix++;
        int suffix = 0;
        while (suffix < a.Count - prefix && suffix < b.Count - prefix && a[a.Count - 1 - suffix] == b[b.Count - 1 - suffix]) suffix++;
        if (prefix == a.Count && prefix == b.Count)
            return;
        var lcs = Lcs(a.Skip(prefix).Take(a.Count - prefix - suffix).ToList(), b.Skip(prefix).Take(b.Count - prefix - suffix).ToList());
        int ctx = Math.Max(0, prefix - 3);
        for (int i = ctx; i < prefix; i++) Console.WriteLine("  " + i.ToString("D4") + "  " + a[i]);
        foreach (var line in lcs.Select(l => l.Replace("@@", "")))
            Console.WriteLine(line);
        for (int i = a.Count - suffix; i < Math.Min(a.Count, a.Count - suffix + 3); i++) Console.WriteLine("  " + i.ToString("D4") + "  " + a[i]);
    }

    static List<string> Lcs(List<string> a, List<string> b)
    {
        var t = new int[a.Count + 1, b.Count + 1];
        for (int i = a.Count - 1; i >= 0; i--)
            for (int j = b.Count - 1; j >= 0; j--)
                t[i, j] = a[i] == b[j] ? t[i + 1, j + 1] + 1 : Math.Max(t[i + 1, j], t[i, j + 1]);
        var o = new List<string>();
        int x = 0, y = 0;
        while (x < a.Count || y < b.Count)
        {
            if (x < a.Count && y < b.Count && a[x] == b[y]) { x++; y++; continue; }
            if (y < b.Count && (x == a.Count || t[x, y + 1] >= t[x + 1, y])) o.Add("+       " + b[y++]);
            else o.Add("-       " + a[x++]);
        }
        return o;
    }
}
