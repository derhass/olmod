using System;
using GameMod.Core;
using GameMod.Replay;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class ProjectileOverride
    {
        static readonly Func<Projectile, Vector3> getMoveDir = EngineAccess.Getter<Projectile, Vector3>("move_dir");
        static readonly Action<Projectile, Vector3> setMoveDir = EngineAccess.Setter<Projectile, Vector3>("move_dir");
        static readonly Func<Projectile, bool> getReorientNextFrame = EngineAccess.Getter<Projectile, bool>("m_reorient_next_frame");
        static readonly Action<Projectile, bool> setReorientNextFrame = EngineAccess.Setter<Projectile, bool>("m_reorient_next_frame");

        public static void FixedUpdateDynamic(Projectile proj)
        {
            float frametimeFixed = RUtility.FRAMETIME_FIXED;
            setTargetTimer(proj, getTargetTimer(proj) - frametimeFixed);
            if (!MPHoming.UseNonFixedHoming(proj))
            {
                if (proj.m_acceleration != 0f)
                {
                    Vector3 vector = proj.c_transform.forward * (proj.m_acceleration * RUtility.FRAMETIME_FIXED);
                    proj.c_rigidbody.velocity += vector;
                }
                if (proj.m_homing_strength > 0f)
                {
                    if (getCurTarget(proj) == null)
                    {
                        setHomingCurStrength(proj, 0f);
                        if (proj.m_homing_strength > 0f && getTargetTimer(proj) <= 0f)
                        {
                            proj.FindATarget();
                            setTargetTimer(proj, 0.05f);
                        }
                    }
                    else
                    {
                        setHomingCurStrength(proj, Mathf.Min(getHomingCurStrength(proj) + frametimeFixed * proj.m_homing_acquire_speed, proj.m_homing_strength));
                        if (proj.TargetAlive())
                        {
                            if (proj.m_homing_min_dot < -0.9f)
                            {
                                proj.MoveTowardsTarget();
                            }
                            else
                            {
                                proj.SteerTowardsTarget();
                            }
                            if (getTargetTimer(proj) <= 0f)
                            {
                                proj.FindATarget();
                                setTargetTimer(proj, 0.15f);
                            }
                        }
                        else
                        {
                            setCurTarget(proj, null);
                            setCurTargetRobot(proj, null);
                            setCurTargetPlayer(proj, null);
                            setHomingCurStrength(proj, 0f);
                        }
                    }
                }
            }
            if (proj.m_type == ProjPrefab.missile_hunter && isOwnedByPlayer(proj))
            {
                setNoTargetStrength(proj, Mathf.Min(1f, getNoTargetStrength(proj) + frametimeFixed * 10f));
                setNoTargetSpin(proj, getNoTargetSpin(proj) + frametimeFixed * 10f % ((float)Math.PI * 2f));
                if (!MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    Vector2 vector2 = RUtility.AngleToVector(getNoTargetSpin(proj));
                    float num = getNoTargetStrength(proj) * (0.1f + getHomingCurStrength(proj) * 150f * RUtility.FRAMETIME_FIXED);
                    Vector3 vector3 = proj.c_transform.right * (vector2.x * num) + proj.c_transform.up * (vector2.y * num);
                    proj.c_rigidbody.velocity += vector3;
                }
                proj.c_mesh_transform.Rotate(Vector3.forward, 6f, Space.Self);
            }
            else if (proj.m_type == ProjPrefab.proj_flare || proj.m_type == ProjPrefab.proj_flare_sticky)
            {
                if (!MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setMoveDir(proj, getMoveDir(proj) * 0.9f + UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(-1f, 1f));
                    proj.c_rigidbody.AddForce(getMoveDir(proj) * RUtility.FIXED_FT_INVERTED);
                }
            }
            else if (proj.m_type == ProjPrefab.missile_pod && !MultiplayerProjectiles.MultiplayerBehaviour())
            {
                setMoveDir(proj, UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(0.2f, 1f));
                proj.c_rigidbody.AddForce(getMoveDir(proj) * ((getUpgrade(proj) != WeaponUnlock.LEVEL_0) ? (90f * RUtility.FIXED_FT_INVERTED) : 50f));
            }
            if (getReorientNextFrame(proj) || (proj.m_track_direction && proj.c_rigidbody != null && proj.c_rigidbody.velocity != Vector3.zero))
            {
                setMoveDir(proj, RUtility.Vec3Normalized(proj.c_rigidbody.velocity));
                proj.c_transform.localRotation = Quaternion.LookRotation(getMoveDir(proj));
                setReorientNextFrame(proj, false);
            }
        }
    }
}
