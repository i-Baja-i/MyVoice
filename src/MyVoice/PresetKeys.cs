using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace MyVoice
{
    internal sealed class PresetKeys
    {
        const int Message = 0x0312, NoRepeat = 0x4000, FirstId = 0x4D50;
        readonly Dictionary<int, int> registered = new Dictionary<int, int>();
        HwndSource source;
        Action<int> fire;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        public static int Code(Key key, ModifierKeys mods)
        {
            // The key fits in the bottom 16 bits. Zero means there's no shortcut.
            return KeyInterop.VirtualKeyFromKey(key) | ((int)mods << 16);
        }

        public static string Label(int code)
        {
            if (code == 0) return "";
            var key = KeyInterop.KeyFromVirtualKey(code & 0xffff);
            var mods = (ModifierKeys)(code >> 16);
            string name = key == Key.Return ? "Enter" : key == Key.Escape ? "Esc" :
                key >= Key.D0 && key <= Key.D9 ? (key - Key.D0).ToString() :
                key >= Key.NumPad0 && key <= Key.NumPad9 ? "Num " + (key - Key.NumPad0) :
                new KeyConverter().ConvertToInvariantString(key);
            return ((mods & ModifierKeys.Control) != 0 ? "Ctrl+" : "") +
                   ((mods & ModifierKeys.Alt) != 0 ? "Alt+" : "") +
                   ((mods & ModifierKeys.Shift) != 0 ? "Shift+" : "") + name;
        }

        public static bool Modifier(Key key)
        {
            return key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftCtrl || key == Key.RightCtrl ||
                   key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin;
        }

        // Never reserve plain Enter or Escape system-wide, even with background shortcuts on.
        public static bool LocalOnly(int code)
        {
            return code == Code(Key.Return, ModifierKeys.None) || code == Code(Key.Escape, ModifierKeys.None);
        }

        public static string Validate(int code)
        {
            if (code == 0 || LocalOnly(code)) return null;
            int vk = code & 0xffff;
            if (vk < 1 || vk > 254 || (code >> 16) < 0 || (code >> 16) > 7)
                return "Presets.WindowsKey";
            var key = KeyInterop.KeyFromVirtualKey(vk);
            var mods = (ModifierKeys)(code >> 16);
            if (key == Key.None || Modifier(key) || key == Key.Tab ||
                key == Key.Back || key == Key.Delete ||
                (key == Key.F4 && mods == ModifierKeys.Alt) ||
                (mods == ModifierKeys.Control && (key == Key.C || key == Key.A ||
                  key == Key.V || key == Key.X || key == Key.Z || key == Key.Y)))
                return "Presets.ReservedKey";
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt)) == 0 &&
                !(key >= Key.F1 && key <= Key.F24) && !(key >= Key.NumPad0 && key <= Key.NumPad9))
                return "Presets.ModifierRequired";
            return null;
        }

        public void Attach(HwndSource window, Action<int> callback)
        {
            source = window;
            fire = callback;
            source.AddHook(Handle);
        }

        public int Register(int[] codes)
        {
            Clear();
            if (source == null) return -1;
            for (int i = 0; i < codes.Length; i++)
            {
                int code = codes[i];
                if (code == 0 || LocalOnly(code)) continue;
                if (!RegisterHotKey(source.Handle, FirstId + i, NoRepeat | (code >> 16), code & 0xffff))
                {
                    Clear();
                    return i;
                }
                registered.Add(i, code);
            }
            return -1;
        }

        public bool Active(int index) { return registered.ContainsKey(index); }

        public void Clear()
        {
            if (source != null && !source.IsDisposed)
                foreach (int i in registered.Keys) UnregisterHotKey(source.Handle, FirstId + i);
            registered.Clear();
        }

        IntPtr Handle(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == Message)
            {
                int index = (int)wParam - FirstId;
                int previous;
                int data = (int)lParam;
                int code = ((data >> 16) & 0xffff) | ((data & 0xf) << 16);
                if (registered.TryGetValue(index, out previous) && previous == code)
                {
                    handled = true;
                    fire(index);
                }
            }
            return IntPtr.Zero;
        }
    }
}
