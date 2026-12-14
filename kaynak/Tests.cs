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
        public int One, Space, Repeats, Ups;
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
            if (m.Msg==0x101 && (m.LParam.ToInt64()&0xc0000000L)==0xc0000000L) Ups++;
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }
    sealed class TestDesktop : IDesktop {
        Windows real=new Windows();
        public Game current;
        public int downs,ups;
        public bool denied;
        public bool Exists(Game g) { return real.Exists(g); }
        public bool Front(Game g) { return g.Same(current); }
        public void Focus(Game g) { current=g; }
        public int Post(Game g,bool up,bool repeat) { return denied ? 5 : real.Post(g,up,repeat); }
        public bool Keyboard(Game g,bool up) {
            if (up) ups++; else downs++;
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
                e.Tick(0); e.Tick(120); e.Tick(4999);
                Application.DoEvents();
                Assert(d.current==a.Game && d.downs==1,"First window until 5 s");
                Assert(a.One==3 && a.Space==3 && b.One==3 && b.Space==3 && b.Repeats==4,"Both hidden windows received 1 + Space, including repeat flags");
                e.Tick(5000);
                Assert(d.current==b.Game && d.downs==2 && d.ups==1,"Switch at 5 s");
                e.Tick(10000);
                Assert(d.current==a.Game,"Wrap around at 10 s");
                e.Update(new List<Game>{b.Game},10100);
                e.Tick(10100);
                e.Stop("",false);
                Application.DoEvents();
                Assert(a.Ups==2 && b.Ups==2 && d.downs==d.ups,"Release on removal and stop");
                e.Start(both,11000,5,true,true);
                e.Tick(11000); e.Tick(14000);
                Assert(!e.Running && d.ups==d.downs,"3 s test auto-stop");
                d.denied=true;
                e.Start(both,15000,5,true,false);
                Assert(!e.Running && e.Warning,"Access denied");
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
                UpdateTest(args.Length==1 && args[0]=="online");
                return 0;
            } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
