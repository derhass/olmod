using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod {
    static class MPMaxPlayer
    {
        // fixup max 0 players (because of truncation to 4 bits) to 16 players
        internal static void AfterDeserializePacked(PrivateMatchDataMessage __result)
        {
            if (__result.m_max_players_for_match == 0)
                __result.m_max_players_for_match = 16;
        }

        internal static IEnumerable<CodeInstruction> TranspileFindPrivateMatchGrouping(IEnumerable<CodeInstruction> instructions)
        {
            int n = 0;
            var codes = new List<CodeInstruction>(instructions);
            for (var i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_I4_2) // set min_players to 1, for join-in-progress
                {
                    codes[i].opcode = OpCodes.Ldc_I4_1;
                    n++;
                }
            }
            if (n != 2)
                Debug.LogErrorFormat("[MaxPlayer] FindPrivateMatchGrouping: patched {0} sites, expected 2", n);
            return codes;
        }

        internal static void AfterFindPrivateMatchGrouping(DistributedMatchUp.Match[] __result)
        {
            Debug.LogFormat("[MaxPlayer] {0} FindPrivateMatchGrouping result: {1}", DateTime.Now, __result == null ? "null" : __result.Length.ToString());
        }

        // increase PingsMessage to 16 entries
        internal static bool BeforePingsMessageConstructor(PingsMessage __instance)
        {
            var pings = __instance.m_pings = new ClientPing[16];
            for (int i = 0; i < 16; i++)
                pings[i] = new ClientPing();
            return false;
        }

        internal static MethodBase TryLocalMatchmakingTarget()
        {
            foreach (var x in typeof(NetworkMatch).GetNestedTypes(BindingFlags.NonPublic))
                if (x.Name.Contains("TryLocalMatchmaking"))
                {
                    var m = AccessTools.Method(x, "<>m__0");
                    if (m != null)
                        return m;
                }
            Debug.LogError("[MaxPlayer] TryLocalMatchmaking: target method not found");
            return null;
        }

        internal static IEnumerable<CodeInstruction> TranspileTryLocalMatchmaking(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions)
                if (code.opcode == OpCodes.Ldc_R8 && (double)code.operand == 2.0) // min players: default to 1
                    yield return new CodeInstruction(OpCodes.Ldc_R8, 1.0);
                else
                    yield return code;
        }

        // increase PlayerSnapshotToClientMessage to 16 entries
        internal static void BeforeNetworkPlayerAwake(Player __instance)
        {
            __instance.m_snapshot_buffer.m_snapshots = new PlayerSnapshot[16];
            MPNoPositionCompression.m_new_snapshot_buffer.m_snapshots = new NewPlayerSnapshot[16];
        }

        internal static IEnumerable<CodeInstruction> TranspileNetworkPlayerAwake(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 10)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 160);
                else
                    yield return code;
            }
        }

        internal static void BeforeDeserialize(PlayerSnapshotToClientMessage __instance)
        {
            if (__instance.m_snapshots.Length == 8)
                __instance.m_snapshots = new PlayerSnapshot[16];
        }

        internal static IEnumerable<CodeInstruction> TranspileFindAssistPlayer(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions)
                if (code.opcode == OpCodes.Ldc_I4_7)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 16 - 1);
                else if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 10)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 160);
                else
                    yield return code;
        }

        internal static IEnumerable<CodeInstruction> TranspilePlayerConstructor(IEnumerable<CodeInstruction> instructions)
        {
            int Ldc_I4_s_10_count = 0;

            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 10 &&
                    ++Ldc_I4_s_10_count == 2)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 160);
                else
                    yield return code;
            }
        }

        internal static IEnumerable<CodeInstruction> TranspileAddRecentDamage(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 10)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 160);
                else
                    yield return code;
            }
        }

        internal static IEnumerable<CodeInstruction> TranspileUpdateNetworkPlayer(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Ldc_I4_S && (sbyte)code.operand == 10)
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 160);
                else
                    yield return code;
            }
        }
    }
}
