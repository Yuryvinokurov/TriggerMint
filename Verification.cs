using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;

namespace TriggerMint {
    // Only compiled into Verify.exe. UI rendering never starts the HID worker.
    internal static class Verification {
        static int passed;
        static void Check(bool ok,string name) {
            if(!ok)throw new Exception(name);
            passed++;
        }
        static void Reject(Action a,string name) {
            try {a();}catch(ArgumentException){passed++;return;}
            throw new Exception(name);
        }
        static void Choices(string path) {
            Catalog c=new Catalog();
            Profile[] p=c.Rows.ToArray();
            var g=new GamePicker(p,"");
            foreach(string item in new[]{"Launcher.exe","notRDR2.exe","rdr2.exe.bak","Game.exe","HITMAN.exe"})g.See(item,false);
            Check(g.Result=="","Exact filenames");
            g.See("hitman3.EXE",false);Check(g.Result=="hitman3.EXE","Ignore case");
            g.See("RDR2.exe",false);Check(g.Result=="RDR2.exe","Stable order");
            g=new GamePicker(p,"HITMAN3.exe");g.See("HITMAN3.exe",false);g.See("RDR2.exe",false);
            Check(g.Result=="HITMAN3.exe","Retain last");
            g.See("RDR2.exe",true);Check(g.Result=="RDR2.exe","Foreground");
            var auto=new Plan(c,Mode.Auto,0);
            Check(auto.Pick("",1)==null&&auto.Pick(null,2)==null,"Idle and unavailable");
            Check(auto.Pick("rdr2.exe",1)==p[0]&&auto.Pick("hitman3.exe",1)==p[1],"Bundled games");
            Check(auto.Pick("Launcher.exe",3)==null,"Game exit");
            Check(new Plan(c,Mode.Manual,0).Pick("",2)==p[0],"Manual");
            Check(new Plan(c,Mode.Off,0).Pick("RDR2.exe",100)==null,"Off");
            foreach(Mode m in Enum.GetValues(typeof(Mode))) {
                var preview=new Plan(c,m,25000);
                Check(preview.Pick("hitman3.exe",24999)==p[0]&&preview.Pick("hitman3.exe",25000)==new Plan(c,m,0).Pick("hitman3.exe",0),"End of timed test");
            }
            c.Put(-1,new Profile("Вариант 2","rdr2.exe",new Feel(0,0,6),false));
            Check(!c.Current.Preferred&&c.Rows[0].Preferred,"Secondary");
            c.Prefer(2);Check(c.Current.Preferred&&!c.Rows[0].Preferred,"Switch auto");
            Check(auto.Pick("RDR2.exe",1)==p[0],"No shared mutable plan");
            Check(new Plan(c,Mode.Auto,0).Pick("RDR2.exe",1)==c.Current,"Selected default");
            c.Russian=true;c.Off=true;
            Check(c.Save(path,false),"First save");
            bool warn;
            c=Catalog.Load(path,out warn);
            Check(!warn&&c.Russian&&c.Off&&c.Current.Name=="Вариант 2"&&c.Current.Effect.Start==6&&c.Current.Effect.Free,"Round trip");
            c.Put(2,new Profile("Новая игра","Другая игра.exe",Feel.Hit,false));
            Check(c.Current.Preferred&&c.Rows[0].Preferred,"Rename repairs defaults");
            Check(c.Save(path,false),"Replace");
            c.Remove(2);Check(c.Rows.Count==2,"Remove");
            Reject(delegate{c.Remove(0);},"Protected");
            Reject(delegate{c.Put(-1,new Profile("hitman","xx.exe",Feel.Hit,true));},"Duplicate");
            foreach(string s in new[]{"","x",".exe","c:\\d\\a.exe","*.exe","x.bat","a.exe -silent","x\t.exe","a/b.exe","x\u202e.exe","a\n.exe",new string('x',129)+".exe"})
                Reject(delegate{new Profile("Test",s,Feel.Hit,true);},"Reject "+s);
            File.WriteAllText(path,"broken");
            c=Catalog.Load(path,out warn);
            Check(warn&&c.Current.Name=="Вариант 2","Backup");
            Check(c.Save(path,true)&&Directory.GetFiles(Path.GetDirectoryName(path),"*.bad").Length==1,"Keep malformed file");
            File.WriteAllText(path+".bak","bad");
            string real=File.ReadAllText(path);
            foreach(string bad in new[]{real.Replace("006","996"),real.Replace("TM2","TM5"),real.Replace("RDR2.exe","x.exe"),
                    real.Replace("006\t1","006\t0"),real+"\n",new string('x',262145)}) {
                File.WriteAllText(path,bad); var reset=Catalog.Load(path,out warn);
                Check(warn&&reset.Off&&reset.Rows.Count==2,"Corrupt data fallback");
            }
            Check(!c.Save(Path.Combine(path,"no.tsv"),false),"Save failure");
            var local=new Catalog();
            local.Put(-1,new Profile("Live process",Path.GetFileName(Assembly.GetExecutingAssembly().Location),Feel.Hit,true));
            Check(Native.Running(new[]{local.Current},"")==local.Current.Exe,"Windows process enumeration");
            for(int i=3;i<Catalog.Limit;i++)local.Put(-1,new Profile("Sample "+i,"Sample "+i+".exe",Feel.Hit,true));
            Reject(delegate{local.Put(-1,new Profile("over","x.exe",Feel.West,true));},"Limit");
            Check(local.Save(path,true)&&Catalog.Load(path,out warn).Rows.Count==Catalog.Limit&&!warn,"Full list");
            Check(Engine.Combine(0x20ff,0xffff)==65535&&Engine.Combine(0x80ff,0xff01)==65535&&Engine.Combine(-1,65535)==65535,"Two pads");
            Check(!Engine.NeedWrite(Feel.Off,0,false)&&Engine.NeedWrite(Feel.Off,0,true),"Idle / forced reset");
            Check(Engine.NeedWrite(Feel.West,0,false)&&Engine.NeedWrite(Feel.Off,254,false),"Connect and release");
            Check(!Engine.NeedWrite(Feel.Hit,143,false)&&Engine.NeedWrite(Feel.Hit,143,true),"No retries without a request");
            Check(!Engine.NeedWrite(new Feel(2,0,6),new Feel(2,0,2).Id,false),"Unused R2 zone");
            int attempted=0,writes=0;
            foreach(Feel desired in new[]{Feel.Off,Feel.West,Feel.West,Feel.Hit,Feel.Off}) {
                for(int tick=0;tick<20000;tick++) {
                    if(!Engine.NeedWrite(desired,attempted,false))continue;
                    writes++;attempted=desired.Id;
                }
            }
            Check(writes==3&&attempted==0,"100000 iterations, exactly two profile changes and one release");
            Console.WriteLine("PASS 100000 iterations, 3 transitions and zero repeated commands.");
        }
        static void Inspect(Control root) {
            foreach(Control c in root.Controls) {
                if(!c.Visible)continue;
                Check(c.Left>=0&&c.Top>=0&&c.Right<=root.ClientSize.Width&&c.Bottom<=root.ClientSize.Height,"Bounds "+c.Text);
                if(c is Tile)Check(TextRenderer.MeasureText(c.Text,c.Font).Width<=c.Width,"Tile overflow "+c.Text);
                foreach(Control other in root.Controls)if(other.Visible&&other!=c)Check(!c.Bounds.IntersectsWith(other.Bounds),"Overlap "+c.Text+" / "+other.Text);
                Inspect(c);
            }
        }
        static void Render(Form form,string name) {
            // Render the live control tree without displaying a window or activating a profile.
            form.ShowInTaskbar=false;
            form.StartPosition=FormStartPosition.Manual;
            form.Location=new Point(-5000,-5000);
            form.Show();Application.DoEvents();form.Refresh();
            using(var bmp=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));
                Inspect(form);
                int border=(form.Width-form.ClientSize.Width)/2;
                using(Bitmap client=bmp.Clone(new Rectangle(border,form.Height-form.ClientSize.Height-border,form.ClientSize.Width,form.ClientSize.Height),bmp.PixelFormat))
                    client.Save(Path.Combine("bin",name+".png"),ImageFormat.Png);
            }
        }
        static IEnumerable<Control> Tree(Control c) {
            foreach(Control child in c.Controls) {
                yield return child;
                foreach(Control nested in Tree(child))yield return nested;
            }
        }
        static Tile FindButton(Form f,string label) {return Tree(f).OfType<Tile>().Single(x=>x.Text==label);}
        static void Interact(string path) {
            var c=new Catalog{Russian=false};
            using(var f=new Dashboard(c,path,false,false)) {
                Render(f,"waiting");
                var search=Tree(f).OfType<TextBox>().Single();
                var list=Tree(f).OfType<PresetList>().Single();
                search.Text="unused";Check(!list.Visible&&c.Selected==0,"No matches");
                Inspect(f);
                search.Text="hITmAn3";Check(list.Items.Count==1,"Search by executable");
                list.SelectedIndex=0;Check(c.Selected==1,"Selection");
                search.Clear();
                FindButton(f,"Off").PerformClick();Check(c.Off,"Off control");
                FindButton(f,"Manual").PerformClick();Check(!c.Off,"Manual control");
                FindButton(f,"Auto").PerformClick();Check(FindButton(f,"Auto").Marked,"Auto control");
                FindButton(f,"RU").PerformClick();Check(c.Russian,"Language switch");
                FindButton(f,"EN").PerformClick();Check(!c.Russian,"Language restore");
                var slider=Tree(f).OfType<Scale>().First();
                slider.Value=5;slider.Changed();
                Check(c.Current.Effect.L==5,"Adjust slider");
                FindButton(f,"Reset").PerformClick();Check(c.Current.Effect.Id==Feel.Hit.Id,"Factory reset");
                Check(!FindButton(f,"Test  ·  25 s").Enabled,"Disconnected test");
                f.Close();
                bool warning;
                Check(Catalog.Load(path,out warning).Selected==1&&!warning,"Save on close");
            }
            using(var editor=new Editor(c,false,false)) {
                Render(editor,"add");
                var inputs=Tree(editor).OfType<TextBox>().ToArray();
                inputs[0].Text="Third"; inputs[1].Text="bad";
                FindButton(editor,"Save").PerformClick();Check(c.Rows.Count==2,"Bad input");
                inputs[1].Text="Example.exe";FindButton(editor,"Save").PerformClick();
                Check(c.Rows.Count==3&&c.Current.Matches("example.EXE"),"Create");
            }
            using(var editor=new Editor(c,false,true)) {
                Render(editor,"copy");
                FindButton(editor,"Save").PerformClick();
                Check(c.Rows.Count==4&&!c.Current.Preferred,"Clone");
            }
            using(var editor=new Editor(c,true,false)) {
                Render(editor,"edit");
                Tree(editor).OfType<TextBox>().First().Text="Renamed";
                FindButton(editor,"Save").PerformClick();
                Check(c.Current.Name=="Renamed","Edit");
            }
            using(var f=new Dashboard(c,path,false,false)) {
                Render(f,"custom");
                FindButton(f,"Set for Auto").PerformClick();
                Check(c.Current.Preferred&&!c.Rows[2].Preferred,"New default");
                f.Close();
            }
        }
        static void Visual(string path) {
            foreach(bool ru in new[]{false,true}) {
                var c=new Catalog{Russian=ru};
                string lang=ru?"ru":"en";
                using(var f=new Dashboard(c,path,false,false)) {
                    f.UpdateStatus(new Status{Count=1,Sent=1,Usb=1,Travel=0xb657,Profile=c.Current,Game="RDR2.exe",Writes=8});
                    Render(f,"preview-"+lang);
                }
                using(var editor=new Editor(c,false,true))Render(editor,"create-"+lang);
                for(int i=0;i<10;i++)c.Put(-1,new Profile(new string('W',50)+i,new string('X',114)+i+".exe",Feel.Hit,true));
                using(var f=new Dashboard(c,path,false,false))Render(f,"long-"+lang);
            }
        }
        [STAThread] static int Main(string[] args) {
            string folder=Path.Combine(Path.GetTempPath(),"TriggerMint-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                string path=Path.Combine(folder,"test.tsv");
                Checks.SelfTest();Choices(path);Visual(path);Interact(Path.Combine(folder,"ui.tsv"));
                Console.WriteLine("PASS "+passed+" additional checks including layout bounds and overlaps, profiles, persistence and Windows processes.");
                if(args.Length==1&&args[0]=="--probe") {
                    foreach(string pathHid in Native.Find())using(Pad pad=new Pad(pathHid)){
                        Thread.Sleep(500);
                        Console.WriteLine("Bluetooth="+pad.Bluetooth+", valid input="+(pad.Travel>=0)+", writes="+pad.Writes);
                    }
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally {foreach(string f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}
        }
    }
}
