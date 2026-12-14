using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Lotus {
    internal sealed class Game {
        public readonly IntPtr Handle;
        public readonly int Pid;
        public readonly string Title, Name;

        public Game(IntPtr handle, int pid, string title, string name) {
            Handle = handle; Pid = pid; Title = title; Name = name;
        }
        public bool Same(Game other) {
            return other != null && Handle == other.Handle && Pid == other.Pid;
        }
    }

    [Flags] internal enum GameKeys { One=1, Space=2, Both=One|Space }

    internal interface IDesktop {
        bool Exists(Game g);
        bool Front(Game g);
        bool SpaceDown();
        void Focus(Game g);
        int Post(Game g, GameKeys keys, bool release, bool repeat);
        bool Keyboard(Game g, GameKeys keys, bool release);
    }

    internal sealed class Windows : IDesktop {
        const string User = "user32.dll";
        delegate bool EnumProc(IntPtr hwnd, IntPtr data);
        [DllImport(User)] static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport(User)] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport(User)] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport(User)] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport(User, CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
        [DllImport(User, CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);
        [DllImport(User)] static extern IntPtr GetForegroundWindow();
        [DllImport(User)] static extern short GetAsyncKeyState(int key);
        [DllImport(User)] static extern bool IsIconic(IntPtr hwnd);
        [DllImport(User)] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport(User)] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport(User, SetLastError=true, CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport(User, SetLastError=true)] static extern uint SendInput(uint n, Input[] inputs, int size);
        [DllImport(User)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport(User)] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport(User)] internal static extern bool SetProcessDPIAware();

        [StructLayout(LayoutKind.Sequential)]
        struct Key { public ushort vk, scan; public uint flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Sequential)]
        struct Mouse { public int x, y; public uint data, flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Explicit)]
        struct Fields {
            [FieldOffset(0)] public Mouse mouse;
            [FieldOffset(0)] public Key key;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Input { public uint type; public Fields fields; }
        internal static int InputSize { get { return Marshal.SizeOf(typeof(Input)); } }

        static readonly Regex Client = new Regex(@"^(?:metin2(?:client)?|lotusmt2(?:client)?|lotusclient|mt2client)(?:[_-]?(?:x?64|x?86|32|tr))?(?:\.bin)?(?:\.exe)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Title = new Regex(@"^\s*(?:lotus\s*mt2|metin\s*2)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Other = new Regex(@"chrome|mozilla|applicationframe|cabinetwclass|notepad|opusapp|qt\d|electron|windowsforms|#32770|consolewindowclass|cascadia|hwndwrapper", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool Match(string process, string title, string cls) {
            if (String.IsNullOrWhiteSpace(title) || Other.IsMatch(cls)) return false;
            if (Client.IsMatch(process)) return true;
            if (Regex.IsMatch(process, @"launcher|patcher|updater|config|browser|explorer", RegexOptions.IgnoreCase)) return false;
            return Title.IsMatch(title) && (Title.IsMatch(cls) || Regex.IsMatch(process, @"metin2|mt2|lotus|client|\.bin$", RegexOptions.IgnoreCase));
        }

        public static List<Game> Scan() {
            var games = new List<Game>();
            int own;
            using (var self=Process.GetCurrentProcess()) own=self.Id;
            var buffer = new StringBuilder(512);
            EnumWindows(delegate(IntPtr h, IntPtr data) {
                int id;
                if (!IsWindowVisible(h) || GetWindow(h,4) != IntPtr.Zero ||
                    GetWindowThreadProcessId(h,out id)==0 || id==own || GetWindowText(h,buffer,512)==0) return true;
                string title = buffer.ToString();
                if (GetClassName(h,buffer,512)==0) return true;
                string cls = buffer.ToString(), name = "";
                if (Other.IsMatch(cls)) return true;
                try { using (Process p = Process.GetProcessById(id)) name = p.ProcessName; }
                catch (ArgumentException) { return true; }
                catch (InvalidOperationException) { return true; }
                catch (System.ComponentModel.Win32Exception) { }
                if (Match(name,title,cls)) games.Add(new Game(h,id,title,name));
                return true;
            },IntPtr.Zero);
            games.Sort(delegate(Game a,Game b) {
                int d=a.Pid.CompareTo(b.Pid);
                return d!=0 ? d : a.Handle.ToInt64().CompareTo(b.Handle.ToInt64());
            });
            return games;
        }
        public bool Exists(Game g) {
            int id;
            return GetWindowThreadProcessId(g.Handle,out id)!=0 && id==g.Pid;
        }
        public bool Front(Game g) {
            return GetForegroundWindow()==g.Handle && Exists(g) && !IsIconic(g.Handle);
        }
        public bool SpaceDown() { return (GetAsyncKeyState(0x20) & 0x8000)!=0; }
        public void Focus(Game g) {
            if (!Exists(g)) return;
            if (IsIconic(g.Handle)) ShowWindowAsync(g.Handle,9);
            if (!Front(g)) SetForegroundWindow(g.Handle);
        }
        static int SendKey(Game g, int vk, int scan, bool up, bool repeat) {
            // WM_KEY* lParam: repeat count, scan code, previous state, transition.
            uint bits = 1u | ((uint)scan<<16) | (up ? 0xc0000000u : repeat ? 0x40000000u : 0u);
            if (PostMessage(g.Handle, up ? 0x101 : 0x100, new IntPtr(vk), new IntPtr(unchecked((int)bits)))) return 0;
            int error=Marshal.GetLastWin32Error();
            return error!=0 ? error : -1;
        }
        public int Post(Game g, GameKeys keys, bool release, bool repeat) {
            if (!Exists(g)) return 0;
            int one = (keys & GameKeys.One)!=0 ? SendKey(g,0x31,0x02,release,repeat) : 0;
            int space = (keys & GameKeys.Space)!=0 ? SendKey(g,0x20,0x39,release,repeat) : 0;
            return one!=0 ? one : space;
        }
        static Input ScanKey(ushort scan,bool up) {
            Input input=new Input();
            input.type=1;
            input.fields.key.scan=scan;
            input.fields.key.flags=up ? 10u : 8u;
            return input;
        }
        public bool Keyboard(Game g,GameKeys selected,bool release) {
            if (selected!=GameKeys.Both) {
                ushort scan=selected==GameKeys.One ? (ushort)0x02 : (ushort)0x39;
                if (!release && !Front(g)) return false;
                return SendInput(1,new Input[]{ScanKey(scan,release)},InputSize)==1;
            }
            var keys=new Input[] { ScanKey(0x02,release), ScanKey(0x39,release) };
            if (!release && !Front(g)) return false;
            uint sent=SendInput(2,keys,InputSize);
            if (sent==1) SendInput(1,new Input[]{ ScanKey(release ? (ushort)0x39 : (ushort)0x02,true) },InputSize);
            return sent==2;
        }
    }
}
