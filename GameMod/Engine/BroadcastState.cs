using System.Collections.Generic;
using System.Collections;
using System.Net.Sockets;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(BroadcastState), "EnumerateNetworkInterfaces")]
    class MPMonoDNSFix
    {
        private static bool Prepare()
        {
            return MonoDnsWorkaround.IsRunningOnWindows();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MonoDnsWorkaround.TranspileEnumerateNetworkInterfaces(codes);
        }
    }

    [HarmonyPatch(typeof(BroadcastState), "Tick")]
    class ServerPingTick
    {
        private static bool Prepare()
        {
            return MPInternet.ServerEnabled;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return ServerPingResponder.TranspileTick(codes);
        }
    }

    [HarmonyPatch(typeof(BroadcastState), "InitInternetMatch")]
    class MPInternetServer
    {
        private static bool Prefix(BroadcastState __instance) {
            return MPInternet.BindServerSocket(__instance);
        }
    }

    [HarmonyPatch(typeof(BroadcastState), "InternalSendPacket")]
    class MPInternetServerSend
    {
        private static bool Prepare()
        {
            return MPInternet.ServerEnabled;
        }

        private static bool Prefix(byte[] buffer, int bufferSize, IDictionary ___m_clientStates, UdpClient ___m_receiveClient)
        {
            return MPInternet.SendToClientStates(buffer, bufferSize, ___m_clientStates, ___m_receiveClient);
        }
    }

    [HarmonyPatch(typeof(BroadcastState), "InternalSendPacket")]
    class MPInternetFixUnreachableServerException
    {
        private static Exception Finalizer(Exception __exception) {
            return MPInternet.AbortOnSocketException(__exception);
        }
    }

    [HarmonyPatch]
    class MPInternetFixHangOnUnreachableServer
    {
        public static MethodBase TargetMethod()
        {
            return MPInternet.FindReceiveCallback();
        }

        private static Exception Finalizer(object __instance, Exception __exception) {
            return MPInternet.SignalReadLoopExit(__instance, __exception);
        }
    }
}
