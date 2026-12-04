using GameMod.Replay;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(CameraShakeManager), "PlayCameraShake")]
    class Playback_PlayCameraShake
    {
        static bool Prefix()
        {
            return Playback.PlayCameraShakePrefix();
        }
    }
}
