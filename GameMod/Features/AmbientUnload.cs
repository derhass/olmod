using HarmonyLib;
using UnityEngine;

namespace GameMod
{
    // Fix reloading custom ambient sounds by unloading them after the level ends
    static class AmbientAudio
    {
        internal static void UnloadAmbientClips(UnityAudio __instance) {
            foreach (AudioSource src in __instance.m_ambient_sources)
                src.clip.UnloadAudioData();
        }
    }
}
