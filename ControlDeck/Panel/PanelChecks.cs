// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace DolphinPanel
{
    public sealed partial class PanelForm
    {
        static void PrepareOffscreen(Control control)
        {
            typeof(Control).GetMethod("CreateControl",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(bool)},null).Invoke(control,new object[]{true});
            foreach(Control child in control.Controls)PrepareOffscreen(child);
        }
        internal static void UiCheck()
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string output=Path.Combine(Store.AppRoot,"Preview");Directory.CreateDirectory(output);
            try
            {
                if(!NewerRelease("v0.1.9","v0.1.10") || NewerRelease("v0.1.10","v0.1.9") || NewerRelease("v0.1.5","v0.1.5"))
                    throw new Exception("Release ordering failed.");
                foreach(var pair in new[]{new[]{"SB4E01","galaxy"},new[]{"RM8P01","mario-party-eight"},new[]{"RLGE64","lego-saga"}}){
                    var preset=Store.FindTemplate(Store.Modes(new Game{Id=pair[0]}).Single());
                    var ini=new Ini(Path.Combine(Store.AppRoot,"Profiles",preset.File));
                    if(preset.Key!=pair[1] || ini.Get("Profile","IR/Up","")!="`Right Y+`" ||
                        (ini.Get("Profile","Extension","")=="None")!=(pair[1]=="mario-party-eight"))
                        throw new Exception("Wii Xbox preset routing failed for "+pair[0]);
                }
                foreach(bool dark in new[]{false,true})
                {
                    PanelTheme.TestDark=dark;
                    foreach(float scale in new[]{1f,1.25f,1.5f,2f})
                    using(var parent=new DeckCard{Size=new Size((int)(200*scale),(int)(80*scale))})
                    using(var button=new DeckButton{Text="Bowling",Bounds=new Rectangle((int)(8*scale),(int)(8*scale),(int)(160*scale),(int)(38*scale)),Font=new Font("Segoe UI",9*scale)})
                    {
                        parent.Controls.Add(button);PanelTheme.Apply(parent);PrepareOffscreen(parent);
                        using(var cardBitmap=new Bitmap(parent.Width,parent.Height))
                        using(var graphics=Graphics.FromImage(cardBitmap))
                        {
                            graphics.Clear(Color.Magenta);
                            typeof(DeckCard).GetMethod("OnPaint",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(parent,new object[]{new PaintEventArgs(graphics,parent.ClientRectangle)});
                            Color expectedFill=parent.Fill;
                            if(cardBitmap.GetPixel(parent.Width/2,parent.Height/2).ToArgb()!=expectedFill.ToArgb())throw new Exception("Card did not repaint its complete background.");
                        }
                        foreach(int state in new[]{0,1,2,3})
                        {
                            button.Primary=state==1;button.SelectedChip=state==2;button.Enabled=state!=3;
                            using(var bitmap=new Bitmap(button.Width,button.Height,PixelFormat.Format32bppArgb))
                            {
                                button.DrawToBitmap(bitmap,button.ClientRectangle);
                                foreach(Point p in new[]{new Point(0,0),new Point(button.Width-1,0),new Point(0,button.Height-1),new Point(button.Width-1,button.Height-1)})
                                {
                                    Color pixel=bitmap.GetPixel(p.X,p.Y);
                                    if(pixel.A!=255 || dark && pixel.R>230 && pixel.G>230 && pixel.B>230)throw new Exception("Button corner artifact at scale "+scale+", state "+state);
                                }
                            }
                        }
                    }
                    using(var panel=new PanelForm())
                    {
                        panel.games=Library.Scan();var resort=panel.games.FirstOrDefault(g=>g.Id.StartsWith("RZT"));if(resort!=null)Store.State.LastGame=resort.StateKey;panel.Filter();
                        if(ContainsText(panel,"YOUR PLAY DESK"))throw new Exception("Removed panel subtitle is still visible.");
                        PrepareOffscreen(panel);panel.PerformLayout();
                        using(var bitmap=new Bitmap(panel.Width,panel.Height))
                        {panel.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(output,"panel-"+(dark?"dark":"light")+".png"),ImageFormat.Png);}
                        var gc=new Game{Id="PZLE01",Title="Collection fixture",IsGameCube=true};
                        panel.games.Add(gc);panel.Filter();panel.library.SelectedItem=gc;
                        if(!panel.eyebrow.Text.StartsWith("GAMECUBE") || panel.eventButtons.Single().Text!="GameCube / Xbox controller" ||
                            !ContainsText(panel.tipPanel,"C-stick") || ContainsText(panel.tipPanel,"Motion / aim") || panel.cover.Image==null)
                            throw new Exception("GameCube platform, controller layout, tips or cover fallback missing.");
                        foreach(string system in new[]{"Nintendo DS","PlayStation 3","Wii U"}){
                            var game=new Game{Managed=system,Title="Panel fixture",Path=typeof(PanelForm).Assembly.Location,
                                DisplayLayout=system=="Nintendo DS"?"Hybrid":"TV and GamePad"};
                            panel.consoleGames.Add(game);
                            panel.consoles.Engines=new System.Collections.Generic.Dictionary<string,string>{{system,game.Path}};
                            panel.systems.SelectedItem=system;
                            if(panel.library.Items.Count!=1 || panel.Selected!=game || panel.titleLabel.Text!=game.Title ||
                                panel.systemLabel.Text!=system || !panel.consolePlay.Enabled || panel.consoleArt.Image==null ||
                                (system=="PlayStation 3"?panel.optionsLabel.Text!="PlayStation 3 firmware":panel.screenLayout.Text!=game.DisplayLayout))
                                throw new Exception("System library or admin settings failed for "+system);
                            panel.search.Text="missing title";
                            if(panel.Selected!=null || panel.consolePlay.Enabled)throw new Exception("Empty console search still allows play.");
                            panel.search.Clear();
                        }
                        panel.systems.SelectedItem="GameCube";panel.library.SelectedItem=gc;
                        if(panel.Selected!=gc || !panel.eyebrow.Text.StartsWith("GAMECUBE"))throw new Exception("Return to Dolphin library failed.");
                    }
                }
                Store.Atomic(Path.Combine(Store.AppRoot,"ui-check-result.json"),Store.Json.Serialize(new {Passed=true,Checks=new[]{"opaque button corners at 100/125/150/200 percent", "normal/primary/selected/disabled controls", "complete card background repaint", "Dolphin light/dark palettes", "removed brand subtitle", "collection platform, pad, C-stick and offline artwork", "release version ordering"}}));
            }
            finally{PanelTheme.TestDark=null;}
        }
        static bool ContainsText(Control control,string text)
        {return control.Text==text || control.Controls.Cast<Control>().Any(child=>ContainsText(child,text));}
    }
}
