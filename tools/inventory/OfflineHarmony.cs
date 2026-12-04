using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static class OfflinePatcher
{
    static readonly MethodInfo placeholder = AccessTools.Method(typeof(OfflinePatcher), "Placeholder");

    static void Placeholder() { }

    public static Harmony PatchAll(Assembly mod, List<string> failures)
    {
        var updateWrapper = AccessTools.Method(AccessTools.TypeByName("HarmonyLib.PatchFunctions"), "UpdateWrapper");
        new Harmony("inventory.offline").Patch(updateWrapper, new HarmonyMethod(AccessTools.Method(typeof(OfflinePatcher), "SkipReplacement")));
        SetInitializeState(mod);

        var harmony = new Harmony("olmod.olmod");
        foreach (var type in AccessTools.GetTypesFromAssembly(mod))
        {
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                failures.Add("patch class " + type.FullName + ": " + FirstLine(e));
            }
        }
        return harmony;
    }

    static bool SkipReplacement(ref MethodInfo __result)
    {
        __result = placeholder;
        return false;
    }

    static void SetInitializeState(Assembly mod)
    {
        var engine = Assembly.Load("Assembly-CSharp");
        AccessTools.Field(mod.GetType("GameMod.Core.GameMod"), "GameVersion").SetValue(null, engine.GetName().Version);

        var config = mod.GetType("GameMod.Config");
        var settings = AccessTools.Field(config, "Settings");
        string trackerUrl = (string)AccessTools.Field(config, "DEFAULT_TRACKER_BASE_URL").GetValue(null);
        string json = "{\"trackerBaseUrl\": " + HarmonyState.Quote(trackerUrl) + "}";
        settings.SetValue(null, AccessTools.Method(settings.FieldType, "Parse", new[] { typeof(string) }).Invoke(null, new object[] { json }));
    }

    internal static string FirstLine(Exception e)
    {
        while (e.InnerException != null)
            e = e.InnerException;
        return e.GetType().Name + ": " + e.Message.Split('\n')[0];
    }
}

static class HarmonyState
{
    static readonly MethodInfo getSortedPatchMethods = AccessTools.Method(AccessTools.TypeByName("HarmonyLib.PatchFunctions"), "GetSortedPatchMethods");

    public static IEnumerable<string> SortedPatches(Harmony harmony)
    {
        foreach (var original in PatchedMethods(harmony))
        {
            var info = Harmony.GetPatchInfo(original);
            foreach (var kind in new[] { "Prefix", "Postfix", "Transpiler", "Finalizer" })
            {
                var patches = PatchesOfKind(info, kind);
                foreach (var method in Sorted(original, patches))
                {
                    var patch = patches.First(p => p.PatchMethod == method);
                    yield return Describe(original) + " | " + kind + " | " + ClassName(method.DeclaringType) + "." + method.Name + " | p" + patch.priority;
                }
            }
        }
    }

    public static IEnumerable<string> TranspiledIL(Harmony harmony, List<string> failures)
    {
        return MethodIL(harmony, failures, "transpile ", original => PatchProcessor.GetCurrentInstructions(original));
    }

    public static IEnumerable<string> OriginalIL(Harmony harmony, List<string> failures)
    {
        return MethodIL(harmony, failures, "read original ", original => PatchProcessor.GetOriginalInstructions(original));
    }

    static IEnumerable<string> MethodIL(Harmony harmony, List<string> failures, string failure, Func<MethodBase, List<CodeInstruction>> read)
    {
        foreach (var original in PatchedMethods(harmony))
        {
            if (Harmony.GetPatchInfo(original).Transpilers.Count == 0)
                continue;
            List<CodeInstruction> instructions;
            try
            {
                instructions = read(original);
            }
            catch (Exception e)
            {
                failures.Add(failure + Describe(original) + ": " + OfflinePatcher.FirstLine(e));
                continue;
            }
            yield return "== " + Describe(original);
            var labels = new Dictionary<Label, int>();
            foreach (var instruction in instructions)
                yield return "  " + Format(instruction, labels);
        }
    }

    static string ClassName(Type type)
    {
        return type.DeclaringType == null ? type.Name : ClassName(type.DeclaringType) + "+" + type.Name;
    }

    static IEnumerable<MethodBase> PatchedMethods(Harmony harmony)
    {
        return harmony.GetPatchedMethods().OrderBy(Describe, StringComparer.Ordinal);
    }

    static Patch[] PatchesOfKind(Patches info, string kind)
    {
        switch (kind)
        {
            case "Prefix": return info.Prefixes.ToArray();
            case "Postfix": return info.Postfixes.ToArray();
            case "Transpiler": return info.Transpilers.ToArray();
            default: return info.Finalizers.ToArray();
        }
    }

    static List<MethodInfo> Sorted(MethodBase original, Patch[] patches)
    {
        return (List<MethodInfo>)getSortedPatchMethods.Invoke(null, new object[] { original, patches, false });
    }

    internal static string Describe(MethodBase method)
    {
        string parameters = string.Join(",", method.GetParameters().Select(p => p.ParameterType.Name).ToArray());
        return method.DeclaringType.FullName + "::" + method.Name + "(" + parameters + ")";
    }

    static string Format(CodeInstruction instruction, Dictionary<Label, int> labels)
    {
        string prefix = string.Concat((instruction.labels ?? new List<Label>()).Select(l => LabelName(l, labels) + ": ").ToArray());
        string blocks = string.Concat((instruction.blocks ?? new List<ExceptionBlock>()).Select(b => "[" + b.blockType + "] ").ToArray());
        string operand = FormatOperand(instruction.operand, labels);
        return prefix + blocks + instruction.opcode.Name + (operand.Length > 0 ? " " + operand : "");
    }

    static string FormatOperand(object operand, Dictionary<Label, int> labels)
    {
        if (operand == null)
            return "";
        if (operand is MethodBase)
            return Describe((MethodBase)operand);
        if (operand is FieldInfo)
            return ((FieldInfo)operand).DeclaringType.FullName + "::" + ((FieldInfo)operand).Name;
        if (operand is Type)
            return ((Type)operand).FullName;
        if (operand is string)
            return Quote((string)operand);
        if (operand is LocalBuilder)
            return "V_" + ((LocalBuilder)operand).LocalIndex;
        if (operand is Label)
            return LabelName((Label)operand, labels);
        if (operand is Label[])
            return "(" + string.Join(",", ((Label[])operand).Select(l => LabelName(l, labels)).ToArray()) + ")";
        if (operand is IFormattable)
            return ((IFormattable)operand).ToString(null, CultureInfo.InvariantCulture);
        return operand.ToString();
    }

    static string LabelName(Label label, Dictionary<Label, int> labels)
    {
        int index;
        if (!labels.TryGetValue(label, out index))
            labels[label] = index = labels.Count;
        return "L" + index;
    }

    internal static string Quote(string text)
    {
        return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";
    }
}
