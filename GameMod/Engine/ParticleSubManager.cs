using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(ParticleSubManager), "StartParticleInstant")]
    class MPLavaTrackStartParticleInstant
    {
        static IEnumerable<CodeInstruction> Transpiler(ILGenerator ilGen, IEnumerable<CodeInstruction> codes)
        {
            return MPLavaTrack.TranspileStartParticleInstant(ilGen, codes);
        }
    }
}
