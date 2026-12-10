using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DolphinPanel
{
    static class DeckArt
    {
        public static GraphicsPath Round(RectangleF r,float radius)
        {
            float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        public static Bitmap Mark(int size)
        {
            var image=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(image))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size/32f,size/32f);
                using(var shape=Round(new RectangleF(.6f,.6f,30.8f,30.8f),7))
                using(var bg=new LinearGradientBrush(new Point(0,0),new Point(32,32),Color.FromArgb(29,73,121),Color.FromArgb(9,24,48)))g.FillPath(bg,shape);
                using(var orbit=new Pen(Color.FromArgb(110,65,184,245),.8f)){g.DrawArc(orbit,4,16,25,12,8,143);}
                using(var body=new GraphicsPath())
                {
                    body.AddBezier(6.8f,21.2f,9.3f,15.5f,13.6f,10.7f,20.4f,10.1f);
                    body.AddBezier(20.4f,10.1f,21.3f,8.6f,23.5f,8.3f,24.8f,9.4f);
                    body.AddBezier(24.8f,9.4f,25.7f,9.7f,26.5f,11f,28.8f,11.9f);
                    body.AddBezier(28.8f,11.9f,29.6f,12.4f,28.6f,13.4f,26.1f,13.7f);
                    body.AddBezier(26.1f,13.7f,23.8f,18.4f,20.5f,19.4f,16.3f,18.5f);
                    body.AddBezier(16.3f,18.5f,15.5f,20.2f,15.4f,22.1f,14.9f,23.1f);
                    body.AddBezier(14.9f,23.1f,12.9f,22.2f,12.7f,20.8f,13.3f,18.8f);
                    body.AddBezier(13.3f,18.8f,10.4f,19.5f,8.9f,21.9f,7.5f,24.1f);
                    body.AddBezier(7.5f,24.1f,8.3f,25.2f,8.5f,26.1f,8.2f,27.2f);
                    body.AddBezier(8.2f,27.2f,6.1f,27.1f,5.2f,25.8f,4.4f,24.8f);
                    body.AddBezier(4.4f,24.8f,3.1f,24.6f,2.3f,24f,1.7f,23f);
                    body.AddBezier(1.7f,23f,3f,21.6f,4.9f,21f,6.8f,21.2f);body.CloseFigure();
                    using(var gradient=new LinearGradientBrush(new Point(12,8),new Point(21,25),Color.FromArgb(229,251,255),Color.FromArgb(61,166,250)))g.FillPath(gradient,body);
                }
                using(var dorsal=new GraphicsPath())
                {
                    dorsal.AddBezier(13.4f,12.1f,14.4f,8.2f,16.1f,6.6f,18.8f,6.3f);
                    dorsal.AddBezier(18.8f,6.3f,18.3f,7.7f,18.7f,9.2f,20f,10.1f);dorsal.CloseFigure();
                    using(var b=new SolidBrush(Color.FromArgb(127,218,255)))g.FillPath(b,dorsal);
                }
                using(var fin=new GraphicsPath())
                {
                    fin.AddBezier(17.1f,15.5f,19.7f,15.2f,20.7f,17.3f,21.4f,19.7f);
                    fin.AddBezier(21.4f,19.7f,18.4f,19.9f,17.6f,18f,17.1f,15.5f);fin.CloseFigure();
                    using(var b=new SolidBrush(Color.FromArgb(38,117,207)))g.FillPath(b,fin);
                }
                using(var b=new SolidBrush(Color.FromArgb(7,36,62)))g.FillEllipse(b,23.1f,10.5f,.9f,.9f);
                using(var pen=new Pen(Color.FromArgb(155,229,255),.65f)){g.DrawArc(pen,10.5f,22.7f,17,5,5,150);}
                using(var b=new SolidBrush(Color.FromArgb(170,235,255)))g.FillEllipse(b,25.9f,22.5f,1.4f,1.4f);
            }
            return image;
        }
        public static void BuildAssets()
        {
            string assets=Path.Combine(Store.AppRoot,"Assets");Directory.CreateDirectory(assets);
            using(var image=Mark(1024))image.Save(Path.Combine(assets,"dolphin-deck.png"),ImageFormat.Png);
            int[] sizes={16,24,32,48,64,128,256};var blobs=new List<byte[]>();
            foreach(int size in sizes)using(var image=Mark(size))using(var stream=new MemoryStream()){image.Save(stream,ImageFormat.Png);blobs.Add(stream.ToArray());}
            using(var stream=System.IO.File.Create(Path.Combine(assets,"dolphin-deck.ico")))using(var writer=new BinaryWriter(stream))
            {
                writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(blobs[i].Length);writer.Write(offset);offset+=blobs[i].Length;}
                foreach(var blob in blobs)writer.Write(blob);
            }
        }
    }
    sealed class DeckCard : System.Windows.Forms.Panel
    {
        public Color Fill=PanelTheme.Window,Border=PanelTheme.Border;public bool Hero;
        public DeckCard(){DoubleBuffered=true;BackColor=PanelTheme.Window;SetStyle(ControlStyles.Opaque|ControlStyles.ResizeRedraw,true);}
        protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Fill);}
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Fill);
            using(var pen=new Pen(Border))e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,Width-1),Math.Max(0,Height-1));
            base.OnPaint(e);
        }
    }
    sealed class DeckButton : Button
    {
        public bool Primary,SelectedChip;bool over,pressed;
        public DeckButton(){FlatStyle=FlatStyle.Standard;Cursor=Cursors.Hand;UseVisualStyleBackColor=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(PanelTheme.ParentBackground(this));}
        protected override void OnPaint(PaintEventArgs e)
        {
            // Paint the entire surface: no transparent rounded corners or stale native pixels.
            e.Graphics.Clear(PanelTheme.ParentBackground(this));
            if(!PanelTheme.Dark)
            {
                var state=!Enabled?System.Windows.Forms.VisualStyles.PushButtonState.Disabled:pressed||SelectedChip?System.Windows.Forms.VisualStyles.PushButtonState.Pressed:over?System.Windows.Forms.VisualStyles.PushButtonState.Hot:System.Windows.Forms.VisualStyles.PushButtonState.Normal;
                ButtonRenderer.DrawButton(e.Graphics,ClientRectangle,Text,Font,Focused && ShowFocusCues,state);
                if(SelectedChip || Primary)ControlPaint.DrawBorder(e.Graphics,ClientRectangle,PanelTheme.Highlight,ButtonBorderStyle.Solid);
            }
            else
            {
                Color fill=pressed||SelectedChip?Color.FromArgb(60,60,60):over?Color.FromArgb(64,64,64):PanelTheme.Button;
                using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,ClientRectangle);
                ControlPaint.DrawBorder(e.Graphics,ClientRectangle,SelectedChip||Primary?PanelTheme.Highlight:PanelTheme.Border,ButtonBorderStyle.Solid);
                TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Enabled?PanelTheme.Text:PanelTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),PanelTheme.Text,fill);
            }
        }
    }
    static class ControllerStatus
    {
        [StructLayout(LayoutKind.Sequential)]struct State {public uint packet;public ushort buttons;public byte lt,rt;public short lx,ly,rx,ry;}
        [DllImport("xinput1_4.dll")]static extern uint XInputGetState(uint index,out State state);
        public static bool Connected(int index){try{State value;return XInputGetState((uint)index,out value)==0;}catch{return false;}}
        public static ushort Buttons(){try{State value;return XInputGetState(0,out value)==0?value.buttons:(ushort)0;}catch(DllNotFoundException){return 0;}}
    }
    public sealed partial class PanelForm
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr parameter,string text);
        FlowLayoutPanel eventStrip;DeckCard eventCard;PictureBox cover;Label eyebrow,visualLabel,controllerSummary;Label[] controllerLabels=new Label[4];
        Dictionary<string,Image> coverImages=new Dictionary<string,Image>();List<DeckButton> eventButtons=new List<DeckButton>();System.Windows.Forms.Panel tipPanel;
        float dashboardScale=1f;
        int DS(float value){return (int)Math.Round(value*dashboardScale);}
        void InitializeDashboard()
        {
            Text="Dolphin Control Panel";ClientSize=new Size(1200,850);MinimumSize=MaximumSize=Size;StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(10,16,26);ForeColor=Color.White;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
            string iconPath=Path.Combine(Store.AppRoot,"Assets","original-dolphin.ico");Icon=System.IO.File.Exists(iconPath)?new Icon(iconPath):SystemIcons.Application;
            var left=new System.Windows.Forms.Panel{BackColor=Color.FromArgb(15,23,35),Bounds=new Rectangle(0,0,282,850)};Controls.Add(left);
            var mark=new PictureBox{Bounds=new Rectangle(23,25,48,48),SizeMode=PictureBoxSizeMode.Zoom,Image=Icon.ToBitmap()};
            string logoPath=Path.Combine(Store.Root,"Dolphin-x64","Sys","Resources","dolphin_logo@2x.png");
            if(System.IO.File.Exists(logoPath))using(var original=Image.FromFile(logoPath)){mark.Image.Dispose();mark.Image=new Bitmap(original);}
            left.Controls.Add(mark);
            LabelAt(left,"Dolphin",83,30,180,40,20,Color.White).Font=new Font("Segoe UI Semibold",20);
            systems=ComboAt(left,18,76,246,30);systems.AccessibleName="Console system";systems.Items.AddRange(ConsoleNames);systems.SelectedIndex=0;
            var searchCard=Card(left,18,116,246,40,false);searchCard.Fill=Color.FromArgb(11,18,29);
            LabelAt(searchCard,"⌕",11,6,25,28,17,Color.FromArgb(126,147,172));
            search=new TextBox{Bounds=new Rectangle(43,10,188,24),BorderStyle=BorderStyle.None,BackColor=searchCard.Fill,ForeColor=Color.White,AccessibleName="Search games"};searchCard.Controls.Add(search);
            search.HandleCreated+=delegate{SendMessage(search.Handle,0x1501,new IntPtr(1),"Search games");};
            LabelAt(left,"LIBRARY",24,165,200,22,8,Color.FromArgb(118,141,167));
            library=new ListBox{Bounds=new Rectangle(10,195,262,469),BackColor=left.BackColor,ForeColor=Color.White,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=67,IntegralHeight=false};library.DrawItem+=DrawGame;left.Controls.Add(library);
            importButton=ButtonAt(left,"+ Import game",20,702,152,39,delegate{if(ExternalSystem)ChooseConsoleFolder(false);else ImportGameFile();},false);
            ButtonAt(left,"Refresh",180,702,82,39,async delegate{await Scan();},false);
            ButtonAt(left,"Parsec",20,753,152,39,delegate{OpenParsec();},false);
            updateButton=ButtonAt(left,"Updates",180,753,82,39,delegate{OpenDeckUpdater();},false);
            releaseStatus=LabelAt(left,"",20,672,244,25,9,PanelTheme.Muted);
            ButtonAt(left,"Connect Codex",20,807,133,29,async delegate{await ConnectMcp();},false);
            LabelAt(left,"Ctrl + Alt + D",166,812,110,23,8,Color.FromArgb(109,131,159));
            var hero=Card(this,306,23,868,198,true);
            eyebrow=LabelAt(hero,"WII  /  YOUR LIBRARY",25,19,620,22,8,Color.FromArgb(139,196,242));
            heading=LabelAt(hero,"Choose your next game",24,49,663,64,24,Color.White);heading.Font=new Font("Segoe UI Semibold",24);
            subtitle=LabelAt(hero,"",26,116,644,31,10,Color.FromArgb(166,190,217));
            runtimeLabel=LabelAt(hero,"Ready when you are",26,158,498,25,10,Color.FromArgb(133,217,206));
            soundButton=ButtonAt(hero,"Sound",538,151,126,32,delegate{OpenSportsSound();},false);soundButton.Visible=false;
            cover=new PictureBox{Bounds=new Rectangle(718,17,128,164),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};hero.Controls.Add(cover);
            eventCard=Card(this,306,240,868,130,false);
            modeLabel=LabelAt(eventCard,"1   PICK AN EVENT",24,17,420,23,9,Color.FromArgb(164,187,213));
            eventStrip=new FlowLayoutPanel{Bounds=new Rectangle(20,51,828,74),BackColor=Color.Transparent,WrapContents=true,Margin=Padding.Empty,Padding=Padding.Empty};eventCard.Controls.Add(eventStrip);
            mode=new ComboBox{Visible=false,DisplayMember="Title"};Controls.Add(mode);
            var howto=Card(this,306,388,868,195,false);
            LabelAt(howto,"2   YOUR CONTROLS",24,17,350,24,9,Color.FromArgb(164,187,213));
            tuningLabel=LabelAt(howto,"",468,18,373,25,9,Color.FromArgb(242,190,117));tuningLabel.TextAlign=ContentAlignment.MiddleRight;
            tipPanel=new System.Windows.Forms.Panel{Bounds=new Rectangle(23,54,819,65),BackColor=Color.Transparent};howto.Controls.Add(tipPanel);
            help=LabelAt(howto,"Pick a game to see your controls.",25,132,816,54,10,Color.FromArgb(180,196,216));
            var controllerCard=Card(this,306,601,868,100,false);
            LabelAt(controllerCard,"3   PLAYERS",24,15,150,22,9,Color.FromArgb(164,187,213));
            controllerSummary=LabelAt(controllerCard,"",180,15,658,22,9,Color.FromArgb(117,140,166));controllerSummary.TextAlign=ContentAlignment.MiddleRight;
            players=ComboAt(controllerCard,24,49,139,32);for(int i=1;i<=4;i++)players.Items.Add(i+" player"+(i==1?"":"s"));
            for(int i=0;i<4;i++)
            {
                devices[i]=ComboAt(controllerCard,185+i*161,52,148,31);for(int n=0;n<4;n++)devices[i].Items.Add("Xbox "+(n+1));
                controllerLabels[i]=LabelAt(controllerCard,"P"+(i+1),185+i*161,34,145,17,8,Color.FromArgb(136,156,180));
                devices[i].SelectedIndex=i;devices[i].SelectedIndexChanged+=async delegate{if(!loading)await SelectionChanged(false);};
            }
            var actions=Card(this,306,720,868,75,false);actions.Fill=Color.FromArgb(14,23,36);
            play=ButtonAt(actions,"Play game",19,14,284,47,async delegate{await Launch();},true);play.Font=new Font("Segoe UI Semibold",12);
            apply=ButtonAt(actions,"Save controls",316,14,177,47,async delegate{await Apply(true);},false);
            ButtonAt(actions,"Customize",506,14,162,47,delegate{Customize();},false);
            ButtonAt(actions,"Fun controls",681,14,168,47,delegate{OpenFunControls();},false);
            status=LabelAt(this,"",310,807,860,38,9,Color.FromArgb(137,198,237));
            layout=new ComboBox{Visible=false,DisplayMember="LayoutTitle"};foreach(Template t in Store.Templates)layout.Items.Add(t);Controls.Add(layout);
            visualLabel=new Label{Visible=false};Controls.Add(visualLabel);
            pin=new CheckBox{Visible=false,Checked=Store.State.AlwaysOnTop};Controls.Add(pin);TopMost=pin.Checked;
            pin.CheckedChanged+=delegate{TopMost=pin.Checked;Store.State.AlwaysOnTop=pin.Checked;Store.Save();};
            BuildConsolePage();
            systems.SelectedIndexChanged+=delegate{importButton.Text=ExternalSystem?"+ Game folder":"+ Import game";search.Clear();Filter();};
            search.TextChanged+=delegate{Filter();};library.SelectedIndexChanged+=GameSelected;
            library.DoubleClick+=async delegate{await PlaySelected();};
            library.KeyDown+=async delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await PlaySelected();}};
            mode.SelectedIndexChanged+=async delegate{if(!loading)await SelectionChanged(true);};
            players.SelectedIndexChanged+=async delegate{if(!loading)await SelectionChanged(false);};
            layout.SelectedIndexChanged+=async delegate{if(!loading)await LayoutChanged();};
            Shown+=async delegate{FitToScreen();RefreshShellShortcut();StartReleaseChecks();await Scan();};
            FormClosed+=delegate{if(releaseTimer!=null)releaseTimer.Dispose();Store.Save();foreach(var image in coverImages.Values.Where(i=>i!=null))image.Dispose();};
            poll=new System.Windows.Forms.Timer{Interval=1500};poll.Tick+=delegate{UpdateRuntime();};poll.Start();
            PanelTheme.Apply(this);
        }
        DeckCard Card(Control parent,int x,int y,int width,int height,bool hero){var card=new DeckCard{Bounds=new Rectangle(x,y,width,height),Hero=hero};parent.Controls.Add(card);return card;}
        void FitToScreen()
        {
            Rectangle area=Screen.FromControl(this).WorkingArea;
            float factor=Math.Min(1f,Math.Min((area.Width-32f)/Width,(area.Height-32f)/Height));
            if(factor<1f)
            {
                dashboardScale=factor;
                MinimumSize=Size.Empty;MaximumSize=Size.Empty;Scale(new SizeF(factor,factor));
                ScaleFonts(this,factor);library.ItemHeight=DS(67);MinimumSize=MaximumSize=Size;
            }
            Location=new Point(area.X+(area.Width-Width)/2,area.Y+(area.Height-Height)/2);
        }
        void ScaleFonts(Control control,float factor)
        {
            foreach(Control child in control.Controls){child.Font=new Font(child.Font.FontFamily,child.Font.Size*factor,child.Font.Style);ScaleFonts(child,factor);}
        }
        void DrawLibraryGame(DrawItemEventArgs e)
        {
            if(e.Index<0)return;var game=(Game)library.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;
            Rectangle r=new Rectangle(e.Bounds.X+DS(4),e.Bounds.Y+DS(2),e.Bounds.Width-DS(9),e.Bounds.Height-DS(5));
            using(var background=new SolidBrush(library.BackColor))e.Graphics.FillRectangle(background,e.Bounds);
            using(var brush=new SolidBrush(selected?PanelTheme.Highlight:library.BackColor))e.Graphics.FillRectangle(brush,r);
            Image image=Cover(game);
            float fit=Math.Min((float)DS(35)/image.Width,(float)DS(49)/image.Height);
            float w=image.Width*fit,h=image.Height*fit;
            e.Graphics.DrawImage(image,r.X+DS(12)+(DS(35)-w)/2,r.Y+DS(6)+(DS(49)-h)/2,w,h);
            var titleRect=new Rectangle(r.X+DS(59),r.Y+DS(10),r.Width-DS(69),DS(31));
            using(var font=new Font("Segoe UI Semibold",9*dashboardScale))TextRenderer.DrawText(e.Graphics,game.Title,font,titleRect,selected?PanelTheme.HighlightText:game.Missing?PanelTheme.Muted:PanelTheme.Text,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
            using(var font=new Font("Segoe UI",8*dashboardScale))TextRenderer.DrawText(e.Graphics,game.Missing?"Game file needed":game.IsSports?"Wii · event presets":game.Platform,font,new Rectangle(r.X+DS(59),r.Y+DS(43),r.Width-DS(69),DS(17)),selected?PanelTheme.HighlightText:PanelTheme.Muted,TextFormatFlags.EndEllipsis);
        }
        void RenderDashboard()
        {
            var game=Selected;if(game==null)return;cover.Image=Cover(game);
            soundButton.Visible=!game.Missing && game.Id.StartsWith("RSP");
            eyebrow.Text=game.Platform.ToUpperInvariant()+"   /   LIBRARY";
            subtitle.Text=game.Missing?"Import the game file to play":game.Id+"   ·   "+Path.GetExtension(game.Path).TrimStart('.').ToUpperInvariant();
            modeLabel.Text=game.IsSports?"1   PICK AN EVENT":"1   CONTROLLER LAYOUT";
            eventStrip.SuspendLayout();eventStrip.Controls.Clear();eventButtons.Clear();
            foreach(Template t in mode.Items)
            {
                Template captured=t;
                var chip=new DeckButton{Text=t.Title,Tag=t.Key,Size=new Size(DS(game.IsSports?129:785),DS(30)),Margin=new Padding(DS(4),0,DS(4),DS(6)),Font=new Font("Segoe UI",9*dashboardScale),SelectedChip=((Template)mode.SelectedItem).Key==t.Key};
                chip.Click+=delegate{if(busy)return;if(game.IsSports)mode.SelectedItem=captured;else Customize();};eventStrip.Controls.Add(chip);eventButtons.Add(chip);
            }
            eventStrip.ResumeLayout();RefreshDashboardControls();
        }
        void RefreshDashboardControls()
        {
            var game=Selected;if(game==null || tipPanel==null)return;var choice=Store.Choice(game);var template=Store.Effective(game,choice);
            foreach(var chip in eventButtons){chip.SelectedChip=Convert.ToString(chip.Tag)==choice.Mode;if(!game.IsSports)chip.Text=template.LayoutTitle;chip.Invalidate();}
            tuningLabel.Text=template.NeedsTuning?"Starter layout · tune as you play":"";
            string[][] tips=Tips(template);
            tipPanel.Controls.Clear();for(int i=0;i<tips.Length;i++)
            {
                var tile=new DeckCard{Bounds=new Rectangle(i*276,0,265,61),Fill=Color.FromArgb(15,23,36),Border=Color.FromArgb(32,47,66)};tipPanel.Controls.Add(tile);
                var key=LabelAt(tile,tips[i][0],12,17,98,28,11,Color.FromArgb(143,210,255));key.Font=new Font("Segoe UI Semibold",tips[i][0].Length>10?9:11);
                LabelAt(tile,tips[i][1],113,19,143,29,9,Color.FromArgb(217,230,246));
                PanelTheme.Apply(tile);
                if(dashboardScale<1f){tile.Scale(new SizeF(dashboardScale,dashboardScale));ScaleFonts(tile,dashboardScale);}
            }
            for(int i=0;i<4;i++){devices[i].Visible=i<choice.Players;controllerLabels[i].Visible=i<choice.Players;}
            UpdateDashboardRuntime();
        }
        string[][] Tips(Template template)
        {
            string key=template.Key;
            if(template.Kind=="GC" && !(key=="gamecube" && Selected!=null && Selected.Id.StartsWith("GLM")))
            {
                var profile=new Ini(Path.Combine(Store.AppRoot,"Profiles",template.File));
                return new[]{new[]{PadBinding(profile,"Main Stick/Up"),"Main stick"},new[]{PadBinding(profile,"C-Stick/Up"),"C-stick"},new[]{PadBinding(profile,"Buttons/Z"),"GameCube Z"}};
            }
            if(key.Contains("bowling"))return new[]{new[]{"Hold RT","Grip / release"},new[]{"Right stick","Back, then forward"},new[]{"A / D-pad","Confirm / aim"}};
            if(key.Contains("archery"))return new[]{new[]{"A + left stick","Hold + aim"},new[]{"LT + R-stick","Draw the bow"},new[]{"Release LT","Shoot"}};
            if(key.Contains("baseball"))return new[]{new[]{"B","Swing bat"},new[]{"RB","Pitch"},new[]{"D-pad","Aim pitch"}};
            if(key.Contains("tennis"))return new[]{new[]{"B","Swing racket"},new[]{"A","Toss serve"},new[]{"LB + R-stick","Menu pointer"}};
            if(key.Contains("golf"))return new[]{new[]{"RT","Address ball"},new[]{"Right stick","Swing"},new[]{"D-pad","Aim / club"}};
            if(key=="gamecube" && Selected!=null && Selected.Id.StartsWith("GLM"))return new[]{new[]{"Left stick","Move Luigi"},new[]{"RT","Poltergust"},new[]{"Right stick","Aim"}};
            if(key=="mario-kart")return new[]{new[]{"A","Accelerate"},new[]{"RT","Drift / hop"},new[]{"LT","Use item"}};
            if(key=="nsmb")return new[]{new[]{"A","Jump"},new[]{"Hold X","Run / grab"},new[]{"B / Y","Shake / spin"}};
            if(key=="galaxy")return new[]{new[]{"A","Jump"},new[]{"X / RB","Spin"},new[]{"Right stick","Star pointer"}};
            if(key=="mario-party-eight")return new[]{new[]{"Right stick","Point"},new[]{"Left stick","Tilt"},new[]{"B / RB","Shake / swing"}};
            if(key=="lego-saga")return new[]{new[]{"Left stick","Move"},new[]{"A","Jump"},new[]{"RT","Attack"}};
            if(key=="classic")return new[]{new[]{"Left stick","Move"},new[]{"A / B / X / Y","Classic buttons"},new[]{"LT / RT","L / R"}};
            if(key.Contains("boxing"))return new[]{new[]{"B / X","Right / left punch"},new[]{"RT / LT","Raise guard"},new[]{"Left stick","Lean"}};
            if(key=="wii-nunchuk")return new[]{new[]{"Left stick","Move / pointer"},new[]{"RT / LT","Wii B / Nunchuk Z"},new[]{"A","Confirm"}};
            if(key=="wii-remote")return new[]{new[]{"Left stick","Menu pointer"},new[]{"RT","Wii B"},new[]{"A","Confirm"}};
            return new[]{new[]{"A","Confirm"},new[]{"Right stick","Motion / aim"},new[]{"Start","Pause"}};
        }
        static string PadBinding(Ini profile,string binding)
        {
            string value=profile.Get("Profile",binding,"").Trim().Trim((char)96);
            switch(value){
                case "Left Y+":return "Left stick";case "Right Y+":return "Right stick";
                case "Trigger R":return "RT";case "Trigger L":return "LT";
                case "Shoulder R":return "RB";case "Shoulder L":return "LB";
                case "":return "Unbound";default:return value;
            }
        }
        void UpdateDashboardRuntime()
        {
            if(Selected==null || Selected.Managed!=null || play==null)return;bool running=Runtime.GameWindow(Selected)!=IntPtr.Zero;
            runtimeLabel.Text=Selected.Missing?"○  Import the .rvz / .iso game file to play":running?"●  Playing now · event changes sync live":"●  Ready to play";
            play.Text=Selected.Missing?"+  Add game file":running?"Return to game  →":"▶  Play game";
            apply.Text=running?"Sync controls":"Save setup";
            int detected=Enumerable.Range(0,4).Count(ControllerStatus.Connected);controllerSummary.Text=detected+" Xbox controller"+(detected==1?"":"s")+" connected · virtual controllers work too";
            var choice=Store.Choice(Selected);for(int i=0;i<4;i++)if(controllerLabels[i]!=null)controllerLabels[i].Text="P"+(i+1)+"  "+(ControllerStatus.Connected(choice.Devices[i])?"● Connected":"○ Not connected");
        }
        void Customize()
        {
            var game=Selected;if(game==null)return;
            using(var dialog=new Form{Text="Customize · "+game.Title,ClientSize=new Size(620,440),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(15,23,35),ForeColor=Color.White,Font=new Font("Segoe UI",10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false})
            {
                LabelAt(dialog,"Make it yours",25,22,560,42,21,Color.White);
                LabelAt(dialog,"Controller layout",27,84,550,25,10,Color.FromArgb(163,185,211));
                var picker=ComboAt(dialog,27,119,565,35);picker.DisplayMember="LayoutTitle";foreach(var t in Store.Templates.Where(t=>!game.IsGameCube || t.Kind=="GC"))picker.Items.Add(t);picker.SelectedItem=Store.Effective(game,Store.Choice(game));
                var check=new CheckBox{Text="Keep the panel above other windows",Bounds=new Rectangle(27,174,560,30),Checked=pin.Checked,ForeColor=Color.FromArgb(202,220,239)};dialog.Controls.Add(check);
                LabelAt(dialog,"Graphics",27,227,260,26,10,Color.FromArgb(163,185,211));
                var gfx=ComboAt(dialog,27,260,260,34);gfx.Items.AddRange(new object[]{"1080p · fast","1440p · balanced","4K · sharp"});string savedResolution=new Ini(Path.Combine(Store.User,"GameSettings",game.Id+".ini")).Get("Video_Settings","InternalResolution","6");gfx.SelectedIndex=savedResolution=="3"?0:savedResolution=="4"?1:2;
                LabelAt(dialog,TextureStatus(game),309,226,280,76,10,Color.FromArgb(140,204,233));
                ButtonAt(dialog,"Edit button bindings",27,328,270,43,delegate{dialog.Hide();EditBindings();dialog.Show();},false);
                ButtonAt(dialog,"Save customization",320,328,272,43,delegate
                {
                    pin.Checked=check.Checked;
                    if(picker.SelectedItem!=null && ((Template)picker.SelectedItem).Key!=Store.Effective(game,Store.Choice(game)).Key)layout.SelectedItem=picker.SelectedItem;
                    string file=Path.Combine(Store.User,"GameSettings",game.Id+".ini");var ini=new Ini(file);ini.Set("Video_Settings","InternalResolution",new[]{"3","4","6"}[gfx.SelectedIndex]);ini.Set("Video_Settings","HiresTextures","True");ini.Set("Video_Settings","CacheHiresTextures","True");ini.Save(file);
                    status.Text="Customization saved. Resolution changes apply when this game starts.";dialog.Close();
                },true);
                LabelAt(dialog,"Your event presets and player assignments stay remembered.",28,397,560,24,9,Color.FromArgb(113,139,169));
                PanelTheme.Apply(dialog);dialog.ShowDialog(this);
            }
        }
        string TextureStatus(Game game)
        {
            string root=Path.Combine(Store.User,"Load","Textures");if(!Directory.Exists(root))return "HD texture pack not installed yet";
            bool found=Directory.GetDirectories(root).Any(dir=>Path.GetFileName(dir).StartsWith(game.Id.Substring(0,3),StringComparison.OrdinalIgnoreCase));
            return found?"HD texture pack installed\nCustom textures enabled":"HD pack not installed yet\n4K rendering available";
        }
        void OpenParsec()
        {
            string[] paths={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Parsec","parsecd.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Parsec","parsecd.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Parsec","parsecd.exe")};
            string path=paths.FirstOrDefault(System.IO.File.Exists);
            if(path!=null)Process.Start(path);else{status.Text="Parsec is not installed yet. Opening the official download page.";Process.Start("https://parsec.app/downloads");}
        }
    }
}
