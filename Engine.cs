using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.Threading;

namespace TriggerMint {
    internal enum Mode { Auto, Manual, Off }
    internal sealed class Plan {
        internal readonly Profile[] Rows;
        internal readonly Mode Mode;
        internal readonly int Selected;
        internal readonly long Until;
        internal Plan(Catalog c,Mode mode,long until) {
            Rows=c.Rows.ToArray(); Selected=c.Selected; Mode=mode;Until=until;
        }
        internal Profile Pick(string game,long now) {
            if(now<Until || Mode==Mode.Manual)return Rows[Selected];
            if(Mode==Mode.Auto)
                foreach(var p in Rows)if(p.Preferred&&p.Matches(game))return p;
            return null;
        }
    }
    internal sealed class Status {
        internal Profile Profile;
        internal int Count,Usb,Sent,Travel=-1,Writes;
        internal string Game="",Error="";
    }
    internal sealed class Engine : IDisposable {
        internal readonly Stopwatch Clock=Stopwatch.StartNew();
        internal volatile Status State=new Status();
        readonly List<Pad> pads=new List<Pad>();
        readonly AutoResetEvent changed=new AutoResetEvent(false);
        readonly Thread worker;
        volatile Plan request;
        volatile bool quit;
        int reset,scan,writes;
        long scanAt,gameAt;
        string deviceIssue="",game="";
        internal Engine() {
            worker=new Thread(Work){Name="TriggerMint HID",IsBackground=true};
        }
        internal void Start(){worker.Start();}
        internal void Set(Plan p,bool release) {
            request=p;
            if(release)Interlocked.Exchange(ref reset,1);
            changed.Set();
        }
        internal void Rescan(){Interlocked.Exchange(ref scan,1);changed.Set();}
        readonly HashSet<string> faulted=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Scan(bool explicitScan) {
            var paths=Native.Find();
            if(explicitScan)faulted.Clear();
            faulted.RemoveWhere(delegate(string key){return !paths.Contains(key);});
            deviceIssue="";
            for(int i=pads.Count-1;i>=0;i--) {
                Pad p=pads[i];
                if(!explicitScan&&p.Lost&&paths.Contains(p.Path))faulted.Add(p.Path);
                if(p.Lost||!paths.Contains(p.Path)) {p.Dispose();pads.RemoveAt(i);}
            }
            foreach(string path in paths) {
                if(faulted.Contains(path)){deviceIssue="HID · ↻";continue;}
                if(pads.Exists(delegate(Pad p){return p.Path==path;}))continue;
                try {pads.Add(new Pad(path));}
                catch(Win32Exception e){deviceIssue="HID "+e.NativeErrorCode;}
                catch(System.IO.IOException e){deviceIssue=e.Message;}
                catch(UnauthorizedAccessException){deviceIssue="HID 5";}
            }
        }
        internal static int Combine(int a,int b) {
            if(a<0)return b;
            if(b<0)return a;
            return Math.Max(a&255,b&255)|(Math.Max(a>>8,b>>8)<<8);
        }
        // The pad retains the effect. Periodic refreshes can repeatedly move the
        // actuators, especially if another application writes to the same pad.
        // Deduplicate attempts as well as successes. Only a user action can retry.
        internal static bool NeedWrite(Feel desired,int attempted,bool force) {
            return force || desired.Id!=attempted;
        }
        void Loop() {
            long now=Clock.ElapsedMilliseconds;
            bool rescan=Interlocked.Exchange(ref scan,0)!=0;
            if(rescan||now>=scanAt){
                scanAt=now+2000;
                try {Scan(rescan);} catch(Win32Exception ex){deviceIssue="HID "+ex.NativeErrorCode;}
            }
            Plan plan=request;
            if(now>=gameAt) {
                gameAt=now+750;
                game=Native.Running(plan.Rows,game);
            }
            now=Clock.ElapsedMilliseconds;
            var state=new Status{Game=game,Profile=plan.Pick(game,now),Error=deviceIssue};
            Feel wanted=state.Profile==null?Feel.Off:state.Profile.Effect;
            bool force=Interlocked.Exchange(ref reset,0)!=0;
            foreach(Pad pad in pads) {
                if(pad.Lost)continue;
                state.Count++;
                if(!pad.Bluetooth)state.Usb++;
                if(NeedWrite(wanted,pad.Attempted,(force&&wanted.Free)||(rescan&&pad.Error!=""))) {
                    if(pad.Send(wanted))writes++;
                }
                if(pad.Error!="")state.Error=pad.Error;
                else if(pad.Applied==wanted.Id)state.Sent++;
                state.Travel=Combine(state.Travel,pad.Travel);
            }
            state.Writes=writes;
            State=state;
        }
        void Work() {
            try {
                while(!quit) {
                    try {Loop();}
                    catch(Exception e) {
                        State=new Status{Error=e.GetType().Name};
                        foreach(Pad p in pads)if(p.Attempted!=0)p.Send(Feel.Off);
                        // Stay released until a new explicit request after an unexpected failure.
                        changed.WaitOne();
                    }
                    changed.WaitOne(55);
                }
            } finally {foreach(Pad pad in pads)pad.Dispose();}
        }
        public void Dispose() {
            quit=true;changed.Set();
            if((worker.ThreadState&System.Threading.ThreadState.Unstarted)!=0||worker.Join(1800))changed.Dispose();
        }
    }
}
