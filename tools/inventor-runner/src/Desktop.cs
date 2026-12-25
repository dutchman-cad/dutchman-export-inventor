using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Dutchman.Export.Runner
{
    /// <summary>Looks at Inventor from the outside, through Windows, so it works while Inventor hangs.</summary>
    public sealed class Desktop : IDesktop
    {
        private delegate bool Each(IntPtr window, IntPtr nothing);
        [DllImport("user32.dll")] private static extern bool EnumWindows(Each each, IntPtr nothing);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, Each each, IntPtr nothing);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint which);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int most);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int most);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr a, IntPtr b);
        private const uint Owner = 4, CloseWindow = 0x0010;

        public string Message(int pid)
        {
            IntPtr window = Find(pid);
            if (window == IntPtr.Zero) return null;
            string title = Read(window, GetWindowText);
            return title.Length > 0 ? title : "a message without a title";
        }

        public void CloseMessage(int pid)
        {
            IntPtr window = Find(pid);
            if (window != IntPtr.Zero) PostMessage(window, CloseWindow, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>A window that Inventor waits for: it can be used, and the window that owns it can't. One that shows
        /// progress ends by itself.</summary>
        private static IntPtr Find(int pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr nothing) {
                uint of;
                GetWindowThreadProcessId(window, out of);
                if (of != (uint)pid || !IsWindowVisible(window) || !IsWindowEnabled(window)) return true;
                IntPtr owner = GetWindow(window, Owner);
                if (owner == IntPtr.Zero || IsWindowEnabled(owner) || HasProgress(window)) return true;
                found = window;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        private static bool HasProgress(IntPtr window)
        {
            bool found = false;
            EnumChildWindows(window, delegate(IntPtr child, IntPtr nothing) {
                found = IsWindowVisible(child) && Read(child, GetClassName).StartsWith("msctls_progress", StringComparison.OrdinalIgnoreCase);
                return !found;
            }, IntPtr.Zero);
            return found;
        }

        private static string Read(IntPtr window, Func<IntPtr, StringBuilder, int, int> read)
        {
            StringBuilder text = new StringBuilder(512);
            read(window, text, text.Capacity);
            return text.ToString().Trim();
        }

        public static int ProcessOf(IntPtr window)
        {
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            return (int)pid;
        }

        public bool End(int pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    if (!string.Equals(process.ProcessName, InventorHost.ProcessName, StringComparison.OrdinalIgnoreCase)) return false;
                    process.Kill();
                    process.WaitForExit(30000);
                    return true;
                }
            }
            catch (ArgumentException) { return false; } // it is gone
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }

        /// <summary>The running Inventors of this person's own session.</summary>
        public static List<int> Inventors()
        {
            List<int> found = new List<int>();
            int session;
            using (Process own = Process.GetCurrentProcess()) session = own.SessionId;
            foreach (Process process in Process.GetProcessesByName(InventorHost.ProcessName))
                using (process)
                {
                    try { if (process.SessionId == session) found.Add(process.Id); }
                    catch (InvalidOperationException) { } // it has just ended
                }
            return found;
        }
    }

    /// <summary>What to do when Inventor is busy and turns a call away: ask again for a while. Without this, the first busy
    /// moment ends a job.</summary>
    [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IOleMessageFilter
    {
        [PreserveSig] int HandleInComingCall(int type, IntPtr caller, int ticks, IntPtr info);
        [PreserveSig] int RetryRejectedCall(IntPtr callee, int ticks, int type);
        [PreserveSig] int MessagePending(IntPtr callee, int ticks, int type);
    }

    public sealed class Patience : IOleMessageFilter
    {
        private const int LongestMs = 60000;
        [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IOleMessageFilter filter, out IOleMessageFilter old);

        /// <summary>For the calls of this thread, which has to be an STA thread.</summary>
        public static void Register()
        {
            IOleMessageFilter old;
            CoRegisterMessageFilter(new Patience(), out old);
        }

        public int HandleInComingCall(int type, IntPtr caller, int ticks, IntPtr info) { return 0; }
        public int RetryRejectedCall(IntPtr callee, int ticks, int type) { return ticks < LongestMs ? 500 : -1; }
        public int MessagePending(IntPtr callee, int ticks, int type) { return 2; }
    }
}
