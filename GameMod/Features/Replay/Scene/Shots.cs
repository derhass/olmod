using System.Collections.Generic;
using Overload;
using UnityEngine;

namespace GameMod.Replay
{
    public static class Shots
    {
        private struct InjectedShot
        {
            public Projectile projectile;
            public float bornAtClock;
        }

        private static readonly Dictionary<int, InjectedShot> liveShots = new Dictionary<int, InjectedShot>();
        private static readonly List<int> staleFireIds = new List<int>();
        private static readonly HashSet<Projectile> trackedProjectiles = new HashSet<Projectile>();

        private static int pendingFireId = -1;
        private static bool pendingShotByPlayer;

        private static GameObject fireOwner;

        private static float nextUntrackedSweepTime;

        public static void Begin()
        {
            liveShots.Clear();
            pendingFireId = -1;
            fireOwner = new GameObject("ReplayFireOwner");
            var body = fireOwner.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        public static void End()
        {
            ClearAll();
            if (fireOwner != null)
            {
                UnityEngine.Object.Destroy(fireOwner);
                fireOwner = null;
            }
        }

        public static void Inject(MatchEvent fire, ProjTeam team)
        {
            try
            {
                if (fireOwner != null)
                    fireOwner.transform.position = fire.pos;
                pendingFireId = fire.iC;
                pendingShotByPlayer = team != ProjTeam.ENEMY;
                ProjectileManager.FireProjectile((ProjPrefab)fire.iB, fire.pos, fire.rot, fireOwner,
                    0f, team, (WeaponUnlock)(int)fire.fA);
            }
            finally
            {
                pendingFireId = -1;
            }
        }

        public static void InjectBeam(MatchEvent shot)
        {
            MPInstareap.ShowBeam(shot.pos, shot.rot, shot.fA);
        }

        public static void Terminate(int fireId, bool exploded, Vector3 pos)
        {
            InjectedShot shot;
            if (!liveShots.TryGetValue(fireId, out shot))
                return;
            liveShots.Remove(fireId);
            var projectile = shot.projectile;

            if (projectile == null || !projectile.m_alive || projectile.m_projectile_id != fireId)
                return;

            if (pos != Vector3.zero && projectile.c_transform != null)
                projectile.c_transform.position = pos;
            if (exploded)
                projectile.Explode();
            else
                projectile.KillInstant();
        }

        public static void ClearAll()
        {
            ProjectileManager.DestroyAll();
            MPInstareap.ClearBeams();
            liveShots.Clear();
            pendingFireId = -1;
        }

        public static void Drive()
        {
            MPInstareap.UpdateBeams();
            if (Time.unscaledTime >= nextUntrackedSweepTime)
            {
                nextUntrackedSweepTime = Time.unscaledTime + 0.5f;
                KillUntracked();
            }
            if (liveShots.Count == 0)
                return;

            staleFireIds.Clear();
            float clock = Playback.Clock;
            foreach (var entry in liveShots)
            {
                var projectile = entry.Value.projectile;
                bool goneOrRecycled = projectile == null || !projectile.m_alive ||
                                      projectile.m_projectile_id != entry.Key;
                if (goneOrRecycled)
                {
                    staleFireIds.Add(entry.Key);
                    continue;
                }
                if ((clock - entry.Value.bornAtClock) > 10f)
                {
                    projectile.KillInstant();
                    staleFireIds.Add(entry.Key);
                }
            }
            for (int i = 0; i < staleFireIds.Count; i++)
                liveShots.Remove(staleFireIds[i]);
        }

        private static void KillUntracked()
        {
            var pools = ProjectileManager.proj_list;
            if (pools == null)
                return;
            trackedProjectiles.Clear();
            foreach (var entry in liveShots)
                if (entry.Value.projectile != null)
                    trackedProjectiles.Add(entry.Value.projectile);
            foreach (var pool in pools)
            {
                if (pool == null)
                    continue;
                for (int i = 0; i < pool.Count; i++)
                {
                    var projectile = pool[i] != null ? pool[i].c_proj : null;
                    if (projectile == null || !projectile.m_alive ||
                        trackedProjectiles.Contains(projectile) ||
                        Recorder.IsUnrecordedFireType(projectile.m_type))
                        continue;
                    projectile.KillInstant();
                }
            }
        }

        internal static void ProjectileFirePostfix(Projectile __instance)
        {
            if (!Playback.IsActive || pendingFireId < 0 || __instance == null)
                return;
            liveShots[pendingFireId] = new InjectedShot
            {
                projectile = __instance,
                bornAtClock = Playback.Clock
            };

            __instance.m_projectile_id = pendingFireId;

            __instance.m_homing_strength = 0f;
        }

        internal static bool IsOwnedByPlayerPrefix(ref bool __result)
        {
            if (!Playback.IsActive || pendingFireId < 0 || !pendingShotByPlayer)
                return true;
            __result = true;
            return false;
        }
    }

    public static class MultiplayerProjectiles
    {
        public static bool MultiplayerBehaviour()
        {
            return GameplayManager.IsMultiplayerActive || (Playback.Ready && !Playback.Replay.IsChallenge);
        }
    }
}
