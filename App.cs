using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Threading;

[assembly: AssemblyTitle("TriggerMint")]
[assembly: AssemblyProduct("TriggerMint")]
[assembly: AssemblyDescription("Offline adaptive trigger presets for DualSense")]
[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyFileVersion("2.0.1.0")]
[assembly: AssemblyCopyright("Copyright 2026 Yuryvinokurov")]

namespace TriggerMint {
    internal sealed class Dashboard:ScreenForm {
        readonly string file;
        readonly Engine engine=new Engine();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=80};
        readonly System.Windows.Forms.Timer flush=new System.Windows.Forms.Timer{Interval=360};
        readonly ToolTip tip=new ToolTip();
        readonly Tile[] modes=new Tile[3];
        readonly Scale[] sliders=new Scale[3];
        readonly Label[] values=new Label[3],travel=new Label[2];
        readonly Meter[] bars=new Meter[2];
        Tile auto,edit,remove,clone,add,test;
        Label device,header,sub,game,active,saved,signal;
        PresetList list;
        TextBox find;
        Label empty;
        Mode mode;
        long until;
        bool refreshing,dirty,recovered;
        internal Dashboard(Catalog data,string path,bool recovery,bool live=true):base(data,"TriggerMint  ·  DualSense",910,592) {
            file=path;recovered=recovery;
            mode=data.Off?Mode.Off:Mode.Auto;
            timer.Tick+=delegate{UpdateStatus(engine.State);};
            flush.Tick+=delegate{SaveNow();};
            Build();
            if(live)Shown+=delegate{engine.Start();timer.Start();};
            KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Escape && until!=0) {until=0;Submit(false);e.Handled=true;}
                if(e.Control&&e.KeyCode==Keys.F){find.Focus();e.SuppressKeyPress=true;}
                if(e.Control&&e.KeyCode==Keys.N&&add.Enabled){Edit(false,false);e.SuppressKeyPress=true;}
            };
        }
        void Build() {
            SuspendLayout();
            tip.RemoveAll();
            while(Controls.Count>0)Controls[0].Dispose();
            var icon=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom};
            icon.SetBounds(18,19,46,46);Controls.Add(icon);
            Caption(this,"TriggerMint",72,11,190,35,26,Theme.Text,true);
            device=Caption(this,"",73,46,275,24,14,Theme.Muted);
            for(int i=0;i<3;i++) {
                int n=i;
                modes[i]=ButtonOn(this,new[]{T("Авто","Auto"),T("Вручную","Manual"),T("Выкл.","Off")}[i],
                    405+113*i,23,106,40,delegate{SelectMode((Mode)n);});
                tip.SetToolTip(modes[i],new[]{T("По имени процесса игры","Match the running game"),
                    T("Включить выбранный пресет сразу","Apply the selected preset now"),T("Снять сопротивление","Release both triggers")}[i]);
            }
            ButtonOn(this,T("EN","RU"),756,23,57,40,delegate{
                Data.Russian=!Data.Russian;Build();QueueSave();
            });
            var scan=ButtonOn(this,"↻",821,23,69,40,engine.Rescan);scan.Font=Theme.Face(23,false);
            scan.AccessibleName=T("Найти контроллер","Rescan devices");tip.SetToolTip(scan,scan.AccessibleName);
            Card library=new Card(20,86,276,425);Controls.Add(library);
            Caption(library,T("Пресеты","Presets"),17,13,143,32,21,Theme.Text,true);
            add=ButtonOn(library,T("+  Новый","+  New"),164,12,96,34,delegate{Edit(false,false);});
            Caption(library,T("Поиск","Search"),14,55,61,34,14,Theme.Muted);
            find=Entry(library,77,56,183,128);find.AccessibleName=T("Поиск по названию или файлу","Search name or executable");
            tip.SetToolTip(find,find.AccessibleName+"   Ctrl+F");
            list=new PresetList{AccessibleName=T("Пресеты игр","Game presets")};library.Controls.Add(list);
            empty=Caption(library,T("Нет совпадений","No matches"),16,103,238,38,15,Theme.Muted);
            empty.Visible=false;
            find.TextChanged+=delegate{RefreshList();};
            list.SelectedIndexChanged+=delegate{
                if(refreshing||list.SelectedIndex<0)return;
                Data.Selected=Data.Rows.IndexOf((Profile)list.SelectedItem);
                until=0;LoadSelection();Submit(false);QueueSave();
            };
            clone=ButtonOn(library,T("Копия","Copy"),14,366,75,38,delegate{Edit(false,true);});
            edit=ButtonOn(library,T("Правка","Edit"),94,366,80,38,delegate{Edit(true,false);});
            remove=ButtonOn(library,T("Удалить","Delete"),179,366,84,38,Remove);
            Card main=new Card(310,86,580,425);Controls.Add(main);
            header=Caption(main,"",19,12,377,33,23,Theme.Text,true);
            sub=Caption(main,"",20,46,373,22,14,Theme.Muted);
            auto=ButtonOn(main,"",402,19,157,37,delegate{Data.Prefer(Data.Selected);Changed();});
            string[] names={T("L2   Сопротивление","L2   Resistance"),T("R2   Сила упора","R2   Resistance"),T("R2   Начало упора","R2   Start zone")};
            for(int i=0;i<3;i++) {
                int y=79+62*i;
                Caption(main,names[i],20,y,403,24,15,Theme.Text,true);
                values[i]=Caption(main,"",425,y,131,24,15,Theme.Accent,true);
                values[i].TextAlign=ContentAlignment.MiddleRight;
                sliders[i]=new Scale(names[i],15,y+25,548,i==2?2:0,i==1?7:6);main.Controls.Add(sliders[i]);
                sliders[i].Changed=Slide;
                sliders[i].MouseCaptureChanged+=delegate(object source,EventArgs args){
                    if(!((Scale)source).Capture)Submit(false);
                };
            }
            for(int i=0;i<2;i++) {
                int x=20+278*i;
                Caption(main,i==0?T("Ход L2","L2 travel"):T("Ход R2","R2 travel"),x,275,140,25,14,Theme.Muted);
                travel[i]=Caption(main,"",x+155,275,100,25,14,Theme.Text,true);
                travel[i].TextAlign=ContentAlignment.MiddleRight;
                bars[i]=new Meter(x+3,305,253);main.Controls.Add(bars[i]);
            }
            test=ButtonOn(main,"",21,340,213,43,Preview);
            ButtonOn(main,T("Сброс","Reset"),243,340,107,43,Reset);
            saved=Caption(main,recovered?T("Проверь настройки","Review settings"):T("Автосохранение","Autosave"),355,343,201,33,14,recovered?Theme.Warm:Theme.Muted);
            saved.TextAlign=ContentAlignment.MiddleRight;
            signal=Caption(main,"",20,388,540,24,13,Theme.Muted);
            game=Caption(this,"",20,519,423,25,15,Theme.Text,true);
            active=Caption(this,"",447,519,443,25,15,Theme.Accent,true);
            Caption(this,T("Сверни окно для игры. При закрытии сопротивление снимается.","Minimize to keep playing. Closing the window releases the triggers."),20,549,762,24,14,Theme.Muted);
            var v=Caption(this,"v2.0.1",804,549,84,24,13,Theme.Muted);v.TextAlign=ContentAlignment.MiddleRight;
            RefreshList();LoadSelection();Submit(false);
            ResumeLayout(true);
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            if(recovered)MessageBox.Show(this,T("Настройки повреждены. Загружена резервная копия или исходные пресеты. Проверь их перед игрой.","Could not load preferences. Check the restored backup or default presets before playing."),"TriggerMint",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        void RefreshList() {
            refreshing=true;list.BeginUpdate();list.Items.Clear();
            string query=find.Text.Trim();
            foreach(Profile p in Data.Rows)
                if(p.ToString().IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)list.Items.Add(p);
            list.SelectedItem=Data.Current;
            list.EndUpdate();refreshing=false;
            list.AccessibleDescription=list.Items.Count.ToString();
            list.Visible=list.Items.Count>0;
            empty.Visible=list.Items.Count==0;
        }
        void LoadSelection() {
            Profile p=Data.Current;
            header.Text=p.Name;sub.Text=p.Exe;tip.SetToolTip(header,p.Name);tip.SetToolTip(sub,p.Exe);
            auto.Text=p.Preferred?T("✓  Для «Авто»","✓  Auto default"):T("Для «Авто»","Set for Auto");
            auto.AccessibleName=auto.Text;
            tip.SetToolTip(auto,T("Назначить для автоопределения игры","Use this preset when the game is detected"));
            add.Enabled=clone.Enabled=Data.Rows.Count<Catalog.Limit;
            edit.Enabled=remove.Enabled=Data.Selected>=2;
            Feel f=p.Effect;
            sliders[0].Value=f.L;sliders[1].Value=f.R;sliders[2].Value=f.Start;
            ShowValues();
        }
        void ShowValues() {
            Feel f=Data.Current.Effect;
            values[0].Text=f.L==0?T("Выкл.","Off"):f.L+" / 6";
            values[1].Text=f.R==0?T("Выкл.","Off"):f.R+" / 7";
            values[2].Text=T("Зона ","Zone ")+f.Start;
        }
        void Slide() {
            Profile p=Data.Current;
            var f=new Feel(sliders[0].Value,sliders[1].Value,sliders[2].Value);
            Data.Rows[Data.Selected]=p.With(f,p.Preferred);
            ShowValues();RefreshList();
            // While dragging, update the display only. Commit once on release.
            if(!sliders[0].Capture&&!sliders[1].Capture&&!sliders[2].Capture)Submit(false);
            QueueSave();
        }
        void Reset() {
            Data.Rows[Data.Selected]=Data.Current.With(Data.Selected==0?Feel.West:
                Data.Selected==1?Feel.Hit:new Feel(2,4,3),Data.Current.Preferred);
            Changed();
        }
        void Edit(bool editing,bool copy) {
            until=0;Submit(false);
            using(var editor=new Editor(Data,editing,copy))
                if(editor.ShowDialog(this)==DialogResult.OK)Changed();
        }
        void Remove() {
            if(Data.Selected<2)return;
            if(MessageBox.Show(this,T("Удалить пресет «","Delete preset “")+Data.Current.Name+T("»?","”?"),"TriggerMint",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Data.Remove(Data.Selected);
            if(mode==Mode.Manual){mode=Mode.Off;Data.Off=true;}
            Changed();
        }
        void Changed() {
            until=0;find.Clear();RefreshList();LoadSelection();Submit(false);QueueSave();
        }
        void SelectMode(Mode m) {
            mode=m;Data.Off=m==Mode.Off;until=0;Submit(Data.Off);QueueSave();
        }
        void Preview() {
            until=until>engine.Clock.ElapsedMilliseconds?0:engine.Clock.ElapsedMilliseconds+25000;
            Submit(false);
        }
        void Submit(bool force) {
            engine.Set(new Plan(Data,mode,until),force);
            for(int i=0;i<3;i++)modes[i].Marked=(int)mode==i;
            UpdateStatus(engine.State);
        }
        void QueueSave() {
            dirty=true;flush.Stop();flush.Start();
            saved.Text=T("Сохраняю…","Saving…");
        }
        void SaveNow() {
            flush.Stop();
            if(!dirty)return;
            dirty=!Data.Save(file,recovered);
            if(!dirty)recovered=false;
            saved.Text=dirty?T("Не сохранено","Save failed"):T("Сохранено","Saved");
            saved.ForeColor=dirty?Theme.Warm:Theme.Muted;
        }
        internal void UpdateStatus(Status state) {
            int left=(int)Math.Max(0,(until-engine.Clock.ElapsedMilliseconds+999)/1000);
            if(left==0)until=0;
            device.Text=state.Count==0?T("Подключи DualSense","Connect a DualSense"):
                state.Count==1?"DualSense   ·   "+(state.Usb==1?"USB":"Bluetooth"):
                "DualSense × "+state.Count+"   ·   USB "+state.Usb+"   BT "+(state.Count-state.Usb);
            device.ForeColor=state.Count==0?Theme.Warm:Theme.Accent;
            test.Enabled=state.Count>0||left>0;
            test.Marked=test.Enabled;
            string label=left>0?T("Стоп  ·  ","Stop  ·  ")+left+T(" с"," s"):T("Тест  ·  25 с","Test  ·  25 s");
            if(test.Text!=label){test.Text=label;test.AccessibleName=label;}
            for(int i=0;i<2;i++) {
                int value=state.Travel<0?-1:(state.Travel>>(8*i))&255;
                bars[i].Value=value;
                travel[i].Text=value<0?"—":Math.Round(value*100/255.0)+"%";
            }
            game.Text=state.Game==null?T("Список игр недоступен","Game list unavailable"):
                state.Game==""?T("Игра из списка не запущена","No matching game running"):T("Игра   ·   ","Game   ·   ")+state.Game;
            bool ready=state.Count>0&&state.Sent==state.Count;
            active.Text=state.Profile==null?(mode==Mode.Off?T("Выкл.","Off"):T("Авто   ·   Ожидание игры","Auto   ·   Waiting for a game")):
                (left>0?T("Тест","Test"):mode==Mode.Manual?T("Вручную","Manual"):T("Авто","Auto"))+"   ·   "+state.Profile.Name;
            if(!ready&&state.Profile!=null)active.Text=T("Ожидает   ·   ","Pending   ·   ")+state.Profile.Name;
            active.ForeColor=ready?Theme.Accent:Theme.Muted;
            signal.ForeColor=state.Error!=""?Theme.Warm:Theme.Muted;
            signal.Text=state.Error!=""?state.Error+T("   ·   Проверь доступ к геймпаду","   ·   Check controller access"):
                state.Count==0?T("Для теста подключи геймпад. Пресеты можно менять без него.","Connect a controller to test. You can edit presets offline."):
                (state.Profile==null||state.Profile.Effect.Free?T("Без сопротивления","No resistance set"):T("Команда отправлена","Command sent"))+
                "   ·   HID × "+state.Writes+(left>0?T("   ·   Esc — завершить тест","   ·   Esc ends the test"):"");
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            SaveNow();
            if(dirty&&MessageBox.Show(this,T("Не удалось сохранить. Выйти без сохранения?","Save failed. Exit without saving?"),
                "TriggerMint",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing&&!IsDisposed){timer.Dispose();flush.Dispose();tip.Dispose();engine.Dispose();}
            base.Dispose(disposing);
        }
    }
    internal static class Program {
        [STAThread] static void Main() {
            bool first;
            using(var guard=new Mutex(true,@"Local\OfflinePad_Y_1A19",out first)) {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                if(!first){MessageBox.Show("TriggerMint / OfflinePad is already running.\nУже запущен TriggerMint или OfflinePad.","TriggerMint");return;}
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TriggerMint","profiles.tsv");
                bool recovery;
                Catalog data=Catalog.Load(path,out recovery);
                using(var window=new Dashboard(data,path,recovery))Application.Run(window);
            }
        }
    }
}
