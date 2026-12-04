using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(ChunkManager), "UpdateLights")]
    class MPObserverLights
    {
        static bool Prefix()
        {
            return MPObserver.OnUpdateLights();
        }
    }

    [HarmonyPatch(typeof(ChunkManager), "FadeLights")]
    class MPObserverLightsFade
    {
        static bool Prefix()
        {
            return MPObserver.OnFadeLights();
        }
    }

    [HarmonyPatch(typeof(ChunkManager), "ActivateChunks")]
    class MPFixGhostProjectiles_ChunkManager_ActivateChunks
    {
        static bool Prefix(GameObject[] ___m_master_chunk_array, int ___m_num_chunks_in_level)
        {
            return MPFixGhostProjectiles.BeforeActivateChunks(___m_master_chunk_array, ___m_num_chunks_in_level);
        }
    }

    [HarmonyPatch(typeof(ChunkManager), "ForceActivateAll")]
    class MPFixGhostProjectiles_ChunkManager_ForceActivateAll
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPFixGhostProjectiles.TranspileForceActivateAll(codes);
        }
    }
}
