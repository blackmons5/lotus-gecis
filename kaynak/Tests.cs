using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Security.Cryptography;

namespace Lotus {
    // No real focus changes or global keyboard events. WM_KEY messages go to two private windows.
    sealed class Receiver : NativeWindow, IDisposable {
        public Game Game;
        public int One, Space, Repeats, OneUps, SpaceUps;
        public Receiver() {
            CreateHandle(new CreateParams());
            Game=new Game(Handle,Process.GetCurrentProcess().Id,"LotusMt2","metin2client.bin");
        }
        protected override void WndProc(ref Message m) {
            if (m.Msg==0x100) {
                if (m.WParam.ToInt32()==49) One++;
                if (m.WParam.ToInt32()==32) Space++;
                if ((m.LParam.ToInt64()&0x40000000L)!=0) Repeats++;
            }
            if (m.Msg==0x101 && (m.LParam.ToInt64()&0xc0000000L)==0xc0000000L) {
                if (m.WParam.ToInt32()==49) OneUps++;
                if (m.WParam.ToInt32()==32) SpaceUps++;
            }
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }
    sealed class TestDesktop : IDesktop {
        Windows real=new Windows();
        public Game current;
        public int downs,ups,oneDowns,oneUps;
        public bool denied,spaceDown,oneWithoutSpace;
        public bool Exists(Game g) { return real.Exists(g); }
        public bool Front(Game g) { return g.Same(current); }
        public bool SpaceDown() { return spaceDown; }
        public void Focus(Game g) { current=g; }
        public int Post(Game g,GameKeys keys,bool up,bool repeat) { return denied ? 5 : real.Post(g,keys,up,repeat); }
        public bool Keyboard(Game g,GameKeys keys,bool up) {
            if ((keys & GameKeys.Space)!=0) { spaceDown=!up; if (up) ups++; else downs++; }
            if ((keys & GameKeys.One)!=0) {
                if (!up && !spaceDown) oneWithoutSpace=true;
                if (up) oneUps++; else oneDowns++;
                return real.Post(g,GameKeys.One,up,false)==0;
            }
            return true;
        }
    }
    static class Tests {
        static void Assert(bool test,string label) {
            if (!test) throw new Exception(label);
            Console.WriteLine("PASS "+label);
        }
        static void EngineTest() {
            Assert(Windows.Match("metin2client.bin","LotusMt2 - Test","Metin2"),"Lotus detection");
            Assert(!Windows.Match("chrome","LotusMt2","Chrome_WidgetWin_1"),"Exclude browser");
            Assert(Windows.InputSize==(IntPtr.Size==8 ? 40 : 28),"Win32 INPUT layout");
            using (var a=new Receiver())
            using (var b=new Receiver()) {
                var d=new TestDesktop();
                var e=new Engine(d);
                var both=new List<Game>{a.Game,b.Game};
                e.Start(both,0,5,true,false);
                e.Tick(0); e.Tick(21); e.Tick(22); e.Tick(44);
                Application.DoEvents();
                Assert(a.One==1 && b.One==1 && a.OneUps==1 && b.OneUps==1 && d.oneUps==1,"1 released at 22 ms; no second press before 45 ms");
                e.Tick(45);
                Application.DoEvents();
                Assert(a.One==2 && b.One==2 && d.oneDowns==2,"1 pressed again after 45 ms in both windows");
                for (int t=46;t<=450;t++) e.Tick(t);
                Application.DoEvents();
                Assert(a.One==11 && b.One==11 && a.OneUps==10 && b.OneUps==10 && d.oneDowns==11 && d.oneUps==10,"Ten full 45 ms cycles");
                Assert(a.Space==4 && b.Space==4 && a.SpaceUps==0 && b.SpaceUps==0 && b.Repeats==3 && d.ups==0,"Space remains held with 120 ms repeat");
                e.Tick(4999);
                Application.DoEvents();
                Assert(d.current==a.Game && d.downs==1,"First window until 5 s");
                Assert(a.One==11 && a.OneUps==11,"No burst on a delayed tick");
                e.Tick(5000);
                Assert(d.current==b.Game && d.downs==1 && d.ups==0 && d.spaceDown,"Switch at 5 s without releasing Space");
                e.Tick(5022);
                Assert(d.spaceDown && d.oneDowns==d.oneUps+1,"Space and 1 down before next switch");
                e.Tick(10000);
                Assert(d.current==a.Game && d.ups==0 && d.spaceDown && !d.oneWithoutSpace,"Wrap around at 10 s releases only 1");
                e.Update(new List<Game>{b.Game},10100);
                e.Tick(10100);
                e.Stop("",false);
                Application.DoEvents();
                Assert(a.SpaceUps==1 && b.SpaceUps==1 && d.downs==d.ups && d.oneDowns==d.oneUps && a.One==a.OneUps && b.One==b.OneUps,"Release on removal and stop");
                e.Start(both,11000,5,true,true);
                e.Tick(11000); e.Tick(14000);
                Application.DoEvents();
                Assert(!e.Running && d.ups==d.downs,"3 s test auto-stop");
                int before=a.One;
                int physical=d.oneDowns;
                e.Start(both,14100,5,false,false);
                e.Tick(14100); e.Tick(14122); e.Tick(14145); e.Stop("",false);
                Application.DoEvents();
                Assert(a.One==before+2 && d.oneDowns==physical,"45 ms cycle with extra input disabled");
                d.denied=true;
                e.Start(both,15000,5,true,false);
                Assert(!e.Running && e.Warning,"Access denied");
            }
        }
        static void HoldTest() {
            using (var a=new Receiver())
            using (var b=new Receiver()) {
                var d=new TestDesktop();
                var e=new Engine(d);
                e.Start(new List<Game>{a.Game,b.Game},0,5,true,false);
                e.Tick(0); e.Tick(22);
                d.spaceDown=false;
                e.Tick(45);
                Assert(d.spaceDown && d.downs==2 && d.ups==0 && !d.oneWithoutSpace,"Restore lost Space before pressing 1");
                d.current=b.Game;
                e.Tick(50); e.Tick(67); e.Tick(90);
                Assert(d.spaceDown && d.ups==0 && !d.oneWithoutSpace,"Keep Space across manual switch between games");
                d.current=null;
                e.Tick(95);
                Assert(!d.spaceDown && d.ups==1 && d.oneDowns==d.oneUps,"Release both keys outside selected games");
                d.current=a.Game;
                e.Tick(112); e.Tick(135);
                Assert(d.spaceDown && !d.oneWithoutSpace,"Reacquire Space before 1 on focus return");
                e.Stop("",false);
                Application.DoEvents();
                Assert(!d.spaceDown && d.ups==2 && d.oneDowns==d.oneUps && a.SpaceUps==1 && b.SpaceUps==1,"Stop during simultaneous hold");
            }
        }
        static void MeasureInterval() {
            using (var a=new Receiver())
            using (var timer=new Timer()) {
                var e=new Engine(new TestDesktop());
                var clock=Stopwatch.StartNew();
                e.Start(new List<Game>{a.Game},0,5,false,false);
                e.Tick(0);
                timer.Interval=10;
                timer.Tick+=delegate { e.Tick(clock.ElapsedMilliseconds); };
                timer.Start();
                while (a.One<51 && clock.ElapsedMilliseconds<4000) {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(1);
                }
                timer.Stop();
                clock.Stop();
                e.Stop("",false);
                Application.DoEvents();
                Assert(a.One>1 && a.One==a.OneUps && a.SpaceUps==1,"Timed input and cleanup");
                Console.WriteLine("{0} intervals, mean {1:F2} ms",a.One-1,clock.Elapsed.TotalMilliseconds/(a.One-1));
            }
        }
        static void UpdateTest(bool online) {
            byte[] bytes=File.ReadAllBytes("LotusGecis.exe");
            string hash;
            using (var sha=SHA256.Create()) hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
            string version=System.Reflection.AssemblyName.GetAssemblyName(Path.GetFullPath("LotusGecis.exe")).Version.ToString(3);
            string json="{\"author\":{\"id\":148794073},\"tag_name\":\"v"+version+"\",\"assets\":[{\"name\":\"LotusGecis.exe\",\"size\":"+bytes.Length+
                ",\"digest\":\"sha256:"+hash+"\",\"uploader\":{\"id\":148794073}}]}";
            Update release=Update.Parse(Encoding.UTF8.GetBytes(json));
            bool rejected=false;
            try { Update.Parse(Encoding.UTF8.GetBytes(json.Replace("148794073","9"))); }
            catch (InvalidDataException) { rejected=true; }
            Assert(rejected,"Reject unexpected publisher");
            if (online) {
                release=Update.Latest();
                Assert(release.Version.ToString(3)==version,"GitHub latest version");
                release.Check(bytes);
                bytes=release.Download();
                Assert(bytes.Length>0,"GitHub asset and local build match");
            }
            byte[] bad=(byte[])bytes.Clone(); bad[0]^=1;
            rejected=false;
            try { release.Check(bad); } catch (InvalidDataException) { rejected=true; }
            Assert(rejected,"Reject modified EXE");
            string target=Path.GetFullPath(Guid.NewGuid().ToString("N")+".exe");
            File.WriteAllText(target,"previous");
            string backup=release.Install(bytes,target);
            release.Check(File.ReadAllBytes(target));
            Assert(File.ReadAllText(backup)=="previous","Verified replacement and backup");
            File.Delete(target); File.Delete(backup);
        }
        [STAThread] static int Main(string[] args) {
            try {
                EngineTest();
                HoldTest();
                MeasureInterval();
                UpdateTest(args.Length==1 && args[0]=="online");
                return 0;
            } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
