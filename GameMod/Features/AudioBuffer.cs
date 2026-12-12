using System;
using Overload;
using UnityEngine;

namespace GameMod
{
    public static class AudioBuffer
    {
        private const string SizeKey = "pyro_audio_buffer_size";
        private const int DefaultSize = 1024;
        private static readonly int[] Sizes = { 64, 128, 256, 512, 1024 };

        public static int Size = DefaultSize;

        public static void ApplyStoredSize()
        {
            if (GameplayManager.IsDedicatedServer())
                return;
            Size = PlayerPrefs.GetInt(SizeKey, DefaultSize);
            if (AudioSettings.GetConfiguration().dspBufferSize != Size)
                ResetAudioDevice();
        }

        public static void CycleSize(int direction)
        {
            SetSize(Sizes[(Array.IndexOf(Sizes, Size) + direction + Sizes.Length) % Sizes.Length]);
        }

        public static bool SetSize(int size)
        {
            Size = size;
            PlayerPrefs.SetInt(SizeKey, Size);
            PlayerPrefs.Save();
            return ResetAudioDevice();
        }

        public static string SizeName()
        {
            return Size == DefaultSize ? Size + " (DEFAULT)" : Size.ToString();
        }

        public static bool ResetAudioDevice()
        {
            AudioConfiguration config = AudioSettings.GetConfiguration();
            config.dspBufferSize = Size;
            bool accepted = AudioSettings.Reset(config);

            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            Debug.Log(string.Format("[AudioBuffer] asked for {0} samples, {1}: now {2} x {3} @ {4} Hz",
                config.dspBufferSize, accepted ? "accepted" : "refused", bufferLength, bufferCount, AudioSettings.outputSampleRate));

            if (GameManager.m_audio == null)
                return accepted;
            GameManager.m_audio.SFXVolume = MenuManager.opt_volume_sfx;
            GameManager.m_audio.MusicVolume = MenuManager.opt_volume_music;
            GameManager.m_audio.VoiceVolume = MenuManager.opt_volume_voice;
            GameManager.m_audio.AmbientVolume = MenuManager.opt_volume_ambient;
            if (MPAudioTaunts.AClient.initialized)
                MPAudioTaunts.AClient.Reload();
            MPInstareap.ReloadSoundEffects();
            return accepted;
        }
    }
}
