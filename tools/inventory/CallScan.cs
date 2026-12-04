using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

class CallScan
{
    public readonly Dictionary<string, int> ConsoleCommands = new Dictionary<string, int>();
    public readonly Dictionary<string, int> CliFlags = new Dictionary<string, int>();
    public readonly Dictionary<string, int> PrefKeys = new Dictionary<string, int>();
    public readonly Dictionary<string, int> MessageHandlers = new Dictionary<string, int>();
    public readonly Dictionary<string, int> StringLiterals = new Dictionary<string, int>();

    const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    public CallScan(Assembly mod)
    {
        foreach (var type in AccessTools.GetTypesFromAssembly(mod))
            foreach (var method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared).Cast<MethodBase>()))
                if (method.GetMethodBody() != null)
                    Scan(method, IlReader.Read(method));
    }

    public static string[] Sorted(Dictionary<string, int> entries)
    {
        return entries.OrderBy(e => e.Key, StringComparer.Ordinal)
            .Select(e => e.Value == 1 ? e.Key : e.Key + "  x" + e.Value)
            .ToArray();
    }

    void Scan(MethodBase method, List<Instruction> code)
    {
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldstr)
                Add(StringLiterals, HarmonyState.Quote((string)code[i].operand));
            var callee = code[i].operand as MethodBase;
            if (callee == null || (code[i].opcode != OpCodes.Call && code[i].opcode != OpCodes.Callvirt))
                continue;

            string owner = callee.DeclaringType.Name;
            string name = callee.Name;
            if (owner == "uConsole" && name == "RegisterCommand")
                Add(ConsoleCommands, FirstArgument(method, code, i));
            else if (callee.DeclaringType.FullName == "GameMod.Core.GameMod" && (name == "FindArg" || name == "FindArgVal"))
                Add(CliFlags, FirstArgument(method, code, i));
            else if ((owner == "ModPrefs" || owner == "PlayerPrefs") && IsKeyAccess(name))
                Add(PrefKeys, owner + "." + name + " " + FirstArgument(method, code, i));
            else if (name == "RegisterHandler")
                Add(MessageHandlers, owner + "." + name + " " + FirstArgument(method, code, i) + " -> " + HandlerName(code, i));
        }
    }

    static bool IsKeyAccess(string name)
    {
        return name.StartsWith("Get") || name.StartsWith("Set") || name == "HasKey" || name == "DeleteKey";
    }

    static void Add(Dictionary<string, int> entries, string key)
    {
        int count;
        entries.TryGetValue(key, out count);
        entries[key] = count + 1;
    }

    static string FirstArgument(MethodBase method, List<Instruction> code, int call)
    {
        var callee = (MethodBase)code[call].operand;
        int valuesAboveFirstArgument = callee.GetParameters().Length;
        for (int i = call - 1; i >= 0; i--)
        {
            i = DelegateCacheStart(code, i);
            var flow = code[i].opcode.FlowControl;
            if (flow == FlowControl.Branch || flow == FlowControl.Cond_Branch)
                break;
            valuesAboveFirstArgument -= Pushes(code[i]);
            if (valuesAboveFirstArgument == 0)
                return Literal(code[i]) ?? Dynamic(method);
            if (valuesAboveFirstArgument < 0)
                break;
            valuesAboveFirstArgument += Pops(code[i]);
        }
        return Dynamic(method);
    }

    static int DelegateCacheStart(List<Instruction> code, int load)
    {
        var cache = code[load].operand as FieldInfo;
        if (code[load].opcode != OpCodes.Ldsfld || cache == null || !cache.Name.StartsWith("<>f__"))
            return load;
        for (int i = load - 1; i >= 0; i--)
            if (code[i].opcode == OpCodes.Ldsfld && Equals(code[i].operand, cache))
                return i;
        return load;
    }

    static string HandlerName(List<Instruction> code, int call)
    {
        for (int i = call - 1; i >= 0 && i >= call - 4; i--)
            if (code[i].opcode == OpCodes.Ldftn || code[i].opcode == OpCodes.Ldvirtftn)
                return ((MethodBase)code[i].operand).Name;
        return "?";
    }

    static string Dynamic(MethodBase method)
    {
        return "<dynamic in " + method.DeclaringType.Name + "." + method.Name + ">";
    }

    static string Literal(Instruction instruction)
    {
        var opcode = instruction.opcode;
        if (opcode == OpCodes.Ldstr)
            return HarmonyState.Quote((string)instruction.operand);
        if (opcode == OpCodes.Ldc_I4 || opcode == OpCodes.Ldc_I4_S)
            return Convert.ToInt32(instruction.operand).ToString();
        if (opcode == OpCodes.Ldc_I4_M1)
            return "-1";
        if (opcode.Name.StartsWith("ldc.i4."))
            return opcode.Name.Substring("ldc.i4.".Length);
        return null;
    }

    static int Pushes(Instruction instruction)
    {
        switch (instruction.opcode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: return 0;
            case StackBehaviour.Push1_push1: return 2;
            case StackBehaviour.Varpush:
                var method = instruction.operand as MethodInfo;
                return method != null && method.ReturnType == typeof(void) ? 0 : 1;
            default: return 1;
        }
    }

    static int Pops(Instruction instruction)
    {
        switch (instruction.opcode.StackBehaviourPop)
        {
            case StackBehaviour.Pop0: return 0;
            case StackBehaviour.Pop1:
            case StackBehaviour.Popi:
            case StackBehaviour.Popref: return 1;
            case StackBehaviour.Pop1_pop1:
            case StackBehaviour.Popi_pop1:
            case StackBehaviour.Popi_popi:
            case StackBehaviour.Popi_popi8:
            case StackBehaviour.Popi_popr4:
            case StackBehaviour.Popi_popr8:
            case StackBehaviour.Popref_pop1:
            case StackBehaviour.Popref_popi: return 2;
            case StackBehaviour.Varpop:
                var method = instruction.operand as MethodBase;
                if (method == null)
                    return 0;
                bool hasThis = !method.IsStatic && instruction.opcode != OpCodes.Newobj;
                return method.GetParameters().Length + (hasThis ? 1 : 0);
            default: return 3;
        }
    }
}
