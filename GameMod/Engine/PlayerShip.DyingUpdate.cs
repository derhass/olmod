using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        static readonly Action<PlayerShip> endDyingCamera = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "EndDyingCamera");
        static readonly Action<PlayerShip> explodeCockpit = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "ExplodeCockpit");

        public static void DyingUpdate(PlayerShip ps)
        {
            ps.m_dying_timer = (float)ps.m_dying_timer - RUtility.FRAMETIME_GAME;
            ps.m_dying_explode_timer -= RUtility.FRAMETIME_GAME;
            if (ps.m_dying_explode_timer <= 0f)
            {
                Vector3 onUnitSphere = UnityEngine.Random.onUnitSphere;
                onUnitSphere *= UnityEngine.Random.Range(0.7f, 1.1f);
                onUnitSphere = ps.c_transform.localPosition + onUnitSphere;
                ps.m_dying_explode_timer = UnityEngine.Random.Range(0.05f, 0.06f) * (1f + (float)ps.m_dying_timer * 0.3f);
                switch (UnityEngine.Random.Range(0, 3))
                {
                    case 0:
                        ExplosionManager.CreateSimpleExplosion(onUnitSphere);
                        break;
                    case 1:
                        if (ps.isLocalPlayer)
                        {
                            MPDeathExplosion.CreateExitMovingExplosion(onUnitSphere);
                            break;
                        }
                        switch (UnityEngine.Random.Range(0, 3))
                        {
                            case 1:
                                MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_sparks1, ps.c_transform, UnityEngine.Random.Range(10, 15), false);
                                break;
                            case 2:
                                MPDeathExplosion.StartAndEmitParticleInstant(ParticleManager.psm[0], 64, onUnitSphere, Quaternion.identity, UnityEngine.Random.Range(2, 4));
                                break;
                        }
                        MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_sparks1, ps.c_transform, UnityEngine.Random.Range(15, 25), false);
                        break;
                    case 2:
                        MPDeathExplosion.CreateMinorExplosion(onUnitSphere);
                        break;
                }
                if (!NetworkManager.IsMultiplayerSceneLoaded() && RUtility.RandomBool(0.5f))
                {
                    ps.MaybeDislodgePiece(onUnitSphere);
                }
                switch (UnityEngine.Random.Range(0, 3))
                {
                    case 0:
                        GameManager.m_audio.PlayCuePos(256, ps.c_transform.position, UnityEngine.Random.Range(0.3f, 0.6f), UnityEngine.Random.Range(0f, 0.3f));
                        break;
                    case 1:
                        GameManager.m_audio.PlayCuePos(255, ps.c_transform.position, UnityEngine.Random.Range(0.3f, 0.6f), UnityEngine.Random.Range(0f, 0.3f));
                        break;
                    case 2:
                        GameManager.m_audio.PlayCuePos(254, ps.c_transform.position, UnityEngine.Random.Range(0.3f, 0.5f), UnityEngine.Random.Range(0f, 0.2f));
                        break;
                }
                if (ps.isLocalPlayer)
                {
                    GameManager.m_player_ship.c_viewer.SetDamageBlurMin(UnityEngine.Random.Range(0.2f, 0.8f));
                    GameManager.m_shake_manager.PlayCameraShake(CameraShakeType.PLAYER_DAMAGE, UnityEngine.Random.Range(0.05f, 0.4f), UnityEngine.Random.Range(0.1f, 0.4f));
                }
            }
            if ((float)ps.m_dying_timer <= 0f)
            {
                ps.c_level_collider.enabled = false;
                ps.c_mesh_collider.enabled = false;
                ps.c_player.m_lerp_death_pos = ps.transform.position;
                endDyingCamera(ps);
                ps.m_dead = true;
                if (GameplayManager.IsMultiplayer)
                {
                    ps.m_dead_timer = NetworkMatch.m_respawn_time_seconds;
                    MPTeams.MaybeUpdateDeadTimer(ps);
                }
                else
                {
                    ps.m_dead_timer = ((!ps.m_player_died_due_to_timer) ? UnityEngine.Random.Range(1.6f, 1.8f) : 3f);
                }
                if (NetworkManager.IsMultiplayerSceneLoaded())
                {
                    ps.SpewItemsOnDeath();
                }
                else
                {
                    explodeCockpit(ps);
                }
                ps.c_cockpit.SetActive(false);
                if (ps.isLocalPlayer)
                {
                    GameManager.m_shake_manager.PlayCameraShake(CameraShakeType.EXPLODE_MEDIUM, 2f, 0.5f);
                }
                GameManager.m_audio.PlayCuePos(256, ps.c_transform.position, 1f, UnityEngine.Random.Range(-0.2f, -0.1f));
                GameManager.m_audio.PlayCuePos(255, ps.c_transform.position, 1f, UnityEngine.Random.Range(-0.3f, -0.2f));
                if (!ps.m_player_died_due_to_timer)
                {
                    ExplosionManager.CreateRandomExplosionCore(ps.c_transform);
                    MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_streaks_large, ps.c_transform, UnityEngine.Random.Range(25, 30), false);
                    MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_trails_spark1, ps.c_transform, UnityEngine.Random.Range(4, 6), false);
                    MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_trails_fire_large3, ps.c_transform, UnityEngine.Random.Range(4, 6), false);
                    MPDeathExplosion.CreateExpElementFromResourcesAndEmit(FXExpElement.exp_trails_turbulent1, ps.c_transform, UnityEngine.Random.Range(6, 8), false);
                    if (ps.isLocalPlayer)
                    {
                        GameManager.m_player_ship.c_viewer.SetBlurMin(1.5f);
                        GameManager.m_player_ship.c_viewer.SetDamageBlurMin(2.5f);
                        GameManager.m_player_ship.c_viewer.SetOverbrightenMin(0.2f);
                    }
                }
            }
            if (ps.isLocalPlayer)
            {
                GameManager.m_shake_manager.PlayCameraShake(CameraShakeType.EXPLODE_SMALL, UnityEngine.Random.Range(0.2f, 1f) * (6f - (float)ps.m_dying_timer), 0.1f);
            }
        }
    }
}
