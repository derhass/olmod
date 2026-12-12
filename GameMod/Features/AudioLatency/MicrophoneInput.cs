using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameMod
{
    public static class MicrophoneInput
    {
        private const int WantedRate = 48000;

        public static string[] Devices { get; private set; }
        public static int Rate { get; private set; }
        public static string Backend { get; private set; }

        private static string[] pulseNames;
        private static WindowsMicrophone windows;
        private static LinuxMicrophone pulse;
        private static AudioClip clip;
        private static string unityDevice;
        private static int readPosition;

        private static bool OnWindows
        {
            get { return Application.platform == RuntimePlatform.WindowsPlayer; }
        }

        private static bool OnLinux
        {
            get { return Application.platform == RuntimePlatform.LinuxPlayer; }
        }

        static MicrophoneInput()
        {
            Devices = new[] { "SYSTEM DEFAULT" };
        }

        public static void Refresh()
        {
            var names = new List<string> { "SYSTEM DEFAULT" };
            pulseNames = null;
            string[] descriptions;
            if (OnWindows)
                names.AddRange(WindowsMicrophone.Devices());
            else if (OnLinux && PulseDevices(out pulseNames, out descriptions))
                names.AddRange(descriptions);
            else
                names.AddRange(Microphone.devices);
            Devices = names.ToArray();
        }

        private static bool PulseDevices(out string[] names, out string[] descriptions)
        {
            try
            {
                return LinuxMicrophone.Devices(out names, out descriptions);
            }
            catch (DllNotFoundException)
            {
                names = descriptions = null;
                return false;
            }
        }

        public static bool Start(int index)
        {
            Stop();
            string name = index == 0 ? null : Devices[index];
            Backend = "Unity";
            if (OnWindows)
            {
                windows = new WindowsMicrophone();
                if (windows.Start(index == 0 ? WindowsMicrophone.DefaultDevice : index - 1, WantedRate))
                {
                    Rate = windows.Rate;
                    Backend = windows.IsFloat ? "waveIn float" : "waveIn 16 bit";
                    return true;
                }
                Backend = "Unity after " + windows.Error;
                windows = null;
                name = UnityDeviceStartingWith(name);
            }
            else if (pulseNames != null)
            {
                pulse = new LinuxMicrophone();
                if (pulse.Start(index == 0 ? null : pulseNames[index - 1], WantedRate))
                {
                    Rate = pulse.Rate;
                    Backend = "PulseAudio float";
                    return true;
                }
                Backend = "Unity after " + pulse.Error;
                pulse = null;
                name = null;
            }

            int minRate = 0, maxRate = 0;
            if (name != null)
                Microphone.GetDeviceCaps(name, out minRate, out maxRate);
            clip = Microphone.Start(name, true, 4, maxRate == 0 ? WantedRate : Mathf.Clamp(WantedRate, minRate, maxRate));
            if (clip == null)
                return false;
            unityDevice = name;
            readPosition = 0;
            Rate = clip.frequency;
            Backend += string.Format(", caps {0}-{1} Hz, {2} channels", minRate, maxRate, clip.channels);
            return true;
        }

        private static string UnityDeviceStartingWith(string name)
        {
            if (name == null)
                return null;
            foreach (string device in Microphone.devices)
                if (device.StartsWith(name, StringComparison.Ordinal))
                    return device;
            return null;
        }

        public static int Read(float[] into, int offset)
        {
            if (windows != null)
                return windows.Read(into, offset);
            if (pulse != null)
                return pulse.Read(into, offset);
            if (clip == null)
                return 0;

            int position = Microphone.GetPosition(unityDevice);
            int clipLength = clip.samples;
            int count = (position - readPosition + clipLength) % clipLength;
            if (count == 0 || offset + count > into.Length)
                return 0;
            int channels = clip.channels;
            var block = new float[count * channels];
            int beforeWrap = Math.Min(count, clipLength - readPosition);
            var part = new float[beforeWrap * channels];
            clip.GetData(part, readPosition);
            Array.Copy(part, block, part.Length);
            if (beforeWrap < count)
            {
                part = new float[(count - beforeWrap) * channels];
                clip.GetData(part, 0);
                Array.Copy(part, 0, block, beforeWrap * channels, part.Length);
            }
            for (int i = 0; i < count; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                    sum += block[i * channels + c];
                into[offset + i] = sum / channels;
            }
            readPosition = position;
            return count;
        }

        public static void Stop()
        {
            if (windows != null)
                windows.Stop();
            windows = null;
            if (pulse != null)
                pulse.Stop();
            pulse = null;
            if (clip != null)
                Microphone.End(unityDevice);
            clip = null;
        }
    }
}
