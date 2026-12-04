using HarmonyLib;
using Overload;
using System.Collections.Generic;
using System.Reflection.Emit;

// by Tobias
namespace GameMod
{
    static class MPLongPwd
    {
        internal static IEnumerable<CodeInstruction> TranspileProcessInputField(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 16)
                {
                    code.operand = 127;
                }
                yield return code;
            }
        }
    }
}
