using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.Overrides;
using GameMod.Replay;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    // OnCollisionEnter, not ProcessCollision: only the Collision carries the contact point, and a
    // bouncing reflex has already moved off the wall by the time its transform is read
    [HarmonyPatch(typeof(Projectile), "OnCollisionEnter")]
    class Projectile_OnCollisionEnter
    {
        static void Prefix(Projectile __instance, Collision collision)
        {
            if (collision != null && collision.gameObject != null && collision.contacts != null && collision.contacts.Length > 0)
                ImpactMarks.OnProjectileHit(__instance, collision.gameObject, collision.contacts[0].point, collision.contacts[0].normal);
        }
    }

    [HarmonyPatch(typeof(Projectile), "ProcessCollision")]
    class MPDestructibleMissiles_Projectile_ProcessCollision
    {
        static bool Prefix(Projectile __instance, GameObject collider)
        {
            return MPDestructibleMissiles.OnProjectileProcessCollision(__instance, collider);
        }
    }

    [HarmonyPatch(typeof(Projectile), "ProcessCollision")]
    class MPLavaTrackProcessCollision
    {
        static void Prefix(GameObject ___m_owner, GameObject collider, ProjPrefab ___m_type)
        {
            MPLavaTrack.BeforeProcessCollision(___m_owner, collider, ___m_type);
        }

        static void Postfix()
        {
            MPLavaTrack.AfterProcessCollision();
        }
    }

    [HarmonyPatch(typeof(Projectile), "InitLifetime")]
    class MPProjInitLifetime
    {
        private static bool Prefix(ref float __result, Projectile ___m_proj_info, int ___m_projectile_id)
        {
            return MPProjInit.OnInitLifetime(ref __result, ___m_proj_info, ___m_projectile_id);
        }
    }

    [HarmonyPatch(typeof(Projectile), "InitSpeed")]
    class MPProjInitSpeed
    {
        private static bool Prefix(ref float __result, Projectile ___m_proj_info, int ___m_projectile_id)
        {
            return MPProjInit.OnInitSpeed(ref __result, ___m_proj_info, ___m_projectile_id);
        }
    }

    [HarmonyPatch(typeof(Projectile), "OnTriggerEnter")]
    internal class MPWeaponBehavior_Projectile_OnTriggerEnter
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPThunderboltPassthrough.TranspileOnTriggerEnter(codes);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Explode")]
    class CreeperSyncExplode
    {
        static bool Prefix(ProjPrefab ___m_type, Projectile __instance, bool damaged_something)
        {
            return MPCreeperSync.BeforeExplode(___m_type, __instance, damaged_something);
        }
    }

    // Collide thunderbolt with monsterball, Thunderbolt pushes ball farther if charged
    // Also record who last touched the ballExtra
    [HarmonyPatch(typeof(Projectile), "OnTriggerEnter")]
    class MonsterballCollideThunderbolt
    {
        private static bool Prefix(Projectile __instance, Collider other, float ___m_strength)
        {
            return MonsterballAddon.BeforeProjectileOnTriggerEnter(__instance, other, ___m_strength);
        }
    }

    [HarmonyPatch(typeof(Projectile), "OnTriggerEnter")]
    class MPDestructibleMissiles_Projectile_OnTriggerEnter
    {
        static bool Prefix(Projectile __instance, Collider other)
        {
            return MPDestructibleMissiles.OnProjectileTriggerEnter(__instance, other);
        }
    }

    // if team-coloured creepers are on and friendly fire isn't, causes the player's creepers to blink periodically
    [HarmonyPatch(typeof(Projectile), "FixedUpdateDynamic")]
    static class MPTeams_Projectile_FixedUpdateDynamic
    {
        static void Postfix(Projectile __instance)
        {
            MPTeams.AfterProjectileFixedUpdateDynamic(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "UpdateDynamic")]
    class MatchModeRace_Projectile_UpdateDynamic
    {
        static void Prefix(Projectile __instance, Collider ___m_collider_to_ignore, float ___m_lifetime)
        {
            Race.BeforeProjectileUpdateDynamic(__instance, ___m_collider_to_ignore, ___m_lifetime);
        }
    }

    [HarmonyPatch(typeof(Projectile), "UpdateDynamic")]
    class MPHomingNonFixed
    {
        static void Prefix(Projectile __instance, ref Transform ___m_cur_target, ref float ___m_homing_cur_strength, ref float ___m_target_timer, ref Robot ___m_cur_target_robot, ref Player ___m_cur_target_player)
        {
            MPHoming.OnUpdateDynamic(__instance, ref ___m_cur_target, ref ___m_homing_cur_strength, ref ___m_target_timer, ref ___m_cur_target_robot, ref ___m_cur_target_player);
        }
    }

    // Static creeper drops
    [HarmonyPatch(typeof(Projectile), "Fire")]
    class MatchModeRace_Projectile_Fire
    {
        static void Prefix(Projectile __instance, ref Quaternion rot)
        {
            Race.BeforeProjectileFire(__instance, ref rot);
        }

        static void Postfix(ref Projectile __instance, ref float ___m_lifetime, ref float ___m_init_speed, ref int ___m_bounce_max_count, Collider ___m_collider_to_ignore)
        {
            Race.AfterProjectileFire(ref __instance, ref ___m_lifetime, ref ___m_init_speed, ref ___m_bounce_max_count, ___m_collider_to_ignore);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Fire")]
    class MPDestructibleMissiles_Projectile_Fire
    {
        static void Postfix(Projectile __instance)
        {
            MPDestructibleMissiles.OnProjectileFire(__instance);
        }
    }

    // Team-colored creepers in team games
    [HarmonyPatch(typeof(Projectile), "Fire")]
    class MPTeams_Projectile_Fire
    {
        static void Postfix(Projectile __instance)
        {
            MPTeams.AfterProjectileFire(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "MoveTowardsTarget")]
    internal class MPDirectionalWarning_Projectile_MoveTowardsTarget
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPDirectionalWarning.TranspileStoreCreeperTransform(codes);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Fire")]
    class Recorder_Projectile_Fire
    {
        static void Postfix(Projectile __instance, GameObject owner, ProjTeam team,
                                WeaponUnlock upgrade_lvl, Vector3 pos, Quaternion rot)
        {
            Recorder.ProjectileFirePostfix(__instance, owner, team, upgrade_lvl, pos, rot);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Explode")]
    class Recorder_Projectile_Explode
    {
        static void Prefix(Projectile __instance)
        {
            Recorder.ProjectileExplodePrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "DieNoExplode")]
    class Recorder_Projectile_DieNoExplode
    {
        static void Prefix(Projectile __instance)
        {
            Recorder.ProjectileDieNoExplodePrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "KillInstant")]
    class Recorder_Projectile_KillInstant
    {
        static void Prefix(Projectile __instance)
        {
            Recorder.ProjectileKillInstantPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Fire")]
    class Shots_Projectile_Fire
    {
        static void Postfix(Projectile __instance)
        {
            Shots.ProjectileFirePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Projectile), "IsOwnedByPlayer")]
    class Shots_IsOwnedByPlayer
    {
        static bool Prefix(ref bool __result)
        {
            return Shots.IsOwnedByPlayerPrefix(ref __result);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Fire")]
    class Projectile_Fire_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Projectile __instance, Vector3 pos, Quaternion rot, GameObject owner, ProjTeam team, float strength, WeaponUnlock upgrade_lvl, bool save_pos, int slot, ref ParticleElement __result)
        {
            __result = ProjectileOverride.Fire(__instance, pos, rot, owner, team, strength, upgrade_lvl, save_pos, slot);
            return false;
        }
    }

    [HarmonyPatch(typeof(Projectile), "FixedUpdateDynamic")]
    class Projectile_FixedUpdateDynamic_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Projectile __instance)
        {
            ProjectileOverride.FixedUpdateDynamic(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Projectile), "SteerTowardsTarget")]
    class Projectile_SteerTowardsTarget_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Projectile __instance)
        {
            ProjectileOverride.SteerTowardsTarget(__instance);
            return false;
        }
    }
}
