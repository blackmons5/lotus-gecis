using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
using System.Threading.Tasks;
using System.IO;
[assembly: AssemblyTitle("Lotus • Pencere Geçişi")]
[assembly: AssemblyProduct("Lotus Geçiş")]

namespace Lotus {
    internal sealed class PanelForm : Form {
        readonly Color ink=Color.FromArgb(21,34,54), muted=Color.FromArgb(80,97,120),
            teal=Color.FromArgb(0,113,98), danger=Color.FromArgb(179,51,55);
        readonly Engine engine=new Engine(new Windows());
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly ListView games=new ListView();
        readonly NumericUpDown seconds=new NumericUpDown();
        readonly CheckBox extra=new CheckBox();
        readonly Label empty, counter, status, detail, updateInfo;
        readonly Button toggle, test, update;
        bool checking, installing;
        Update available;
        readonly ToolTip tips=new ToolTip();
        readonly float scale;
        long nextScan;
        bool registered, rebuilding;
        const int Hotkey=418;

        int Px(int n) { return (int)Math.Round(n*scale); }
        Font Face(int px,bool bold) {
            return new Font("Segoe UI",px*scale,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        }
        T Place<T>(T c,int x,int y,int w,int h) where T : Control {
            c.SetBounds(Px(x),Px(y),Px(w),Px(h)); Controls.Add(c); return c;
        }
        Label Caption(string text,int x,int y,int w,int h,int size,bool bold,Color color) {
            var label=new Label { Text=text,Font=Face(size,bold), ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,
                AutoEllipsis=true,UseMnemonic=false,BackColor=Color.Transparent };
            return Place(label,x,y,w,h);
        }
        Button ActionButton(string text,int x,int y,int w,int h,Color fill,Color color) {
            var b=new Button { Text=text, Font=Face(15,true),FlatStyle=FlatStyle.Flat,
                BackColor=fill,ForeColor=color,Cursor=Cursors.Hand,UseVisualStyleBackColor=false };
            b.FlatAppearance.BorderSize=0;
            return Place(b,x,y,w,h);
        }
        public PanelForm() {
            using (var graphics=CreateGraphics()) scale=graphics.DpiX/96f;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            Text="Lotus Geçiş";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            BackColor=Color.FromArgb(245,248,251);
            ClientSize=new Size(Px(590),Px(550));
            Font=Face(14,false); ForeColor=ink;
            Caption("Lotus Geçiş",76,13,247,34,24,true,Color.White);
            Caption("Metin2 pencere kontrolü",77,45,280,22,13,false,Color.FromArgb(191,209,228));
            Caption("1",399,23,40,34,16,true,Color.White).TextAlign=ContentAlignment.MiddleCenter;
            Caption("+",439,23,30,34,16,false,Color.White).TextAlign=ContentAlignment.MiddleCenter;
            Caption("SPACE",469,23,95,34,14,true,Color.White).TextAlign=ContentAlignment.MiddleCenter;

            Caption("Oyun pencereleri",24,96,220,26,17,true,ink);
            counter=Caption("",267,96,299,26,13,false,muted);
            counter.TextAlign=ContentAlignment.MiddleRight;
            games.View=View.Details; games.CheckBoxes=true; games.FullRowSelect=true;
            games.HeaderStyle=ColumnHeaderStyle.Nonclickable; games.ShowItemToolTips=true;
            games.BorderStyle=BorderStyle.FixedSingle;
            games.Columns.Add("   Pencere",Px(298));
            games.Columns.Add("İşlem",Px(155));
            games.Columns.Add("PID",Px(65));
            games.SmallImageList=new ImageList { ImageSize=new Size(Px(1),Px(29)) };
            games.ItemCheck+=delegate(object sender,ItemCheckEventArgs e) {
                if (rebuilding) return;
                if (engine.Running) e.NewValue=e.CurrentValue;
                else if (IsHandleCreated) BeginInvoke(new Action(Render));
            };
            Place(games,24,132,542,146);
            empty=Caption("LotusMt2 veya Metin2 açıldığında burada görünür.",27,170,536,94,14,false,muted);
            empty.BackColor=Color.White; empty.TextAlign=ContentAlignment.MiddleCenter; empty.BringToFront();
            Caption("Pencere geçiş aralığı",24,297,330,31,15,true,ink);
            seconds.Minimum=1; seconds.Maximum=600; seconds.Value=5;
            seconds.TextAlign=HorizontalAlignment.Center; seconds.Font=Face(16,true);
            Place(seconds,421,299,80,32);
            Caption("saniye",508,297,60,31,14,false,muted);
            extra.Checked=true; extra.Text="  Öndeki oyuna ek klavye girdisi gönder";
            Place(extra,25,335,541,28);
            tips.SetToolTip(extra,"Seçili tüm oyunlara tuş iletisi gider. Bu seçenek öndeki oyuna klavye tarama kodlarını da gönderir.");
            Caption("Arka plandaki oyunlar tuş iletilerini yok sayabilir.",25,364,542,24,13,false,muted);
            status=Caption("",24,410,538,25,15,true,teal);
            detail=Caption("",24,439,251,45,13,false,muted);
            test=ActionButton("3 sn dene",281,441,111,42,Color.FromArgb(221,231,240),ink);
            toggle=ActionButton("Başlat",403,441,163,42,teal,Color.White);
            updateInfo=Caption("",24,503,325,34,13,false,muted);
            update=ActionButton("Güncellemeleri denetle",357,503,209,34,Color.FromArgb(221,231,240),ink);
            update.Font=Face(13,true);
            update.Click+=delegate { CheckUpdates(true); };
            test.Click+=delegate { Run(true); };
            toggle.Click+=delegate { Run(false); };
            timer.Interval=35;
            timer.Tick+=delegate {
                long now=time.ElapsedMilliseconds;
                if (now>=nextScan) RefreshGames(now);
                if (engine.Running) { engine.Tick(now); Render(); }
            };
            Shown+=delegate {
                registered=Windows.RegisterHotKey(Handle,Hotkey,0x4000,0x77);
                RefreshGames(time.ElapsedMilliseconds);
                timer.Start();
                CheckUpdates(false);
            };
        }
        async void CheckUpdates(bool manual) {
            if (checking || installing || (manual && engine.Running)) return;
            checking=true;
            string current="v"+Lotus.Update.Current.ToString(3)+"    •    ";
            updateInfo.Text=current+"GitHub kontrol ediliyor…";
            update.Enabled=false;
            try {
                var latest=await Task.Run(()=>Lotus.Update.Latest());
                if (IsDisposed || Disposing) return;
                available=latest.Version>Lotus.Update.Current ? latest : null;
                update.Text=available!=null ? "Güncelle" : "Güncellemeleri denetle";
                updateInfo.Text=current+(available==null ? "Güncel" : "Yeni sürüm    v"+latest.Version.ToString(3));
                if (!manual || available==null || engine.Running) return;
                installing=true;
                Render();
                string question="GitHub’daki "+Lotus.Update.Repository+" deposundan v"+latest.Version.ToString(3)+
                    " indirilsin mi?\n\nDoğrulama sonrası eski dosya yedeklenecek ve uygulama kapanacak. Yeni sürümü aynı EXE’den açabilirsiniz.";
                if (MessageBox.Show(this,question,"Lotus Geçiş güncellemesi",MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                updateInfo.Text=current+"İndiriliyor ve doğrulanıyor…";
                byte[] data=await Task.Run(()=>latest.Download());
                if (IsDisposed || Disposing) return;
                string backup=latest.Install(data,Application.ExecutablePath);
                MessageBox.Show(this,"Güncelleme tamamlandı. Uygulamayı yeniden açın.\n\nYedek dosya\n"+
                    Path.GetFileName(backup),"Lotus Geçiş");
                Close();
            } catch (Exception ex) {
                if (IsDisposed || Disposing) return;
                updateInfo.Text=current+(installing ? "Güncelleme kurulamadı" : "Sürüm kontrol edilemedi");
                if (manual) MessageBox.Show(this,ex.Message,"Güncelleme",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } finally {
                checking=installing=false;
                if (!IsDisposed && !Disposing) Render();
            }
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            base.OnPaintBackground(e);
            Graphics gr=e.Graphics;
            gr.ScaleTransform(scale,scale);
            using (var head=new SolidBrush(ink)) gr.FillRectangle(head,0,0,590,80);
            using (var cap=new SolidBrush(Color.FromArgb(45,65,90))) {
                gr.FillRectangle(cap,399,23,40,34);
                gr.FillRectangle(cap,469,23,95,34);
            }
            if (Icon!=null) gr.DrawIcon(Icon,new Rectangle(23,19,42,42));
            using (var line=new Pen(Color.FromArgb(217,225,235))) {
                gr.DrawLine(line,24,400,566,400);
                gr.DrawLine(line,24,495,566,495);
            }
            gr.ResetTransform();
        }
        List<Game> Selection() {
            return games.CheckedItems.Cast<ListViewItem>().Select(i=>(Game)i.Tag).ToList();
        }
        void RefreshGames(long now) {
            nextScan=now+1250;
            var found=Windows.Scan();
            var previous=games.Items.Cast<ListViewItem>().ToArray();
            if (previous.Length!=found.Count || found.Where((g,i)=>!g.Same((Game)previous[i].Tag) || g.Title!=previous[i].Text).Any()) {
                rebuilding=true;
                games.BeginUpdate();
                try {
                    games.Items.Clear();
                    foreach (var g in found) {
                        var old=previous.FirstOrDefault(i=>g.Same((Game)i.Tag));
                        games.Items.Add(new ListViewItem(new string[]{g.Title,g.Name,g.Pid.ToString()}) {
                            Tag=g,Checked=old==null || old.Checked,ToolTipText=g.Title
                        });
                    }
                } finally { games.EndUpdate(); rebuilding=false; }
                if (engine.Running) engine.Update(Selection(),now);
            }
            Render();
        }
        void Run(bool trial) {
            if (installing) return;
            if (engine.Running) engine.Stop("Durduruldu. Tuşlar bırakıldı.",false);
            else {
                long now=time.ElapsedMilliseconds;
                RefreshGames(now);
                if (games.CheckedItems.Count==0) return;
                engine.Start(Selection(),now,(int)seconds.Value,extra.Checked,trial);
                engine.Tick(time.ElapsedMilliseconds);
            }
            Render();
        }
        void Render() {
            bool active=engine.Running;
            int n=games.CheckedItems.Count;
            counter.Text=n+" / "+games.Items.Count+" seçili   •   Otomatik tarama";
            empty.Visible=games.Items.Count==0;
            seconds.Enabled=extra.Enabled=!active;
            toggle.Enabled=!installing && (active || n>0);
            update.Enabled=!checking && !active;
            toggle.BackColor=active ? danger : teal;
            toggle.Text=(active ? "Durdur" : "Başlat")+(registered ? "    F8" : "");
            test.Enabled=n>0 && !active && !installing;
            status.ForeColor=engine.Warning ? danger : teal;
            status.Text=String.IsNullOrEmpty(engine.Status) ?
                (n==0 ? "Oyun penceresi bekleniyor" : "Hazır") : engine.Status;
            detail.Text=!registered ? "F8 kullanılamıyor. Düğmeyi kullanın." :
                active ? "F8 ile istediğiniz an durdurun." : "F8 ile başlatın veya durdurun.";
        }
        protected override void WndProc(ref Message m) {
            if (m.Msg==0x312 && m.WParam.ToInt32()==Hotkey) { Run(false); return; }
            if ((m.Msg==0x218 && m.WParam.ToInt32()==4) || m.Msg==0x11) {
                engine.Stop("Oturum duraklatıldı.",false);
                Render();
            }
            base.WndProc(ref m);
        }
        internal void Shutdown() {
            timer.Stop();
            engine.Stop("",false);
            if (registered) { Windows.UnregisterHotKey(Handle,Hotkey); registered=false; }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            Shutdown(); base.OnFormClosing(e);
        }
    }

    static class Program {
        [STAThread] static void Main() {
            Windows.SetProcessDPIAware();
            bool created;
            using (var gate=new Mutex(true,@"Local\LotusGecis_2A55F37C",out created)) {
                if (!created) { MessageBox.Show("Lotus Geçiş zaten açık.","Lotus Geçiş"); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using (var panel=new PanelForm()) {
                    try { Application.Run(panel); }
                    catch (Exception ex) {
                        panel.Shutdown();
                        MessageBox.Show(ex.Message,"Lotus Geçiş durduruldu",MessageBoxButtons.OK,MessageBoxIcon.Error);
                    } finally { panel.Shutdown(); }
                }
            }
        }
    }
}
