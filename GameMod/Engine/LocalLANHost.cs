using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(LocalLANHost), "GetServerLocation")]
    class ServerLocationPatch
    {
        private static bool Prefix(ref string __result)
        {
            return Core.ServerLocation.ReportOlmodVersion(ref __result);
        }
    }

    [HarmonyPatch(typeof(LocalLANHost), "Log")]
    class ServerLogReduceLocalLANHost
    {
        static void Prefix(ref string message, ref object[] args)
        {
            MatchmakerLog.FlattenLogMessage(ref message, ref args);
        }
    }
}
