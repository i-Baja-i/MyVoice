using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace MyVoice
{
    internal static class Cable
    {
        internal const string Prefix = "wasapi:";
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        internal class Enumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface Devices
        {
            void EnumAudioEndpoints(int flow, int states, out Collection list);
            void GetDefaultAudioEndpoint(int flow, int role, out Endpoint device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out Endpoint device);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface Collection
        {
            void GetCount(out int n);
            void Item(int i, out Endpoint device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface Endpoint
        {
            void Activate(ref Guid id, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            void OpenPropertyStore(int mode, out Properties properties);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetState(out int state);
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct PropertyKey { public Guid Key; public uint Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        internal struct Variant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Value;
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface Properties
        {
            void Skip0(); void Skip1();
            void GetValue(ref PropertyKey key, out Variant value);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        internal struct Format
        {
            public ushort Tag, Channels;
            public uint Rate, BytesPerSecond;
            public ushort Block, Bits, Extra;
        }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface Client
        {
            void Initialize(int mode, uint flags, long duration, long period, ref Format format, IntPtr session);
            void GetBufferSize(out int frames);
            // Keep the unused IAudioClient slots in order for COM.
            void SkipLatency();
            void GetCurrentPadding(out int queued);
            void SkipSupport();
            void GetMixFormat(out IntPtr format);
            void SkipPeriod();
            void Start();
            void Stop();
            void Reset();
            void SkipEvent();
            void GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        }
        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Render
        {
            void GetBuffer(int frames, out IntPtr pointer);
            void ReleaseBuffer(int frames, int flags);
        }

        static string Read(Properties properties, string guid, uint id)
        {
            var key = new PropertyKey { Key = new Guid(guid), Id = id };
            Variant v;
            properties.GetValue(ref key, out v);
            try { return v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : ""; }
            finally { PropVariantClear(ref v); }
        }

        internal static List<AudioDevice> List(int flow, int states = 1)
        {
            var result = new List<AudioDevice>();
            var devices = (Devices)new Enumerator();
            Collection list = null;
            try
            {
                devices.EnumAudioEndpoints(flow, states, out list);
                int n;
                list.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    Endpoint device = null;
                    Properties properties = null;
                    try
                    {
                        list.Item(i, out device);
                        device.OpenPropertyStore(0, out properties);
                        string name = Read(properties, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
                        string adapter = Read(properties, "026E516E-B814-414B-83CD-856D6FEF4822", 2);
                        if (String.IsNullOrEmpty(adapter)) adapter = Read(properties, "b3f8fa53-0004-438e-9003-51a46e139bfc", 6);
                        string id;
                        device.GetId(out id);
                        if (!String.IsNullOrEmpty(name))
                            result.Add(new AudioDevice(Prefix + id, name, adapter));
                    }
                    catch (COMException) { } // An endpoint may disappear during refresh.
                    finally { Release(properties); Release(device); }
                }
            }
            finally { Release(list); Release(devices); }
            return result;
        }

        internal static bool IsStandardCable(AudioDevice device)
        {
            // A+B, C+D and VoiceMeeter have their own endpoints and installers.
            const string adapter = "VB-Audio Virtual Cable";
            return String.Equals(device.Adapter, adapter, StringComparison.OrdinalIgnoreCase) ||
                device.Name.EndsWith("(" + adapter + ")", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsCable(string name)
        {
            return !String.IsNullOrEmpty(name) &&
                (name.IndexOf("Virtual Audio Cable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (name.IndexOf("VB-Audio", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 name.IndexOf("Cable", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        internal static string Match(AudioDevice output, List<AudioDevice> inputs)
        {
            if (IsStandardCable(output))
            {
                var standard = inputs.Where(IsStandardCable).ToList();
                return standard.Count == 1 ? standard[0].Name : null;
            }
            var same = inputs.Find(d => d.Name == output.Name);
            if (same != null) return same.Name;
            var candidates = inputs.Where(d => !String.IsNullOrEmpty(output.Adapter) && d.Adapter == output.Adapter).ToList();
            if (candidates.Count == 1) return candidates[0].Name;
            return null;
        }

        static void Release(object instance)
        {
            if (instance != null) Marshal.ReleaseComObject(instance);
        }

        internal static AudioDevice DefaultPlayback()
        {
            var devices = (Devices)new Enumerator();
            Endpoint endpoint = null;
            Properties properties = null;
            try
            {
                devices.GetDefaultAudioEndpoint(0, 1, out endpoint);
                string id;
                endpoint.GetId(out id);
                endpoint.OpenPropertyStore(0, out properties);
                string name = Read(properties, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
                string adapter = Read(properties, "026E516E-B814-414B-83CD-856D6FEF4822", 2);
                return new AudioDevice(Prefix + id, name, adapter);
            }
            finally { Release(properties); Release(endpoint); Release(devices); }
        }

        public static void Play(string id, byte[] pcm, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var devices = (Devices)new Enumerator();
            Endpoint endpoint = null;
            Client client = null;
            Render render = null;
            bool playing = false;
            try
            {
                devices.GetDevice(id.Substring(Prefix.Length), out endpoint);
                int state;
                endpoint.GetState(out state);
                if (state != 1) throw new InvalidOperationException("The selected audio output is disconnected.");
                object instance;
                Guid guid = typeof(Client).GUID;
                endpoint.Activate(ref guid, 23, IntPtr.Zero, out instance);
                client = (Client)instance;
                var format = new Format { Tag = 1, Channels = 1, Rate = 22050, BytesPerSecond = 44100, Block = 2, Bits = 16 };
                // Let Windows resample mono PCM16 to the selected device's mix format.
                const uint AutoConvertPCM = 0x80000000, HighQuality = 0x08000000;
                client.Initialize(0, AutoConvertPCM | HighQuality, 1000000, 0, ref format, IntPtr.Zero);
                int capacity;
                client.GetBufferSize(out capacity);
                guid = typeof(Render).GUID;
                client.GetService(ref guid, out instance);
                render = (Render)instance;
                int sent = 0, total = pcm.Length / 2;
                var clock = Stopwatch.StartNew();
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    if (clock.ElapsedMilliseconds > 3000L + total * 1000L / 22050)
                        throw new TimeoutException("The selected output stopped accepting audio.");
                    int queued;
                    client.GetCurrentPadding(out queued);
                    if (sent == total && queued == 0) break;
                    int count = Math.Min(capacity - queued, total - sent);
                    if (count > 0)
                    {
                        IntPtr ptr;
                        render.GetBuffer(count, out ptr);
                        Marshal.Copy(pcm, sent * 2, ptr, count * 2);
                        render.ReleaseBuffer(count, 0);
                        sent += count;
                        if (!playing) { client.Start(); playing = true; }
                    }
                    token.WaitHandle.WaitOne(8);
                }
                // Give Windows a moment to play the tail of the last word.
                token.WaitHandle.WaitOne(25);
                token.ThrowIfCancellationRequested();
            }
            finally
            {
                try { if (playing) client.Stop(); }
                finally { Release(render); Release(client); Release(endpoint); Release(devices); }
            }
        }
    }
}
