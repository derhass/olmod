using GameMod.Perf;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine;
using mod_moreaudio;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(UnityAudio), "KillAllSounds")]
    class AmbientUnload
    {
        static void Postfix(UnityAudio __instance)
        {
            AmbientAudio.UnloadAmbientClips(__instance);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "LoadSoundEffects")]
    class FastLoadNoSound
    {
        private static bool Prepare()
        {
            return FastLoad.IsNoSoundEnabled();
        }

        private static bool Prefix(ref IEnumerable<float> __result, AudioClip[] ___m_sound_effects, float[] ___m_sound_effects_volume,
            float[] ___m_sound_effects_pitch_amt, float[] ___m_sound_effects_cooldown, UnityAudio __instance)
        {
            return FastLoad.StubSoundEffects(ref __result, ___m_sound_effects, ___m_sound_effects_volume,
                ___m_sound_effects_pitch_amt, ___m_sound_effects_cooldown, __instance);
        }
    }

    [HarmonyPatch]
    class MoreAudioIterator
    {
        static MethodBase TargetMethod()
        {
            return MoreAudio.FindLoadSoundEffectsIterator();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); }
    }

    [HarmonyPatch(typeof(UnityAudio), "InitializeForNewLevel")]
    class MoreAudio2 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "AdjustSFXPitch")]
    class MoreAudio3 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "UpdateAudio")]
    class MoreAudio4 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "PauseAllSounds")]
    class MoreAudio5 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "RestartSoundsFromLoadGame")]
    class MoreAudio6 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "Serialize")]
    class MoreAudio7 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "Deserialize")]
    class MoreAudio8 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), MethodType.Constructor)]
    class MoreAudio9 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "FindNextOpenAudioSlot")]
    class MoreAudio10 { static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs) { return MoreAudio.ChangeMaxSources(cs); } }

    [HarmonyPatch(typeof(UnityAudio), "PlayCurrentTrack")]
    class MusicCustom
    {
        private static void Postfix(string ___m_current_track, AudioSource ___m_music_source, float ___m_volume_music)
        {
            global::GameMod.MusicCustom.LoadCustomTrack(___m_current_track, ___m_music_source, ___m_volume_music);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "CreateAudioSourceAndObject")]
    internal class MPSoundOcclusion_UnityAudio_CreateAudioSourceAndObject
    {
        static void Postfix(ref GameObject[] ___m_a_object, int i)
        {
            MPSoundOcclusion.CaptureAudioSlot(ref ___m_a_object, i);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "PlaySound")]
    internal class MPSoundOcclusion_UnityAudio_PlaySound
    {
        static void Postfix(int __result, Vector3 pos3d)
        {
            MPSoundOcclusion.ApplyOcclusion(__result, pos3d);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "PlayMusic")]
    class MenuMusic_UnityAudio_PlayMusic
    {
        static void Prefix(ref string track, ref float volume, ref bool loop, ref bool force)
        {
            MenuMusic.OnPlayMusic(ref track, ref volume, ref loop, ref force);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "FadeMusic")]
    class MenuMusic_UnityAudio_FadeMusic
    {
        static bool Prefix()
        {
            return MenuMusic.AllowFadeMusic();
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "UpdateAudio")]
    class MenuMusic_UnityAudio_UpdateAudio
    {
        static void Postfix(AudioSource ___m_music_source, float ___m_volume_music)
        {
            MenuMusic.OnUpdateAudio(___m_music_source, ___m_volume_music);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "FindNextOpenAudioSlot")]
    class ServerCleanup_NoOpenAudioSlot {
        static bool Prefix(ref int __result) {
            return ServerCleanup.SuppressAudioSlot(ref __result);
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "PlayMusic")]
    class ServerCleanup_NoPlayMusic {
        static bool Prefix() {
            return ServerCleanup.SuppressPlayMusic();
        }
    }

    [HarmonyPatch(typeof(UnityAudio), "PlaySound")]
    class UnityAudio_PlaySound
    {
        static bool Prefix(UnityAudio __instance, int effect, Vector3 pos3d, float vol, UnityAudio.SoundType st, bool loop, ref int __result)
        {
            if (AudioBudget.AllowPlay(__instance, effect, pos3d, vol, st, loop))
                return true;
            __result = -1;
            return false;
        }

        static void Postfix(int effect, int __result)
        {
            AudioBudget.OnPlayed(effect, __result);
        }
    }
}
