using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class ProjectileOverride
    {
        public static void SteerTowardsTarget(Projectile proj)
        {
            Vector3 vec = getCurTarget(proj).localPosition - proj.c_transform.localPosition;
            Vector3 forward = RUtility.Vec3Normalized(vec);
            Quaternion to = Quaternion.LookRotation(forward, proj.c_transform.up);
            if (proj.m_type == ProjPrefab.proj_thunderbolt)
            {
                to = Quaternion.RotateTowards(proj.c_transform.localRotation, to, getHomingCurStrength(proj) * RUtility.FIXED_FT_RATIO);
                proj.c_rigidbody.velocity = to * Vector3.forward * proj.c_rigidbody.velocity.magnitude;
                return;
            }
            if ((bool)getCurTargetPlayer(proj) && getCurTargetPlayer(proj).isLocalPlayer && proj.m_team == ProjTeam.ENEMY && proj.m_lockon_sound)
            {
                Projectile.PlayerLockOnMinDistanceSq = Mathf.Min(Projectile.PlayerLockOnMinDistanceSq, vec.sqrMagnitude);
                MPDirectionalWarning.homingPos = proj.c_transform;
                Projectile.PlayerLockOnCreeper = false;
            }
            proj.c_rigidbody.MoveRotation(Quaternion.RotateTowards(proj.c_transform.localRotation, to, MPHoming.MaxDegrees(proj, getHomingCurStrength(proj))));
            proj.c_rigidbody.velocity = proj.c_transform.forward * proj.c_rigidbody.velocity.magnitude;
        }
    }
}
