using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameMod
{
    public class LinuxMicrophone
    {
        private const int SampleFloat32 = 5;
        private const int StreamRecord = 2;
        private const int ContextReady = 4;
        private const int ContextFailed = 5;
        private const int OperationRunning = 0;
        private const int DescriptionOffset = 16;

        public int Rate { get; private set; }
        public string Error { get; private set; }

        private IntPtr stream;
        private Thread reader;
        private volatile bool reading;
        private float[] ring;
        private int written;
        private int taken;
        private readonly object ringLock = new object();

        private static List<string> foundNames;
        private static List<string> foundDescriptions;
        private static SourceInfoCallback sourceInfoCallback;

        public static bool Devices(out string[] names, out string[] descriptions)
        {
            names = descriptions = null;
            IntPtr loop = pa_mainloop_new();
            IntPtr context = pa_context_new(pa_mainloop_get_api(loop), "olmod latency test");
            try
            {
                if (pa_context_connect(context, null, 0, IntPtr.Zero) < 0)
                    return false;
                int result;
                for (int state = pa_context_get_state(context); state != ContextReady; state = pa_context_get_state(context))
                    if (state >= ContextFailed || pa_mainloop_iterate(loop, 1, out result) < 0)
                        return false;

                foundNames = new List<string>();
                foundDescriptions = new List<string>();
                sourceInfoCallback = OnSourceInfo;
                IntPtr operation = pa_context_get_source_info_list(context, sourceInfoCallback, IntPtr.Zero);
                while (pa_operation_get_state(operation) == OperationRunning)
                    if (pa_mainloop_iterate(loop, 1, out result) < 0)
                        break;
                pa_operation_unref(operation);
                names = foundNames.ToArray();
                descriptions = foundDescriptions.ToArray();
                return true;
            }
            finally
            {
                pa_context_disconnect(context);
                pa_context_unref(context);
                pa_mainloop_free(loop);
            }
        }

        private static void OnSourceInfo(IntPtr context, IntPtr info, int end, IntPtr user)
        {
            if (end != 0 || info == IntPtr.Zero)
                return;
            foundNames.Add(Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(info, 0)));
            foundDescriptions.Add(Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(info, DescriptionOffset)));
        }

        public bool Start(string device, int rate)
        {
            Rate = rate;
            var spec = new SampleSpec { format = SampleFloat32, rate = (uint)rate, channels = 1 };
            uint bytes10ms = (uint)(rate / 100 * 4);
            var attributes = new BufferAttributes { maxlength = uint.MaxValue, tlength = uint.MaxValue, prebuf = uint.MaxValue, minreq = uint.MaxValue, fragsize = bytes10ms };
            int error;
            stream = pa_simple_new(null, "Overload", StreamRecord, device, "latency test", ref spec, IntPtr.Zero, ref attributes, out error);
            if (stream == IntPtr.Zero)
            {
                Error = "pa_simple_new error " + error;
                return false;
            }
            ring = new float[rate * 4];
            written = taken = 0;
            reading = true;
            reader = new Thread(ReadLoop) { IsBackground = true, Name = "LatencyTestMicrophone" };
            reader.Start();
            return true;
        }

        private void ReadLoop()
        {
            var block = new float[Rate / 100];
            while (reading)
            {
                int error;
                if (pa_simple_read(stream, block, (UIntPtr)(block.Length * 4), out error) < 0)
                {
                    Error = "pa_simple_read error " + error;
                    return;
                }
                lock (ringLock)
                {
                    for (int i = 0; i < block.Length; i++)
                        ring[(written + i) % ring.Length] = block[i];
                    written += block.Length;
                }
            }
        }

        public int Read(float[] into, int offset)
        {
            lock (ringLock)
            {
                taken = Math.Max(taken, written - ring.Length);
                int count = Math.Min(written - taken, into.Length - offset);
                for (int i = 0; i < count; i++)
                    into[offset + i] = ring[(taken + i) % ring.Length];
                taken += count;
                return count;
            }
        }

        public void Stop()
        {
            reading = false;
            if (reader != null)
                reader.Join(500);
            reader = null;
            if (stream != IntPtr.Zero)
                pa_simple_free(stream);
            stream = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SampleSpec
        {
            public int format;
            public uint rate;
            public byte channels;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BufferAttributes
        {
            public uint maxlength;
            public uint tlength;
            public uint prebuf;
            public uint minreq;
            public uint fragsize;
        }

        private delegate void SourceInfoCallback(IntPtr context, IntPtr info, int end, IntPtr user);

        [DllImport("libpulse-simple.so.0")]
        private static extern IntPtr pa_simple_new(string server, string name, int direction, string device, string streamName, ref SampleSpec spec, IntPtr channelMap, ref BufferAttributes attributes, out int error);
        [DllImport("libpulse-simple.so.0")]
        private static extern int pa_simple_read(IntPtr stream, float[] data, UIntPtr bytes, out int error);
        [DllImport("libpulse-simple.so.0")]
        private static extern void pa_simple_free(IntPtr stream);
        [DllImport("libpulse.so.0")]
        private static extern IntPtr pa_mainloop_new();
        [DllImport("libpulse.so.0")]
        private static extern IntPtr pa_mainloop_get_api(IntPtr loop);
        [DllImport("libpulse.so.0")]
        private static extern int pa_mainloop_iterate(IntPtr loop, int block, out int result);
        [DllImport("libpulse.so.0")]
        private static extern void pa_mainloop_free(IntPtr loop);
        [DllImport("libpulse.so.0")]
        private static extern IntPtr pa_context_new(IntPtr api, string name);
        [DllImport("libpulse.so.0")]
        private static extern int pa_context_connect(IntPtr context, string server, int flags, IntPtr spawnApi);
        [DllImport("libpulse.so.0")]
        private static extern int pa_context_get_state(IntPtr context);
        [DllImport("libpulse.so.0")]
        private static extern void pa_context_disconnect(IntPtr context);
        [DllImport("libpulse.so.0")]
        private static extern void pa_context_unref(IntPtr context);
        [DllImport("libpulse.so.0")]
        private static extern IntPtr pa_context_get_source_info_list(IntPtr context, SourceInfoCallback callback, IntPtr user);
        [DllImport("libpulse.so.0")]
        private static extern int pa_operation_get_state(IntPtr operation);
        [DllImport("libpulse.so.0")]
        private static extern void pa_operation_unref(IntPtr operation);
    }
}
