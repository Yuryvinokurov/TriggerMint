using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace TriggerMint {
    internal static class Theme {
        internal static readonly Color Bg=Color.FromArgb(13,18,24), Surface=Color.FromArgb(24,33,43),
            Raised=Color.FromArgb(40,54,67), Accent=Color.FromArgb(100,239,195), Text=Color.FromArgb(242,246,253),
            Muted=Color.FromArgb(178,192,212), Warm=Color.FromArgb(255,186,118);
        internal static Font Face(float size,bool strong) {
            return new Font(strong?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);
        }
        internal static void Box(Graphics g,Color color,int x,int y,int w,int h,int radius){
            if(w<=0||h<=0)return;
            int d=Math.Max(1,Math.Min(2*radius,Math.Min(w,h)));
            using(GraphicsPath path=new GraphicsPath())
            using(SolidBrush b=new SolidBrush(color)) {
                path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();g.FillPath(b,path);
            }
        }
        internal static void Word(Graphics g,string value,Font font,Color color,Rectangle rect,TextFormatFlags align) {
            TextRenderer.DrawText(g,value,font,rect,color,align|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        }
    }
    internal sealed class Tile:Button {
        bool hot,marked;
        internal bool Marked {get{return marked;}set{if(marked!=value){marked=value;Invalidate();}}}
        internal Tile(string title, int x,int y,int width,int h,Action act) {
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            Text=title; AccessibleName=title; Font=Theme.Face(15,true);Cursor=Cursors.Hand;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            SetBounds(x,y,width,h);
            Click+=delegate{act();};
        }
        protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
            Color fill=!Enabled?Theme.Surface:Marked?Theme.Accent:Theme.Raised;
            if(hot && Enabled)fill=ControlPaint.Light(fill,0.075f);
            Theme.Box(g,fill,0,0,Width-1,Height-1,9);
            Theme.Word(g,Text,Font,!Enabled?Theme.Muted:Marked?Theme.Bg:Theme.Text,ClientRectangle,TextFormatFlags.HorizontalCenter);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-11,Height-11));
        }
    }
    internal sealed class Scale:Control {
        readonly int min,max;
        int pos;
        internal Action Changed;
        internal int Value {get{return pos;}set{pos=Math.Max(min,Math.Min(value,max)); AccessibleDescription=pos+" / "+max; Invalidate();}}
        internal Scale(string name,int x,int y,int width,int low,int high) {
            SetStyle(ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            BackColor=Theme.Surface;AccessibleName=name;AccessibleRole=AccessibleRole.Slider;
            min=low;max=high;pos=min;TabStop=true; Cursor=Cursors.Hand;
            SetBounds(x,y,width,34);
        }
        void Adjust(int next) {
            int before=pos;Value=next;
            if(before!=pos && Changed!=null)Changed();
        }
        protected override bool IsInputKey(Keys k){
            return k==Keys.Home||k==Keys.End||k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            if(e.KeyCode==Keys.Home)Adjust(min);
            if(e.KeyCode==Keys.End)Adjust(max);
            if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Down) Adjust(pos-1);
            if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Up)Adjust(pos+1);
            base.OnKeyDown(e);
        }
        void MoveTo(int x){ Adjust(min+(int)Math.Round((x-10)*(max-min)/(double)(Width-20))); }
        protected override void OnMouseDown(MouseEventArgs e) {if(e.Button==MouseButtons.Left){Focus();Capture=true;MoveTo(e.X);}}
        protected override void OnMouseMove(MouseEventArgs e) {if(Capture&&e.Button==MouseButtons.Left)MoveTo(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            int loc=10+(pos-min)*(Width-20)/(max-min);
            Theme.Box(g,Theme.Raised,10,14,Width-20,6,3);
            Theme.Box(g,Theme.Accent,10,14,loc-10,6,3);
            using(SolidBrush brush=new SolidBrush(Theme.Muted))
                for(int i=1;i<max-min;i++)g.FillEllipse(brush,9+i*(Width-20)/(max-min),16,2,2);
            using(SolidBrush brush=new SolidBrush(Theme.Accent))g.FillEllipse(brush,loc-9,8,18,18);
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    internal sealed class Meter:Control {
        int val=-1;
        internal int Value {set{if(val!=value){val=value;Invalidate();}}}
        internal Meter(int x,int y,int width){
            SetBounds(x,y,width,12);BackColor=Theme.Surface;DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            Theme.Box(g,Theme.Raised,0,1,Width,9,4);
            if(val>0)Theme.Box(g,Theme.Accent,0,1,Width*val/255,9,4);
        }
    }
}
