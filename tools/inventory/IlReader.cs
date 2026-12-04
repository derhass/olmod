using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

class Instruction
{
    public OpCode opcode;
    public object operand;
}

static class IlReader
{
    static readonly Dictionary<short, OpCode> opcodes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null))
        .ToDictionary(o => o.Value);

    public static List<Instruction> Read(MethodBase method)
    {
        byte[] il = method.GetMethodBody().GetILAsByteArray();
        var module = method.Module;
        Type[] typeArguments = method.DeclaringType.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
        Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var code = new List<Instruction>();
        int position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
                value = (short)(0xFE00 | il[position++]);
            var instruction = new Instruction { opcode = opcodes[value] };
            switch (instruction.opcode.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineVar:
                    position += 1;
                    break;
                case OperandType.ShortInlineI:
                    instruction.operand = (sbyte)il[position];
                    position += 1;
                    break;
                case OperandType.InlineVar:
                    position += 2;
                    break;
                case OperandType.InlineI:
                    instruction.operand = BitConverter.ToInt32(il, position);
                    position += 4;
                    break;
                case OperandType.InlineString:
                    instruction.operand = module.ResolveString(BitConverter.ToInt32(il, position));
                    position += 4;
                    break;
                case OperandType.InlineMethod:
                    instruction.operand = ResolveMethod(module, BitConverter.ToInt32(il, position), typeArguments, methodArguments);
                    position += 4;
                    break;
                case OperandType.InlineField:
                    instruction.operand = ResolveField(module, BitConverter.ToInt32(il, position), typeArguments, methodArguments);
                    position += 4;
                    break;
                case OperandType.InlineSwitch:
                    position += 4 + 4 * BitConverter.ToInt32(il, position);
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    position += 8;
                    break;
                default:
                    position += 4;
                    break;
            }
            code.Add(instruction);
        }
        return code;
    }

    static FieldInfo ResolveField(Module module, int token, Type[] typeArguments, Type[] methodArguments)
    {
        try
        {
            return module.ResolveField(token, typeArguments, methodArguments);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    static MethodBase ResolveMethod(Module module, int token, Type[] typeArguments, Type[] methodArguments)
    {
        try
        {
            return module.ResolveMethod(token, typeArguments, methodArguments);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
