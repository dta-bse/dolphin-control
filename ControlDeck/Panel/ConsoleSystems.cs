// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DolphinPanel
{
    public sealed class ConsoleLibrary
    {
        public List<Game> Games {get;set;}
        public string Firmware {get;set;}
        public Dictionary<string,string> Engines {get;set;}
    }
    public sealed class AdapterReply<T>
    {
        public T Result {get;set;}
        public string Error {get;set;}
    }

    public sealed partial class PanelForm
    {
        static readonly string[] ConsoleNames={"Wii & GameCube","GameCube","Wii","Nintendo DS","PlayStation 3","Wii U"};
        static readonly string[] DsLayouts={"Stacked","Side by side","Larger top screen","Larger touch screen","Hybrid"};
        static readonly string[] WiiULayouts={"TV only","TV and GamePad"};
        static readonly string AdapterPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EmulationHub","panel","panel_adapter.py");
        ConsoleLibrary consoles=new ConsoleLibrary();
        List<Game> consoleGames=new List<Game>();
        ComboBox systems,screenLayout;
        Button importButton,saveLayout,consolePlay,openEngine,applyXbox,firmwareButton,profilesButton;
        System.Windows.Forms.Panel consolePage;
        PictureBox consoleArt;
        Label systemLabel,titleLabel,engineLabel,optionsLabel,optionsHelp,controllerHelp,consoleStatus;
        string consoleProblem="";
        bool consoleBusy;
        ushort previousButtons;
        bool ExternalSystem {get{return systems.SelectedIndex>=3;}}
        bool MatchesConsole(Game game)
        {
            if(systems.SelectedIndex==0)return game.Managed==null || game.Platform=="Wii" || game.Platform=="GameCube" || game.Platform=="Wii / GameCube";
            return game.Platform==(string)systems.SelectedItem;
        }
        void SetConsolePage(bool show)
        {
            foreach(var card in Controls.OfType<DeckCard>())card.Visible=!show;
            status.Visible=!show;
            consolePage.Visible=show;
            if(show)consolePage.BringToFront();
        }

        static T Adapter<T>(object request)
        {
            if(!File.Exists(AdapterPath))throw new IOException("Run Emulation Hub Setup.ps1 on this PC to connect its emulators and game folders.");
            var start=new ProcessStartInfo("py.exe","-3.12 -X utf8 \""+AdapterPath+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
            var json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
            using(var process=Process.Start(start)){
                var output=process.StandardOutput.ReadToEndAsync();
                var error=process.StandardError.ReadToEndAsync();
                byte[] data=Encoding.UTF8.GetBytes(json.Serialize(request));
                process.StandardInput.BaseStream.Write(data,0,data.Length);process.StandardInput.Close();
                if(!process.WaitForExit(120000)){process.Kill();throw new IOException("Emulator setup did not respond. Refresh the library and try again.");}
                string body=output.Result.Trim();
                if(body.Length==0)throw new IOException(error.Result.Trim().Length==0?"The emulator adapter returned no result.":error.Result.Trim());
                var reply=json.Deserialize<AdapterReply<T>>(body);
                if(reply==null || process.ExitCode!=0 || !String.IsNullOrEmpty(reply.Error))throw new IOException(reply==null?"Invalid emulator response.":reply.Error);
                return reply.Result;
            }
        }
        async Task ReadConsoleLibrary()
        {
            try{
                var current=await Task.Run(()=>Adapter<ConsoleLibrary>(new {action="list"}));
                consoles=current;consoleGames=current.Games??new List<Game>();consoleProblem="";
            }catch(Exception ex){consoleProblem=ex.Message;}
        }
        string EnginePath(string system)
        {
            if(system=="GameCube" || system=="Wii")system="Wii / GameCube";
            string path;
            return consoles.Engines!=null && consoles.Engines.TryGetValue(system,out path)?path:null;
        }
        Image ConsoleCover(Game game)
        {
            string path=String.IsNullOrEmpty(game.Artwork)?null:game.Artwork;
            string key=path??("engine:"+game.Platform);
            Image result;
            if(coverImages.TryGetValue(key,out result))return result;
            if(path!=null)result=ReadCover(path);
            string engine=EnginePath(game.Platform);
            if(result==null && engine!=null && File.Exists(engine)){
                try{using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(engine)){if(icon!=null)result=icon.ToBitmap();}}
                catch(System.ComponentModel.Win32Exception){}
            }
            return coverImages[key]=result??Icon.ToBitmap();
        }
        void BuildConsolePage()
        {
            consolePage=new System.Windows.Forms.Panel{Bounds=new Rectangle(295,0,903,850),Visible=false};
            Controls.Add(consolePage);
            var hero=Card(consolePage,11,23,868,198,true);
            systemLabel=LabelAt(hero,"",25,19,640,24,9,PanelTheme.Muted);
            titleLabel=LabelAt(hero,"",24,50,665,87,24,PanelTheme.Text);
            titleLabel.AutoEllipsis=true;
            engineLabel=LabelAt(hero,"",25,150,652,32,11,PanelTheme.Muted);
            consoleArt=new PictureBox{Bounds=new Rectangle(718,17,128,164),SizeMode=PictureBoxSizeMode.Zoom};
            hero.Controls.Add(consoleArt);
            var options=Card(consolePage,11,240,868,188,false);
            optionsLabel=LabelAt(options,"",24,19,810,30,13,PanelTheme.Text);
            optionsHelp=LabelAt(options,"",24,59,815,44,10,PanelTheme.Muted);
            screenLayout=ComboAt(options,24,117,250,34);screenLayout.AccessibleName="Game screen layout";
            saveLayout=ButtonAt(options,"Save layout",286,111,143,41,async delegate{await ConsoleAction("layout",Selected,screenLayout.Text);},false);
            profilesButton=ButtonAt(options,"Profile folder",443,111,160,41,delegate{ChooseConsoleFolder(true);},false);
            firmwareButton=ButtonAt(options,"Install firmware…",24,111,200,41,delegate{ChooseFirmware();},false);
            var input=Card(consolePage,11,446,868,210,false);
            LabelAt(input,"Xbox controller",24,18,800,34,13,PanelTheme.Text);
            controllerHelp=LabelAt(input,"",24,63,813,64,11,PanelTheme.Text);
            applyXbox=ButtonAt(input,"Apply Xbox preset",24,140,208,41,async delegate{await ConsoleAction("controller",Selected,null);},false);
            var actions=Card(consolePage,11,709,868,75,false);
            consolePlay=ButtonAt(actions,"Play game",19,14,284,47,async delegate{await PlaySelected();},true);
            openEngine=ButtonAt(actions,"Open emulator",316,14,226,47,async delegate{await ConsoleAction("engine",Selected,null);},false);
            consoleStatus=LabelAt(consolePage,"",15,793,862,53,10,PanelTheme.Muted);
            var navigation=new System.Windows.Forms.Timer{Interval=85};
            navigation.Tick+=async delegate{
                ushort buttons=ControllerStatus.Buttons();
                int pressed=buttons & ~previousButtons;previousButtons=buttons;
                if(!Visible || GetForegroundWindow()!=Handle || systems.DroppedDown || screenLayout.DroppedDown || busy || consoleBusy)return;
                if((pressed&0x0300)!=0){
                    int direction=(pressed&0x0200)!=0?1:-1;
                    systems.SelectedIndex=(systems.SelectedIndex+direction+systems.Items.Count)%systems.Items.Count;
                }else if((pressed&3)!=0 && library.Items.Count>0){
                    library.SelectedIndex=Math.Max(0,Math.Min(library.Items.Count-1,library.SelectedIndex+((pressed&1)!=0?-1:1)));
                }else if((pressed&0x1000)!=0 && Selected!=null)await PlaySelected();
            };
            Shown+=delegate{navigation.Start();};
            Disposed+=delegate{navigation.Dispose();};
        }

        void ShowConsole(Game game)
        {
            string system=game!=null?game.Platform:(string)systems.SelectedItem;
            bool ds=system=="Nintendo DS", ps3=system=="PlayStation 3", wiiu=system=="Wii U";
            bool external=ds || ps3 || wiiu;
            bool available=String.IsNullOrEmpty(consoleProblem) && EnginePath(system)!=null;
            string engine=ds?"melonDS":ps3?"RPCS3":wiiu?"Cemu":"Dolphin";
            SetConsolePage(true);
            systemLabel.Text=system;
            titleLabel.Text=game==null?(String.IsNullOrEmpty(search.Text)?"Your library is empty":"No games match your search"):game.Title;
            consoleArt.Image=game==null?null:ConsoleCover(game);
            engineLabel.Text=engine+(game!=null && !String.IsNullOrEmpty(game.Rating)?"   ·   "+game.Rating:"");
            optionsLabel.Text=ps3?"PlayStation 3 firmware":external?"Screen layout":"Library";
            optionsHelp.Text=ps3?(String.IsNullOrEmpty(consoles.Firmware)?"Choose an official PlayStation 3 update file (.PUP).":"Installed firmware "+consoles.Firmware):
                external?"Choose the screen layout to use the next time you launch this game.":"Use Import game to add a disc image to Dolphin.";
            screenLayout.Visible=saveLayout.Visible=profilesButton.Visible=ds || wiiu;
            screenLayout.Items.Clear();
            if(ds || wiiu){
                screenLayout.Items.AddRange(ds?DsLayouts:WiiULayouts);screenLayout.SelectedItem=game==null?null:game.DisplayLayout;
                if(screenLayout.SelectedIndex<0)screenLayout.SelectedIndex=0;
            }
            screenLayout.Enabled=saveLayout.Enabled=game!=null && available;
            profilesButton.Enabled=String.IsNullOrEmpty(consoleProblem);
            firmwareButton.Visible=ps3;firmwareButton.Enabled=available;
            controllerHelp.Text=ds?"D-pad or left stick to move. Xbox B/A/Y/X press DS A/B/X/Y. Click the right stick to swap screens. Use the mouse for the stylus.":
                ps3?"Xbox A/B/X/Y press Cross/Circle/Square/Triangle. LT and RT act as L2 and R2. Games that require Sixaxis motion may need another controller.":
                wiiu?"Xbox player one controls the Wii U GamePad. Use both sticks and triggers, and click the GamePad view for touch input. A standard Xbox pad has no gyro.":
                "D-pad to browse, LB and RB to switch systems, A to play.";
            applyXbox.Visible=external;applyXbox.Enabled=available;
            applyXbox.Text=ps3?"Set up Xbox preset":"Apply Xbox preset";
            consolePlay.Enabled=game!=null && !game.Missing && available;openEngine.Visible=external || game!=null;openEngine.Enabled=available;
            consoleStatus.Text=!external && game==null?"":!String.IsNullOrEmpty(consoleProblem)?consoleProblem:
                !available?"Run Emulation Hub Setup.ps1 to install "+engine+".":game==null?"Add a game folder or change your search.":"";
        }
        async Task PlaySelected()
        {
            Game game=Selected;
            if(game==null || busy || consoleBusy)return;
            if(game.Managed==null)await Launch();
            else await ConsoleAction("play",game,null);
        }
        async Task ConsoleAction(string action,Game game,string value)
        {
            if(consoleBusy)return;
            string selectedSystem=(string)systems.SelectedItem;
            string system=game==null?selectedSystem:game.Platform;
            string path=action=="folder" || action=="profiles" || action=="firmware"?value:game==null?null:game.Path;
            consoleBusy=true;consolePage.Enabled=false;importButton.Enabled=false;
            try{
                string message=await Task.Run(()=>Adapter<string>(new {action=action,system=system,path=path,value=value}));
                if(action=="folder" || action=="profiles" || action=="layout" || action=="firmware"){
                    await ReadConsoleLibrary();Filter();
                }
                if((string)systems.SelectedItem==selectedSystem && (game==null || Selected!=null && game.Path==Selected.Path))
                    consoleStatus.Text=String.IsNullOrEmpty(consoleProblem)?message:consoleProblem;
            }catch(Exception ex){if((string)systems.SelectedItem==selectedSystem)consoleStatus.Text=ex.Message;}
            finally{if(!IsDisposed){consolePage.Enabled=true;importButton.Enabled=true;}consoleBusy=false;}
        }
        async void ChooseConsoleFolder(bool profiles)
        {
            using(var picker=new FolderBrowserDialog{Description=profiles?"Choose your display profile folder":"Choose a game folder for "+systems.Text}){
                if(picker.ShowDialog(this)==DialogResult.OK)await ConsoleAction(profiles?"profiles":"folder",Selected,picker.SelectedPath);
            }
        }
        async void ChooseFirmware()
        {
            using(var picker=new OpenFileDialog{Title="Choose PlayStation 3 firmware",Filter="PlayStation update (*.pup)|*.pup"}){
                if(picker.ShowDialog(this)==DialogResult.OK)await ConsoleAction("firmware",Selected,picker.FileName);
            }
        }
    }
}
