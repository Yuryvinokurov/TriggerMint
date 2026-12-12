using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TriggerMint {
    internal class Card:Panel {
        internal Card(int x,int y,int w,int h) {
            SetBounds(x,y,w,h);BackColor=Theme.Surface;DoubleBuffered=true;
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            e.Graphics.Clear(Theme.Bg);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Theme.Box(e.Graphics,BackColor,0,0,Width-1,Height-1,16);
        }
    }
    internal class ScreenForm:Form {
        internal readonly Catalog Data;
        protected string T(string ru,string en){return Data.Russian?ru:en;}
        protected ScreenForm(Catalog data,string title,int w,int h) {
            Data=data; Text=title; AutoScaleMode=AutoScaleMode.None; Font=Theme.Face(14,false);
            ClientSize=new Size(w,h); BackColor=Theme.Bg; ForeColor=Theme.Text;
            FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            DoubleBuffered=true;KeyPreview=true;
        }
        protected static Label Caption(Control c,string text,int x,int y,int w,int h,int size,Color color,bool bold=false) {
            var a=new Label{Text=text,AutoSize=false,AutoEllipsis=true,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,Font=Theme.Face(size,bold),ForeColor=color,BackColor=c.BackColor};
            a.SetBounds(x,y,w,h);c.Controls.Add(a);return a;
        }
        protected static Tile ButtonOn(Control c,string text,int x,int y,int w,int h,Action act) {
            Tile a=new Tile(text,x,y,w,h,act);c.Controls.Add(a);return a;
        }
        protected static TextBox Entry(Control c,int x,int y,int w,int max) {
            Panel p=new Panel{BackColor=Theme.Raised};
            p.SetBounds(x,y,w,34);c.Controls.Add(p);
            var box=new TextBox{BorderStyle=BorderStyle.None,ForeColor=Theme.Text,BackColor=Theme.Raised,
                Font=Theme.Face(15,false),MaxLength=max};
            box.SetBounds(9,6,w-18,24);p.Controls.Add(box);return box;
        }
    }

    internal sealed class Editor:ScreenForm {
        readonly TextBox name,exe;
        readonly Label error;
        readonly CheckBox preferred;
        readonly int index;
        readonly Feel effect;
        internal Editor(Catalog data,bool edit,bool clone):base(data,"TriggerMint",476,340) {
            StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;ShowInTaskbar=false;
            Profile original=data.Current;
            index=edit?data.Selected:-1;
            effect=edit||clone?original.Effect:new Feel(2,4,3);
            Text=edit?T("Изменить пресет","Edit preset"):T("Новый пресет","New preset");
            Caption(this,T("Название пресета","Preset name"),22,15,425,24,15,Theme.Text,true);
            name=Entry(this,24,44,427,52);name.AccessibleName=T("Название","Name");
            Caption(this,T("Файл игры","Game executable"),22,89,425,24,15,Theme.Text,true);
            exe=Entry(this,24,119,311,128);exe.AccessibleName=T("Файл игры","Game executable");
            ButtonOn(this,T("Обзор…","Browse…"),344,119,108,35,Choose);
            Caption(this,T("Только имя .exe, без папки и параметров запуска.","Use the game’s .exe name, without a path or arguments."),22,156,433,24,13,Theme.Muted);
            preferred=new CheckBox{Text=T("Использовать в «Авто» для этой игры","Use in Auto for this game"),ForeColor=Theme.Accent,Checked=!clone&&(!edit||original.Preferred)};
            preferred.SetBounds(24,190,430,27);Controls.Add(preferred);
            error=Caption(this,"",22,220,430,49,14,Theme.Warm);
            var cancel=ButtonOn(this,T("Отмена","Cancel"),200,278,114,40,delegate{DialogResult=DialogResult.Cancel;});
            var save=ButtonOn(this,T("Сохранить","Save"),322,278,130,40,Commit);save.Marked=true;
            AcceptButton=save;CancelButton=cancel;
            if(edit||clone) {
                name.Text=edit?original.Name:original.Name.Substring(0,Math.Min(43,original.Name.Length))+T(" · копия"," · copy");
                exe.Text=original.Exe;
            }
        }
        void Choose() {
            using(var picker=new OpenFileDialog{Filter="Windows (*.exe)|*.exe",CheckFileExists=true,
                RestoreDirectory=true,Multiselect=false,Title=T("Выбери файл игры","Choose the game executable")}) {
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                exe.Text=picker.SafeFileName;
                if(name.Text.Trim()=="")name.Text=Path.GetFileNameWithoutExtension(picker.SafeFileName);
            }
        }
        void Commit() {
            try {
                Data.Put(index,new Profile(name.Text.Trim(),exe.Text.Trim(),effect,preferred.Checked));
                DialogResult=DialogResult.OK;
            }catch(ArgumentException e) {
                error.Text=e.Message=="Duplicate"?T("Такое название уже есть.","That name is already in use."):
                    T("Введи название и имя файла, например Game.exe.","Enter a name and a filename such as Game.exe.");
            }
        }
    }

    internal sealed class PresetList:ListBox {
        readonly Font title=Theme.Face(15,true),detail=Theme.Face(13,false);
        internal PresetList() {
            DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=58;IntegralHeight=false;
            BorderStyle=BorderStyle.None;BackColor=Theme.Surface;ForeColor=Theme.Text;
            SetBounds(12,101,252,238);
        }
        protected override void OnDrawItem(DrawItemEventArgs e) {
            if(e.Index<0||e.Index>=Items.Count)return;
            var p=(Profile)Items[e.Index];
            bool selected=(e.State&DrawItemState.Selected)!=0;
            var r=e.Bounds;
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var b=new SolidBrush(BackColor))g.FillRectangle(b,r);
            if(selected) {
                Theme.Box(g,Color.FromArgb(29,63,64),0,r.Top+1,r.Width-2,54,10);
                Theme.Box(g,Theme.Accent,1,r.Top+13,3,29,1);
            }
            Theme.Word(g,p.Name,title,selected?Theme.Accent:Theme.Text,new Rectangle(13,r.Top+6,r.Width-26,21),TextFormatFlags.Left);
            Theme.Word(g,p.Exe,detail,Theme.Muted,new Rectangle(13,r.Top+28,r.Width-78,21),TextFormatFlags.Left);
            if(p.Preferred)Theme.Word(g,"AUTO",detail,Theme.Accent,new Rectangle(r.Width-59,r.Top+28,46,21),TextFormatFlags.Right);
            if(Focused&&ShowFocusCues)e.DrawFocusRectangle();
        }
        protected override void Dispose(bool disposing) {
            if(disposing){title.Dispose();detail.Dispose();}
            base.Dispose(disposing);
        }
    }
}
