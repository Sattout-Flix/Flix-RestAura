using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RestAura
{
    // Cleaning the RAM: every program is asked to give back the memory it holds. What it still needs, it takes
    // again by itself, so nothing is closed and nothing is lost.
    public static class Memory
    {
        [StructLayout(LayoutKind.Sequential)]
        struct State
        {
            public uint Length, Load;
            public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended;
        }

        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref State state);
        [DllImport("psapi.dll")]
        static extern bool EmptyWorkingSet(IntPtr process);

        public static long Used()
        {
            var s = new State { Length = (uint)Marshal.SizeOf(typeof(State)) };
            return GlobalMemoryStatusEx(ref s) ? (long)(s.Total - s.Free) : 0;
        }

        // Says how much less is in use afterwards.
        public static long Clean()
        {
            var before = Used();
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try { EmptyWorkingSet(p.Handle); }
                    catch (Exception) { }   // Windows keeps some to itself, and some have ended meanwhile
                }
            System.Threading.Thread.Sleep(1000);
            return Math.Max(0, before - Used());
        }
    }
}
