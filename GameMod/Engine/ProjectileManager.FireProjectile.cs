using System;
using System.Collections.Generic;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class ProjectileManagerOverride
    {
        static readonly Func<List<Projectile>> getDetonators = EngineAccess.StaticGetter<List<Projectile>>(typeof(ProjectileManager), "m_detonators");
        static readonly Func<List<Projectile>> getRobotDetonators = EngineAccess.StaticGetter<List<Projectile>>(typeof(ProjectileManager), "m_robot_detonators");

        public static ParticleElement FireProjectile(ProjPrefab type, Vector3 pos, Quaternion rot, GameObject owner, float strength, ProjTeam proj_team, WeaponUnlock upgrade_lvl, bool save_pos, int slot, int force_id)
        {
            ProjElement projElement = ProjectileManager.CreateProj(type);
            Projectile c_proj = projElement.c_proj;
            if ((bool)c_proj)
            {
                c_proj.Initialize(type, projElement);
                c_proj.m_create_time = Time.time;
                ParticleElement result = c_proj.Fire(pos, rot, owner, proj_team, strength, upgrade_lvl, save_pos, slot);
                MPClientExtrapolation.LerpProjectile(c_proj);
                if (proj_team == ProjTeam.PLAYER)
                {
                    if (type != ProjPrefab.proj_flare && type != ProjPrefab.proj_flare_sticky)
                    {
                        GameManager.m_local_player.m_player_projectile_fired = true;
                        if (GameManager.m_local_player.m_awaken_timestamp == 0f)
                        {
                            GameManager.m_local_player.m_awaken_timestamp = (float)GameplayManager.m_game_time + 0.25f;
                        }
                    }
                    if (!ProjectileManager.m_player_weapons.Contains(c_proj))
                    {
                        ProjectileManager.m_player_weapons.Add(c_proj);
                    }
                }
                if (owner != null && GameplayManager.IsMultiplayer)
                {
                    Player component = owner.GetComponent<Player>();
                    if ((bool)component && component.isLocalPlayer)
                    {
                        c_proj.m_projectile_id = -1;
                    }
                    if (force_id != -1)
                    {
                        c_proj.m_projectile_id = force_id;
                    }
                    if ((bool)component && GameplayManager.IsMultiplayer && Server.IsActive() && (Server.ProjectileTypeHasLaunchDataSynced(type) || type == ProjPrefab.missile_devastator_mini || type == ProjPrefab.missile_smart_mini))
                    {
                        MPEnhancedFirePacket.SendEnhancedProjectileFiredToClients(component, type, pos, rot, upgrade_lvl, save_pos, c_proj.m_projectile_id, strength);
                    }
                }
                if (type == ProjPrefab.missile_devastator)
                {
                    if (proj_team == ProjTeam.PLAYER || proj_team == ProjTeam.MP)
                    {
                        if (!getDetonators().Contains(c_proj))
                        {
                            getDetonators().Add(c_proj);
                        }
                    }
                    else if (!getRobotDetonators().Contains(c_proj))
                    {
                        getRobotDetonators().Add(c_proj);
                    }
                }
                return result;
            }
            Debug.LogError("Tried to fire a projectile with no Projectile script attached to it");
            return null;
        }
    }
}
