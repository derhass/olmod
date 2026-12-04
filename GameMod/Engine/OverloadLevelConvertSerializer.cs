using System.IO;
using System;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(OverloadLevelConvertSerializer), MethodType.Constructor, new[] { typeof(Stream) }

)]
    class BufferReads
    {
        static void Prefix(ref Stream readStream)
        {
            FastUserLevelLoad.BufferReadStream(ref readStream);
        }
    }

    [HarmonyPatch(typeof(OverloadLevelConvertSerializer), "SerializeIn_array")]
    class FastArrays
    {
        static bool Prefix(OverloadLevelConvertSerializer __instance, Type elementType, Stream ___m_stream, ref Array __result)
        {
            return FastUserLevelLoad.ReadArrayFast(__instance, elementType, ___m_stream, ref __result);
        }
    }
}
