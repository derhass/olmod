using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using GameMod.Replay;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    // Client handle kill feed in custom colors
    [HarmonyPatch(typeof(NetworkMessageManager), "AddKillMessage")]
    class MPTeams_NetworkMessageManager_AddKillMessage
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileAddKillMessage(codes);
        }
    }

    // Client handle Full Chat message in custom colors
    [HarmonyPatch(typeof(NetworkMessageManager), "AddFullChatMessage")]
    class MPTeams_NetworkMessageManager_AddFullChatMessage
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileAddFullChatMessage(codes);
        }
    }

    // Client handle Quick Chat in custom colors
    [HarmonyPatch(typeof(NetworkMessageManager), "AddQuickChatMessage")]
    class MPTeams_NetworkMessageManager_AddQuickChatMessage
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileAddQuickChatMessage(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMessageManager), "AddKillMessage")]
    public static class MPSoundExt_NetworkMessageManager_AddKillMessage
    {
        public static void Postfix(int killer_connection_id)
        {
            MPSoundExt.PlayOwnKillSound(killer_connection_id);
        }
    }

    [HarmonyPatch(typeof(NetworkMessageManager), "AddFullChatMessage")]
    class DisableProfanityFilter_NetworkMessageManager_AddFullChatMessage
    {
        static void Prefix(ref string msg)
        {
            DisableProfanityFilter.FilterChatMessage(ref msg);
        }
    }

    [HarmonyPatch(typeof(NetworkMessageManager), "AddFullChatMessage")]
    class RecorderChat_AddFullChatMessage
    {
        static void Postfix(string sender_name, MpTeam sender_team, string msg)
        {
            RecorderChat.AddFullChatMessagePostfix(sender_name, sender_team, msg);
        }
    }

    [HarmonyPatch(typeof(NetworkMessageManager), "AddQuickChatMessage")]
    class RecorderChat_AddQuickChatMessage
    {
        static void Postfix(string sender_name, MpTeam sender_team, int qc_idx)
        {
            RecorderChat.AddQuickChatMessagePostfix(sender_name, sender_team, qc_idx);
        }
    }
}
