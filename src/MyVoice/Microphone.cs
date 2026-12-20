using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MyVoice
{
    internal static class Microphone
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_List_SizeW(out int count, ref Guid category, string id, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_ListW(ref Guid category, string id, [Out] char[] data, int length, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, int share, IntPtr sec, int mode, int flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] property, int size,
            [In, Out] byte[] data, int length, out int returned, IntPtr overlapped);

        public static string Find()
        {
            var category = new Guid("dda54a40-1e4c-11d1-a050-405705c10000");
            int count;
            if (CM_Get_Device_Interface_List_SizeW(out count, ref category, null, 0) != 0) return null;
            var buffer = new char[count];
            if (CM_Get_Device_Interface_ListW(ref category, null, buffer, count, 0) != 0) return null;
            foreach (var path in new string(buffer).Split('\0'))
                if (path.EndsWith(@"\TopologyMyVoice", StringComparison.OrdinalIgnoreCase)) return path;
            return null;
        }

        static void Send(SafeFileHandle file, byte[] data)
        {
            var property = new byte[24];
            new Guid("44c23990-165b-45cc-b9e5-4dfa582a8a64").ToByteArray().CopyTo(property, 0);
            property[16] = 1; // property ID
            property[20] = 2; // KSPROPERTY_TYPE_SET
            int returned;
            if (!DeviceIoControl(file, 0x002f0003, property, property.Length, data, data.Length, out returned, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        // Count from the start so rounding doesn't add up between packets.
        public static void ConvertPacket(byte[] pcm, int frame, byte[] packet)
        {
            for (int i = 0; i < 960; i++)
            {
                long pos = (long)(frame + i) * 22050;
                int offset = (int)(pos / 48000) * 2;
                int fraction = (int)(pos % 48000);
                int a = offset < pcm.Length ? BitConverter.ToInt16(pcm, offset) : 0;
                int b = offset + 2 < pcm.Length ? BitConverter.ToInt16(pcm, offset + 2) : 0;
                int sample = (a * (48000 - fraction) + b * fraction) / 48000;
                packet[i * 2] = (byte)sample;
                packet[i * 2 + 1] = (byte)(sample >> 8);
            }
        }

        public static void Play(string path, byte[] pcm, CancellationToken token)
        {
            if (!String.Equals(path, Find(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("MyVoice microphone is unavailable.");
            using (var file = CreateFile(path, 0xc0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (file.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                var packet = new byte[1920];
                var clock = Stopwatch.StartNew();
                int packets = (pcm.Length / 2 + 440) / 441;
                try
                {
                    Send(file, new byte[4]);
                    for (int n = 0; n < packets; n++)
                    {
                        WaitUntil(clock, n * 20 - 40, token);
                        ConvertPacket(pcm, n * 960, packet);
                        Send(file, packet);
                    }
                    WaitUntil(clock, packets * 20 + 30, token);
                }
                finally { Send(file, new byte[4]); }
            }
        }
        static void WaitUntil(Stopwatch clock, int ms, CancellationToken token)
        {
            int delay = ms - (int)clock.ElapsedMilliseconds;
            if (delay > 0) token.WaitHandle.WaitOne(delay);
            token.ThrowIfCancellationRequested();
        }
    }
}
