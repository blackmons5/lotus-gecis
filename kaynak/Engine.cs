using System;
using System.Collections.Generic;
using System.Linq;

namespace Lotus {
    internal sealed class Engine {
        readonly IDesktop desktop;
        readonly List<Game> held = new List<Game>();
        Game target, keyboard;
        const int OnePeriod=45, OneHold=22, SpaceRepeat=120;
        long due, nextOne, nextSpace, retryAt, testEnd;
        bool oneDown, keyboardOne;
        readonly HashSet<Game> postedOne=new HashSet<Game>();
        GameKeys Pending(Game g) { return postedOne.Contains(g) ? GameKeys.Both : GameKeys.Space; }
        int interval, retries;
        bool useKeyboard, focusFailed, inputFailed, releaseFailed;
        public bool Running { get; private set; }
        public string Status { get; private set; }
        public bool Warning { get; private set; }
        public int Count { get { return held.Count; } }

        public Engine(IDesktop desktop) { this.desktop=desktop; Status=""; }

        public void Start(List<Game> games, long now, int seconds, bool extra, bool test) {
            if (Running) return;
            Status="";
            Warning=focusFailed=inputFailed=releaseFailed=false;
            useKeyboard=extra;
            interval=seconds*1000;
            testEnd=test ? now+3000 : 0;
            Running=true;
            oneDown=keyboardOne=false;
            nextOne=now;
            nextSpace=now+SpaceRepeat;
            Update(games,now);
        }
        public void Update(List<Game> games,long now) {
            if (!Running) return;
            foreach (Game old in held.ToArray()) {
                if (games.Any(g=>g.Same(old)) && desktop.Exists(old)) continue;
                if (old.Same(keyboard)) ReleaseKeyboard();
                if (old.Same(target)) target=null;
                if (desktop.Post(old,Pending(old),true,false)!=0 && desktop.Exists(old)) {
                    Stop("Tuş bırakma iletisi reddedildi.",true); return;
                }
                postedOne.Remove(old);
                held.Remove(old);
            }
            foreach (Game game in games) {
                if (held.Any(g=>g.Same(game)) || !desktop.Exists(game)) continue;
                held.Add(game);
                if (!Post(game,GameKeys.Space)) return;
            }
            if (held.Count==0) { Stop("Seçili oyun penceresi yok.",true); return; }
            if (target==null) Switch(held[0],now);
        }

        bool Post(Game game,GameKeys keys,bool release=false,bool repeat=false) {
            int code=desktop.Post(game,keys,release,repeat);
            if (code==0 || !desktop.Exists(game)) return true;
            Stop(code==5 ? "Erişim reddedildi. Oyun yönetici ise bu aracı da yönetici açın." :
                "Tuş iletisi gönderilemedi. Windows hata kodu " + code,true);
            return false;
        }
        void ReleaseKeyboard() {
            if (keyboard==null) return;
            GameKeys keys=keyboardOne ? GameKeys.Both : GameKeys.Space;
            if (!desktop.Keyboard(keyboard,keys,true) && !desktop.Keyboard(keyboard,keys,true)) {
                releaseFailed=inputFailed=true;
                return;
            }
            keyboardOne=false;
            keyboard=null;
        }
        void Switch(Game game,long now) {
            Game last=keyboard;
            ReleaseKeyboard();
            target=game;
            due=now+interval;
            retryAt=now+220;
            retries=2;
            focusFailed=false;
            desktop.Focus(game);
            if (last!=null && !last.Same(game)) Post(last,GameKeys.Space);
        }
        public void Tick(long now) {
            if (!Running) return;
            if (releaseFailed) { Stop("1 ve Space tuşlarına basıp bırakın.",true); return; }
            if (testEnd!=0 && now>=testEnd) {
                bool missed = focusFailed || !desktop.Front(target);
                Stop(missed ? "Test bitti. İletiler gönderildi, oyun öne gelmedi." :
                    inputFailed ? "Test bitti. Ek klavye girdisi reddedildi." :
                    keyboard!=null ? "Test bitti. Windows iletileri ve klavye girdisini kabul etti." :
                    "Test bitti. Windows tuş iletilerini kabul etti.",missed || inputFailed);
                return;
            }
            if (!desktop.Exists(target)) {
                Update(held.Where(g=>desktop.Exists(g)).ToList(),now);
                if (!Running) return;
            }
            if (keyboard!=null && !desktop.Front(keyboard)) {
                Game last=keyboard;
                ReleaseKeyboard();
                if (desktop.Exists(last) && !Post(last,GameKeys.Space)) return;
            }
            if (held.Count>1 && now>=due) {
                Switch(held[(held.IndexOf(target)+1)%held.Count],now);
                if (!Running) return;
            }
            bool front=desktop.Front(target);
            if (front) { retries=0; focusFailed=false; }
            else if (retries>0 && now>=retryAt) {
                desktop.Focus(target);
                retryAt=now+300;
                retries--;
                if (retries==0) focusFailed=!desktop.Front(target);
            }
            if (useKeyboard && !inputFailed && keyboard==null && front) {
                if (desktop.Keyboard(target,GameKeys.Space,false)) keyboard=target;
                else if (desktop.Front(target)) inputFailed=true;
            }
            // Skip missed edges after a delayed timer tick instead of sending a burst.
            if (now>=nextOne) {
                bool up=oneDown;
                int delay=up ? OnePeriod-OneHold : OneHold;
                nextOne+=delay;
                if (nextOne<=now) nextOne=now+delay;
                // SendInput also generates a window message. Avoid a second press on the foreground client.
                Game handled=null;
                if (keyboard!=null && (up ? keyboardOne : !inputFailed)) {
                    if (desktop.Keyboard(keyboard,GameKeys.One,up)) {
                        keyboardOne=!up;
                        handled=keyboard;
                    } else if (up) {
                        Stop("1 tuşu bırakılamadı. 1 ve Space tuşlarına basıp bırakın.",true);
                        return;
                    } else if (desktop.Front(keyboard)) inputFailed=true;
                }
                foreach (Game g in held) {
                    if (g.Same(handled) || (up && !postedOne.Contains(g))) continue;
                    if (!Post(g,GameKeys.One,up)) return;
                    if (up) postedOne.Remove(g); else postedOne.Add(g);
                }
                oneDown=!up;
            }
            if (now>=nextSpace) {
                nextSpace=now+SpaceRepeat;
                foreach (Game g in held) {
                    if (!Post(g,GameKeys.Space,false,true)) return;
                }
            }
            Warning=focusFailed || inputFailed;
            Status=focusFailed ? "Oyun öne gelmedi. Pencere iletileri sürüyor." :
                inputFailed ? "Ek klavye girdisi reddedildi. Pencere iletileri sürüyor." :
                testEnd!=0 ? "Test bitimine " + ((testEnd-now+999)/1000) + " sn" :
                held.Count>1 ? held.Count + " pencere  •  Sonraki geçiş " + ((due-now+999)/1000) + " sn" :
                front ? "1 pencere  •  Oyun ön planda" : "1 pencere  •  Arka planda iletiler gönderiliyor";
        }
        public void Stop(string message,bool warn) {
            bool wasRunning=Running;
            Running=false;
            bool failed=false;
            ReleaseKeyboard();
            foreach (Game game in held) {
                if (desktop.Post(game,Pending(game),true,false)!=0 && desktop.Exists(game)) failed=true;
            }
            postedOne.Clear();
            held.Clear();
            target=null;
            if (!wasRunning) return;
            Status=releaseFailed || (failed && !warn) ? "Bırakma iletisi reddedildi. 1 ve Space’e basıp bırakın." : message;
            Warning=warn || failed || releaseFailed;
        }
    }
}
