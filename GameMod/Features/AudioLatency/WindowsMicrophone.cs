using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GameMod
{
    public class WindowsMicrophone
    {
        public const int DefaultDevice = -1;
        private const int BufferCount = 100;
        private const int WaveFormatPcm = 1;
        private const int WaveFormatFloat = 3;
        private const uint WaveMapper = 0xFFFFFFFF;
        private const int HeaderDone = 1;

        public int Rate { get; private set; }
        public bool IsFloat { get; private set; }
        public string Error { get; private set; }

        private IntPtr handle;
        private readonly IntPtr[] headers = new IntPtr[BufferCount];
        private readonly IntPtr[] buffers = new IntPtr[BufferCount];
        private int bufferBytes;
        private int nextBuffer;
        private static readonly int headerSize = Marshal.SizeOf(typeof(WaveHeader));
        private static readonly int flagsOffset = (int)Marshal.OffsetOf(typeof(WaveHeader), "dwFlags");
        private static readonly int recordedOffset = (int)Marshal.OffsetOf(typeof(WaveHeader), "dwBytesRecorded");

        public static string[] Devices()
        {
            int count = (int)waveInGetNumDevs();
            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var caps = new WaveInCaps();
                names.Add(waveInGetDevCapsW(new UIntPtr((uint)i), ref caps, (uint)Marshal.SizeOf(typeof(WaveInCaps))) == 0 ? caps.szPname : "INPUT " + (i + 1));
            }
            return names.ToArray();
        }

        public bool Start(int device, int rate)
        {
            Rate = rate;
            uint id = device == DefaultDevice ? WaveMapper : (uint)device;
            int result = Open(id, rate, true);
            IsFloat = result == 0;
            if (!IsFloat)
                result = Open(id, rate, false);
            if (result != 0)
            {
                Error = "waveInOpen error " + result;
                handle = IntPtr.Zero;
                return false;
            }

            bufferBytes = rate / 100 * (IsFloat ? 4 : 2);
            for (int i = 0; i < BufferCount; i++)
            {
                buffers[i] = Marshal.AllocHGlobal(bufferBytes);
                headers[i] = Marshal.AllocHGlobal(headerSize);
                Marshal.StructureToPtr(new WaveHeader { lpData = buffers[i], dwBufferLength = (uint)bufferBytes }, headers[i], false);
                waveInPrepareHeader(handle, headers[i], (uint)headerSize);
                waveInAddBuffer(handle, headers[i], (uint)headerSize);
            }
            nextBuffer = 0;
            result = waveInStart(handle);
            if (result != 0)
            {
                Error = "waveInStart error " + result;
                Stop();
                return false;
            }
            return true;
        }

        private int Open(uint id, int rate, bool asFloat)
        {
            int bytes = asFloat ? 4 : 2;
            var format = new WaveFormat
            {
                wFormatTag = (ushort)(asFloat ? WaveFormatFloat : WaveFormatPcm),
                nChannels = 1,
                nSamplesPerSec = (uint)rate,
                nAvgBytesPerSec = (uint)(rate * bytes),
                nBlockAlign = (ushort)bytes,
                wBitsPerSample = (ushort)(bytes * 8),
                cbSize = 0
            };
            return waveInOpen(out handle, id, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        }

        public int Read(float[] into, int offset)
        {
            int count = 0;
            for (int checkedBuffers = 0; checkedBuffers < BufferCount; checkedBuffers++)
            {
                IntPtr header = headers[nextBuffer];
                if ((Marshal.ReadInt32(header, flagsOffset) & HeaderDone) == 0)
                    break;
                int bytes = Marshal.ReadInt32(header, recordedOffset);
                int samples = bytes / (IsFloat ? 4 : 2);
                if (offset + count + samples > into.Length)
                    break;
                if (IsFloat)
                    Marshal.Copy(buffers[nextBuffer], into, offset + count, samples);
                else
                    for (int i = 0; i < samples; i++)
                        into[offset + count + i] = Marshal.ReadInt16(buffers[nextBuffer], i * 2) / 32768f;
                count += samples;
                waveInUnprepareHeader(handle, header, (uint)headerSize);
                Marshal.StructureToPtr(new WaveHeader { lpData = buffers[nextBuffer], dwBufferLength = (uint)bufferBytes }, header, false);
                waveInPrepareHeader(handle, header, (uint)headerSize);
                waveInAddBuffer(handle, header, (uint)headerSize);
                nextBuffer = (nextBuffer + 1) % BufferCount;
            }
            return count;
        }

        public void Stop()
        {
            if (handle == IntPtr.Zero)
                return;
            waveInReset(handle);
            for (int i = 0; i < BufferCount; i++)
            {
                if (headers[i] == IntPtr.Zero)
                    continue;
                waveInUnprepareHeader(handle, headers[i], (uint)headerSize);
                Marshal.FreeHGlobal(headers[i]);
                Marshal.FreeHGlobal(buffers[i]);
                headers[i] = buffers[i] = IntPtr.Zero;
            }
            waveInClose(handle);
            handle = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WaveInCaps
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
        }

        [DllImport("winmm.dll")]
        private static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int waveInGetDevCapsW(UIntPtr device, ref WaveInCaps caps, uint size);
        [DllImport("winmm.dll")]
        private static extern int waveInOpen(out IntPtr handle, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")]
        private static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern int waveInAddBuffer(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern int waveInStart(IntPtr handle);
        [DllImport("winmm.dll")]
        private static extern int waveInReset(IntPtr handle);
        [DllImport("winmm.dll")]
        private static extern int waveInClose(IntPtr handle);
    }
}
