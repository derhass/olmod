using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.Replay;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(RobotMatcen), "Start")]
    public class Matcen_Start_FixedHp
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return MatcenHp.TranspileStart(code);
        }
    }

    [HarmonyPatch(typeof(RobotMatcen), "MatcenFrame")]
    class Robots_RobotMatcen_MatcenFrame
    {
        static bool Prefix()
        {
            return Robots.RobotMatcenMatcenFramePrefix();
        }
    }
}
