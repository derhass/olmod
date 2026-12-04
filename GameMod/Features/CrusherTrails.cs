using Overload;

namespace GameMod {
    static class CrusherTrails {

        internal static void ModifyCrusherTrail(Projectile proj) {
            if (!GameplayManager.IsMultiplayer) {
                proj.m_trail_renderer = FXTrailRenderer.trail_renderer_crusher + Projectile.CrusherNextTrailIndex;
                Projectile.CrusherNextTrailIndex = (Projectile.CrusherNextTrailIndex + 1) % 3;
            }
        }
    }
}
