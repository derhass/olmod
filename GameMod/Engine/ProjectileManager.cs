using System.Collections.Generic;
using GameMod.Overrides;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(ProjectileManager), "FireProjectile")]
    class ProjectileManager_FireProjectile_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(ProjPrefab type, Vector3 pos, Quaternion rot, GameObject owner, float strength, ProjTeam proj_team, WeaponUnlock upgrade_lvl, bool save_pos, int slot, int force_id, ref ParticleElement __result)
        {
            __result = ProjectileManagerOverride.FireProjectile(type, pos, rot, owner, strength, proj_team, upgrade_lvl, save_pos, slot, force_id);
            return false;
        }
    }

    [HarmonyPatch(typeof(ProjectileManager), "ExplodePlayerDetonators")]
    class MPSniperPacketsExplodePlayerDetonators
    {
        static bool Prefix(Player p)
        {
            return MPSniperPackets.BeforeExplodePlayerDetonators(p);
        }
    }

    [HarmonyPatch(typeof(ProjectileManager), "ReadProjPresetData")]
    class ReadProjPresetDataPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PresetData.TranspileReadProjPresetData(instructions);
        }
    }
}
