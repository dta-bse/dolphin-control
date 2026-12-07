using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace DolphinPanel
{
    public sealed class LabPreferences
    {
        public decimal Speed = 1;
        public string Shader = "";
        public int Resolution = 6;
        public bool Wireframe, RemoveFog, ShowFps, ShowSpeed, VSync, Muted;
    }

    public sealed class MotionPreferences
    {
        public decimal Strength = 16, ReturnSpeed = 2, Distance = 50, Arc = 90, Spin = 45, Deadzone = 12;
        public bool InvertSpin;
    }

    public sealed class LabCommand
    {
        public string GameId { get; set; }
        public decimal? Speed { get; set; }
        public string Shader { get; set; }
        public int? Resolution { get; set; }
        public bool? Wireframe { get; set; }
        public bool? RemoveFog { get; set; }
        public bool? ShowFps { get; set; }
        public bool? ShowSpeed { get; set; }
        public bool? VSync { get; set; }
        public bool? Muted { get; set; }
        public bool? MusicMuted { get; set; }
        public int? Volume { get; set; }
        public bool ReadOnly { get; set; }
    }

    static class FunLabData
    {
        public static string GameFile(Game game) { return Path.Combine(Store.User,"GameSettings",game.Id+".ini"); }
        static decimal Number(string text, decimal fallback)
        {
            decimal value;
            return decimal.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?value:fallback;
        }
        static bool Yes(string text) { return text.Equals("True",StringComparison.OrdinalIgnoreCase); }
        public static string SpeedText(decimal speed)
        {
            if(speed!=0 && (speed<0.05m || speed>1000m))throw new ArgumentOutOfRangeException("speed","Choose 0.05x to 1000x, or 0 for Unlimited.");
            return decimal.Round(speed,2).ToString("0.##",CultureInfo.InvariantCulture);
        }
        public static string SpeedLabel(decimal speed)
        {
            return speed==0?"Unlimited":speed.ToString("0.##",CultureInfo.InvariantCulture)+"x / "+(speed*100).ToString("0.##",CultureInfo.InvariantCulture)+"%";
        }
        public static LabPreferences Read(Game game)
        {
            var ini=new Ini(GameFile(game));var gfx=new Ini(Path.Combine(Store.Config,"GFX.ini"));var core=new Ini(Path.Combine(Store.Config,"Dolphin.ini"));
            return new LabPreferences {
                Speed=Number(ini.Get("Core","EmulationSpeed",core.Get("Core","EmulationSpeed","1")),1),
                Shader=ini.Get("Video_Enhancements","PostProcessingShader",gfx.Get("Enhancements","PostProcessingShader","")),
                Resolution=(int)Number(ini.Get("Video_Settings","InternalResolution",gfx.Get("Settings","InternalResolution","6")),6),
                Wireframe=Yes(ini.Get("Video_Settings","WireFrame",gfx.Get("Settings","WireFrame","False"))),
                RemoveFog=Yes(ini.Get("Video_Settings","DisableFog",gfx.Get("Settings","DisableFog","False"))),
                ShowFps=Yes(ini.Get("Video_Settings","ShowFPS",gfx.Get("Settings","ShowFPS","False"))),
                ShowSpeed=Yes(ini.Get("Video_Settings","ShowSpeed",gfx.Get("Settings","ShowSpeed","True"))),
                VSync=Yes(ini.Get("Video_Hardware","VSync",gfx.Get("Hardware","VSync","False"))),
                Muted=Yes(ini.Get("DSP","Muted",core.Get("DSP","Muted","False")))
            };
        }
        public static List<string> Shaders()
        {
            string folder=Path.Combine(Store.Root,"Dolphin-x64","Sys","Shaders");
            return Directory.Exists(folder)?Directory.GetFiles(folder,"*.glsl").Select(Path.GetFileNameWithoutExtension).OrderBy(x=>x).ToList():new List<string>();
        }
        public static void Validate(LabPreferences value)
        {
            SpeedText(value.Speed);
            if(value.Resolution<1 || value.Resolution>12)throw new ArgumentOutOfRangeException("resolution","Choose a rendering scale from 1 to 12.");
            if(!String.IsNullOrEmpty(value.Shader) && !Shaders().Contains(value.Shader))throw new Exception("This effect is not installed with Dolphin: "+value.Shader);
        }
        public static void Write(Ini ini, LabPreferences value)
        {
            Validate(value);
            ini.Set("Core","EmulationSpeed",SpeedText(value.Speed));
            ini.Set("Video_Enhancements","PostProcessingShader",value.Shader??"");
            ini.Set("Video_Settings","InternalResolution",value.Resolution.ToString(CultureInfo.InvariantCulture));
            ini.Set("Video_Settings","WireFrame",value.Wireframe?"True":"False");
            ini.Set("Video_Settings","DisableFog",value.RemoveFog?"True":"False");
            ini.Set("Video_Settings","ShowFPS",value.ShowFps?"True":"False");
            ini.Set("Video_Settings","ShowSpeed",value.ShowSpeed?"True":"False");
            ini.Set("Video_Hardware","VSync",value.VSync?"True":"False");
            ini.Set("DSP","Muted",value.Muted?"True":"False");
        }
        public static void Save(Game game, List<FunCode> codes, LabPreferences value)
        {
            Validate(value);
            FunData.Save(game,codes,SpeedText(value.Speed),value.Wireframe,value.RemoveFog,value.ShowFps);
            var ini=new Ini(GameFile(game));Write(ini,value);ini.Save(GameFile(game));
        }
        public static Ini MotionSource(Game game, string eventKey)
        {
            var choice=Store.Choice(game);string key;
            Template template=choice.Overrides.TryGetValue(eventKey,out key)?Store.Templates.FirstOrDefault(x=>x.Key==key):null;
            if(template==null)template=Store.FindTemplate(eventKey);
            return new Ini(Path.Combine(Store.AppRoot,"Profiles",template.File));
        }
        public static MotionPreferences ReadMotion(Ini ini)
        {
            return new MotionPreferences {
                Strength=Number(ini.Get("Profile","Swing/Speed","16"),16),
                ReturnSpeed=Number(ini.Get("Profile","Swing/Return Speed","2"),2),
                Distance=Number(ini.Get("Profile","Swing/Distance","50"),50),
                Arc=Number(ini.Get("Profile","Swing/Angle","90"),90),
                Spin=Number(ini.Get("Profile","Tilt/Angle","45"),45),
                Deadzone=Number(ini.Get("Profile","Swing/Dead Zone","12"),12),
                InvertSpin=ini.Get("Profile","Tilt/Left","").Contains("Right X+")
            };
        }
        static void Range(decimal value,decimal min,decimal max,string name)
        {
            if(value<min || value>max)throw new ArgumentOutOfRangeException(name,"Invalid "+name+".");
        }
        public static Ini MotionProfile(Ini source,MotionPreferences value,string eventKey)
        {
            Range(value.Strength,1,40,"swing strength");Range(value.ReturnSpeed,1,40,"reset speed");
            Range(value.Distance,1,100,"travel");Range(value.Arc,1,180,"swing arc");
            Range(value.Spin,0,180,"spin strength");Range(value.Deadzone,0,40,"deadzone");
            var ini=new Ini("");ini.Lines=source.Lines.ToList();
            string[] keys={"Swing/Speed","Swing/Return Speed","Swing/Distance","Swing/Angle","Tilt/Angle","Swing/Dead Zone"};
            decimal[] numbers={value.Strength,value.ReturnSpeed,value.Distance,value.Arc,value.Spin,value.Deadzone};
            for(int i=0;i<keys.Length;i++)ini.Set("Profile",keys[i],numbers[i].ToString("0.##",CultureInfo.InvariantCulture));
            ini.Set("Profile","Tilt/Dead Zone",value.Deadzone.ToString("0.##",CultureInfo.InvariantCulture));
            if(eventKey=="resort-bowling")
            {
                ini.Set("Profile","Tilt/Left",value.InvertSpin?"!`Shoulder L` & `Right X+`":"!`Shoulder L` & `Right X-`");
                ini.Set("Profile","Tilt/Right",value.InvertSpin?"!`Shoulder L` & `Right X-`":"!`Shoulder L` & `Right X+`");
            }
            return ini;
        }
        public static void SaveMotion(Game game,string eventKey,MotionPreferences value)
        {
            if(!game.Id.StartsWith("RZT") || !Store.Modes(game).Contains(eventKey))throw new Exception("Choose a Resort event.");
            var ini=MotionProfile(MotionSource(game,eventKey),value,eventKey);
            string key="custom-"+game.Id+"-"+eventKey,filename=key+".ini",path=Path.Combine(Store.AppRoot,"Profiles",filename);
            string snapshot=Path.Combine(Store.AppRoot,"Backups","Motion tuning",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(snapshot);
            foreach(string file in new[]{path,Path.Combine(Store.AppRoot,"settings.json"),Path.Combine(Store.AppRoot,"templates.json")}.Where(System.IO.File.Exists))System.IO.File.Copy(file,Path.Combine(snapshot,Path.GetFileName(file)));
            ini.Set("Profile","Device","XInput/0/Gamepad");ini.Save(path);
            var template=Store.Templates.FirstOrDefault(x=>x.Key==key);
            if(template==null)
            {
                var original=Store.FindTemplate(eventKey);
                template=new Template{Key=key,Title="Custom "+original.Title,File=filename,Kind="Wii",Help=original.Help+" Custom motion tuning is active.",NeedsTuning=original.NeedsTuning};
                Store.Templates.Add(template);
            }
            Store.Choice(game).Overrides[eventKey]=key;
            Store.Atomic(Path.Combine(Store.AppRoot,"templates.json"),Store.Json.Serialize(Store.Templates));Store.Save();
            if(Store.Choice(game).Mode==eventKey)Store.Apply(game);
        }
        public static void RunCommand(string requestPath)
        {
            string response=requestPath+".result.json";
            try
            {
                var command=Store.Json.Deserialize<LabCommand>(System.IO.File.ReadAllText(requestPath));
                var game=Library.Scan().FirstOrDefault(x=>x.Id==command.GameId);
                if(game==null)throw new Exception("Unknown game ID: "+command.GameId);
                var prefs=Read(game);
                if(!command.ReadOnly)
                {
                    if(command.Speed.HasValue)prefs.Speed=command.Speed.Value;
                    if(command.Shader!=null)prefs.Shader=command.Shader;
                    if(command.Resolution.HasValue)prefs.Resolution=command.Resolution.Value;
                    if(command.Wireframe.HasValue)prefs.Wireframe=command.Wireframe.Value;
                    if(command.RemoveFog.HasValue)prefs.RemoveFog=command.RemoveFog.Value;
                    if(command.ShowFps.HasValue)prefs.ShowFps=command.ShowFps.Value;
                    if(command.ShowSpeed.HasValue)prefs.ShowSpeed=command.ShowSpeed.Value;
                    if(command.VSync.HasValue)prefs.VSync=command.VSync.Value;
                    if(command.Muted.HasValue)prefs.Muted=command.Muted.Value;
                    Validate(prefs);string file=GameFile(game);
                    if(System.IO.File.Exists(file))
                    {
                        string backup=Path.Combine(Store.AppRoot,"Backups","Fun commands",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+game.Id+".ini");
                        Directory.CreateDirectory(Path.GetDirectoryName(backup));System.IO.File.Copy(file,backup);
                    }
                    var ini=new Ini(file);SportsAudio.Write(ini,game,command.Volume,command.MusicMuted);Write(ini,prefs);ini.Save(file);
                }
                var audio=new Ini(GameFile(game));
                Store.Atomic(response,Store.Json.Serialize(new {Success=true,GameId=game.Id,Preferences=prefs,Volume=SportsAudio.Volume(audio),
                    MusicMuted=SportsAudio.Supported(game)?(bool?)SportsAudio.MusicMuted(audio):null,Apply="Saved settings apply on the next game launch."}));
            }
            catch(Exception ex){Store.Atomic(response,Store.Json.Serialize(new {Success=false,Error=ex.Message}));throw;}
        }
        public static void Test()
        {
            if(SpeedText(20.37m)!="20.37" || SpeedText(1000)!="1000" || SpeedText(0)!="0")throw new Exception("Custom speed precision failed.");
            foreach(decimal invalid in new[]{-1m,0.01m,1000.01m})
            {bool rejected=false;try{SpeedText(invalid);}catch(ArgumentOutOfRangeException){rejected=true;}if(!rejected)throw new Exception("Invalid speed was accepted.");}
            var ini=new Ini("");ini.Set("Controls","WiimoteProfile1","keep-player-one");ini.Set("Video_Settings","HiresTextures","True");
            var sports=new Game{Id="RSPE01",Revision=1};
            SportsAudio.Write(ini,sports,62,true);ini.Set("DSP","Muted","True");
            if(!SportsAudio.MusicMuted(ini) || SportsAudio.Volume(ini)!=62)throw new Exception("Wii Sports audio did not round-trip.");
            SportsAudio.Write(ini,sports,null,false);
            if(SportsAudio.MusicMuted(ini) || ini.Get("DSP","Muted","")!="True" || SportsAudio.Volume(ini)!=62)throw new Exception("Music changed the separate master mix.");
            if(SportsAudio.Supported(new Game{Id="RZTE01",Revision=1}) || SportsAudio.Supported(new Game{Id="RSPE01",Revision=0}))throw new Exception("Music option leaked to another game or revision.");
            FunData.Replace(ini,"Gecko_Enabled",new[]{"$Existing cheat"});
            var prefs=new LabPreferences{Speed=37.25m,Shader="invert",Resolution=1,ShowSpeed=true,Muted=true};Write(ini,prefs);
            if(ini.Get("Core","EmulationSpeed","")!="37.25" || ini.Get("Video_Enhancements","PostProcessingShader","")!="invert" || ini.Get("Controls","WiimoteProfile1","")!="keep-player-one" || !FunData.Raw(ini,"Gecko_Enabled").Contains("$Existing cheat") || ini.Get("Video_Settings","HiresTextures","")!="True")throw new Exception("Fun settings overwrote unrelated settings.");
            prefs.Speed=0;Write(ini,prefs);if(ini.Get("Core","EmulationSpeed","")!="0")throw new Exception("Unlimited speed did not persist.");
            var source=new Ini(Path.Combine(Store.AppRoot,"Profiles","resort-bowling.ini"));
            var motion=ReadMotion(source);motion.Strength=40;motion.Spin=120;motion.InvertSpin=!motion.InvertSpin;
            var tuned=MotionProfile(source,motion,"resort-bowling");
            foreach(string key in new[]{"Buttons/B","Swing/Up","Swing/Down","Swing/Forward","Swing/Backward","Extension","Extension/Attach MotionPlus"})if(source.Get("Profile",key,"")!=tuned.Get("Profile",key,""))throw new Exception("Motion tuning changed "+key);
            if(tuned.Get("Profile","Swing/Speed","")!="40" || tuned.Get("Profile","Tilt/Angle","")!="120" || ReadMotion(tuned).InvertSpin!=motion.InvertSpin)throw new Exception("Motion tuning did not round-trip.");
            var checkedPrefs=Store.Json.Deserialize<LabCommand>("{\"GameId\":\"RZTE01\",\"Speed\":20.37,\"Muted\":true}");
            if(checkedPrefs.Speed!=20.37m || checkedPrefs.Muted!=true || checkedPrefs.Resolution.HasValue)throw new Exception("Headless command parsing failed.");
            Store.Atomic(Path.Combine(Store.AppRoot,"fun-lab-test-result.json"),Store.Json.Serialize(new {Passed=true,Checks=new[]{"custom speed precision and bounds","unlimited speed serialization","cheats / controls / HD textures preserved","motion strength and inversion round-trip","RT grip and rotational swing preserved","headless partial-command parsing"}}));
        }
    }

    public sealed partial class PanelForm
    {
        static readonly Color LabInk=Color.FromArgb(170,192,218);
        Label LabLabel(Control parent,string text,int x,int y,int width,int height,int size)
        {return LabelAt(parent,text,x,y,width,height,size,LabInk);}
        CheckBox LabCheck(Control parent,string text,int x,int y,int width,bool value)
        {
            var box=new CheckBox{Text=text,Bounds=new Rectangle(x,y,width,28),Checked=value,ForeColor=Color.FromArgb(220,234,250),AccessibleName=text};parent.Controls.Add(box);return box;
        }
        NumericUpDown LabNumber(Control parent,string name,int x,int y,int width,decimal min,decimal max,decimal value,int decimals)
        {
            var number=new NumericUpDown{Bounds=new Rectangle(x,y,width,32),Minimum=min,Maximum=max,DecimalPlaces=decimals,Increment=decimals>0?.05m:1m,Value=Math.Max(min,Math.Min(max,value)),BackColor=Color.FromArgb(22,33,49),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,AccessibleName=name};parent.Controls.Add(number);return number;
        }
        ComboBox LabCombo(Control parent,string name,int x,int y,int width,int height)
        {
            var combo=ComboAt(parent,x,y,width,height);combo.AccessibleName=name;combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=25;combo.MaxDropDownItems=12;
            combo.DrawItem+=delegate(object sender,DrawItemEventArgs e)
            {
                bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var fill=new SolidBrush(selected?PanelTheme.Highlight:PanelTheme.Base))e.Graphics.FillRectangle(fill,e.Bounds);
                string text=e.Index>=0?Convert.ToString(combo.Items[e.Index]):Convert.ToString(combo.SelectedItem);
                TextRenderer.DrawText(e.Graphics,text,combo.Font,new Rectangle(e.Bounds.X+6,e.Bounds.Y,e.Bounds.Width-7,e.Bounds.Height),selected?PanelTheme.HighlightText:PanelTheme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                e.DrawFocusRectangle();
            };
            return combo;
        }
        NumericUpDown MotionSlider(Control parent,string name,int row,int min,int max,decimal initial)
        {
            int y=138+row*48;LabLabel(parent,name,20,y+6,170,26,10);
            var slider=new TrackBar{Bounds=new Rectangle(190,y,415,40),Minimum=min,Maximum=max,TickStyle=TickStyle.None,Value=Math.Max(min,Math.Min(max,(int)initial)),AccessibleName=name+" slider"};parent.Controls.Add(slider);
            var value=LabNumber(parent,name,638,y+3,145,min,max,initial,0);
            slider.ValueChanged+=delegate{value.Value=slider.Value;};value.ValueChanged+=delegate{slider.Value=(int)value.Value;};return value;
        }
        static string EffectName(string shader)
        {
            switch(shader)
            {
                case "":return "Normal colors";case "invert":return "Inverted colors";case "grayscale":return "Black and white";
                case "auto_toon":return "Cartoon";case "nightvision":return "Night vision";case "acidtrip":return "Acid trip";
                case "asciiart":return "ASCII art";case "sketchy":return "Pencil sketch";case "sepia":return "Vintage sepia";
                default:return shader.Replace('_',' ');
            }
        }
        internal Form CreateFunLab(Game game)
        {
            bool resort=game.Id.StartsWith("RZT");
            var dialog=new Form{Text="Fun controls - "+game.Title,ClientSize=new Size(900,735),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(15,23,35),ForeColor=Color.White,Font=new Font("Segoe UI",10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
            LabelAt(dialog,resort?"Resort playground":"Play your way",24,17,840,42,23,Color.White);
            LabLabel(dialog,game.Title+"  /  "+game.Id+"  /  "+(game.Revision>=0?"revision "+game.Revision:"game file missing"),26,66,840,26,10);
            var tabs=new TabControl{Bounds=new Rectangle(24,105,852,520),Name="FunLabTabs"};dialog.Controls.Add(tabs);
            Func<string,TabPage> tab=delegate(string name){var page=new TabPage(name){BackColor=dialog.BackColor,ForeColor=Color.White};tabs.TabPages.Add(page);return page;};
            var speedTab=tab("Speed & looks");TabPage toysTab=resort?tab("Resort toys"):null;TabPage motionTab=resort?tab("Motion tuning"):null;
            var cheatsTab=tab("All cheats");var liveTab=tab("Live tools");
            var feedback=LabLabel(dialog,"Speed, looks and cheats apply on the next game launch. Motion tuning uses Sync controls.",26,636,848,36,9);
            var prefs=FunLabData.Read(game);var codes=FunData.Load(game);

            LabLabel(speedTab,"HOW FAST?",20,15,800,26,10);
            var speed=LabNumber(speedTab,"Custom speed multiplier",20,50,208,.05m,1000,prefs.Speed==0?1:prefs.Speed,2);speed.Font=new Font("Segoe UI Semibold",25);speed.Height=54;speed.Increment=.25m;
            var target=LabelAt(speedTab,"",250,58,560,42,20,Color.White);
            var unlimited=LabCheck(speedTab,"Unlimited - run as fast as this PC can",20,211,410,prefs.Speed==0);
            var liveSpeed=ButtonAt(speedTab,"Apply speed live",545,207,254,35,async delegate{try{await NativeBridge.Call("speed_set",new {speed=unlimited.Checked?0:speed.Value});feedback.Text="Live speed applied directly to Dolphin.";}catch(Exception ex){feedback.Text=ex.Message;}},true);
            liveSpeed.Enabled=NativeBridge.Available;
            Action showTarget=delegate{speed.Enabled=!unlimited.Checked;target.Text=FunLabData.SpeedLabel(unlimited.Checked?0:speed.Value);};
            unlimited.CheckedChanged+=delegate{showTarget();};speed.ValueChanged+=delegate{showTarget();};showTarget();
            decimal[] multipliers={.25m,.5m,1,2,5,10,20,50,100,0};
            for(int i=0;i<multipliers.Length;i++)
            {
                decimal multiplier=multipliers[i];string name=multiplier==0?"Unlimited":multiplier==1?"1x - normal":multiplier.ToString("0.##",CultureInfo.InvariantCulture)+"x";
                ButtonAt(speedTab,name,20+(i%5)*160,119+(i/5)*43,151,35,delegate{unlimited.Checked=multiplier==0;if(multiplier>0)speed.Value=multiplier;showTarget();},false);
            }
            LabLabel(speedTab,"Custom range: 0.05x - 1000x. These are speed targets, not a promise of actual performance.",20,247,795,29,9);
            LabLabel(speedTab,"Visual effect",20,279,350,25,10);LabLabel(speedTab,"Rendering resolution",425,279,370,25,10);
            var effect=LabCombo(speedTab,"Visual effect",20,307,375,33);var shaders=new List<string>{""};
            var installedShaders=FunLabData.Shaders();foreach(string favorite in new[]{"auto_toon","invert","grayscale","acidtrip","nightvision","asciiart","sketchy","sepia"})if(installedShaders.Contains(favorite))shaders.Add(favorite);
            shaders.AddRange(installedShaders.Where(x=>!shaders.Contains(x)));
            if(!shaders.Contains(prefs.Shader))shaders.Add(prefs.Shader);
            foreach(string shader in shaders)effect.Items.Add(EffectName(shader));effect.SelectedIndex=shaders.IndexOf(prefs.Shader);
            var resolution=LabCombo(speedTab,"Rendering resolution",425,307,374,33);var scales=new List<int>{1,2,3,4,6,8,12};if(!scales.Contains(prefs.Resolution))scales.Add(prefs.Resolution);
            foreach(int scale in scales)resolution.Items.Add(scale==1?"Native - most speed":scale==2?"720p":scale==3?"1080p":scale==4?"1440p":scale==6?"4K":scale+"x native rendering");resolution.SelectedIndex=scales.IndexOf(prefs.Resolution);
            var wire=LabCheck(speedTab,"Wireframe",20,351,175,prefs.Wireframe);var fog=LabCheck(speedTab,"Remove fog",215,351,175,prefs.RemoveFog);
            var vsync=LabCheck(speedTab,"VSync",425,351,175,prefs.VSync);var mute=LabCheck(speedTab,"Mute game audio",610,351,200,prefs.Muted);
            var fps=LabCheck(speedTab,"Show FPS",20,395,175,prefs.ShowFps);var speedOverlay=LabCheck(speedTab,"Show actual speed",215,395,200,prefs.ShowSpeed);
            ButtonAt(speedTab,"Speed-first graphics",425,395,374,35,delegate{resolution.SelectedIndex=scales.IndexOf(1);vsync.Checked=false;effect.SelectedIndex=0;wire.Checked=false;feedback.Text="Staged native resolution, VSync off and normal colors. Save to use them next launch.";},false);
            LabLabel(speedTab,"High speed accelerates the whole game and its audio. Native resolution can leave more room for speed.",20,444,790,34,9);
            Func<LabPreferences> collect=delegate{return new LabPreferences{Speed=unlimited.Checked?0:speed.Value,Shader=shaders[effect.SelectedIndex],Resolution=scales[resolution.SelectedIndex],Wireframe=wire.Checked,RemoveFog=fog.Checked,ShowFps=fps.Checked,ShowSpeed=speedOverlay.Checked,VSync=vsync.Checked,Muted=mute.Checked};};

            var codeList=new CheckedListBox{Bounds=new Rectangle(20,95,790,225),BackColor=Color.FromArgb(22,33,49),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,CheckOnClick=true,AccessibleName="Game cheat switches"};cheatsTab.Controls.Add(codeList);
            LabLabel(cheatsTab,"Community codes for "+game.Id+". Revision compatibility is not verified; read each code's notes.",20,17,790,37,9);
            var search=new TextBox{Bounds=new Rectangle(20,57,790,28),AccessibleName="Search cheats"};cheatsTab.Controls.Add(search);
            var notes=new TextBox{Bounds=new Rectangle(20,330,790,94),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=dialog.BackColor,ForeColor=LabInk,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",9)};cheatsTab.Controls.Add(notes);
            bool filling=false;var toyChecks=new Dictionary<string,CheckBox>();
            Action syncToys=delegate{filling=true;foreach(var pair in toyChecks){var code=codes.FirstOrDefault(x=>x.Name==pair.Key);pair.Value.Enabled=code!=null;pair.Value.Checked=code!=null && code.Enabled;}filling=false;};
            Action refill=delegate{filling=true;codeList.Items.Clear();foreach(var code in codes.Where(x=>(x.Name+" "+String.Join(" ",x.Notes)).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0))codeList.Items.Add(code,code.Enabled);filling=false;syncToys();};
            codeList.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){if(!filling){((FunCode)codeList.Items[e.Index]).Enabled=e.NewValue==CheckState.Checked;syncToys();}};
            codeList.SelectedIndexChanged+=delegate{var code=codeList.SelectedItem as FunCode;notes.Text=code==null?"":(String.IsNullOrEmpty(code.Creator)?"":"By "+code.Creator+Environment.NewLine)+String.Join(Environment.NewLine,code.Notes);};
            search.TextChanged+=delegate{refill();notes.Text="";};
            ButtonAt(cheatsTab,"Add a code",20,437,250,35,delegate{if(AddFunCode(game)){codes=FunData.Load(game);refill();}},false);
            ButtonAt(cheatsTab,"Refresh catalog",290,437,250,35,async delegate{try{feedback.Text="Refreshing "+game.Id+" codes...";int count=await FunData.RefreshCatalog(game);var staged=codes.ToDictionary(x=>x.Format+":"+x.Name,x=>x.Enabled);codes=FunData.Load(game);foreach(var c in codes){bool state;if(staged.TryGetValue(c.Format+":"+c.Name,out state))c.Enabled=state;}refill();feedback.Text=count+" complete catalog codes loaded. Save your switches to apply next launch.";}catch(Exception ex){feedback.Text=ex.Message;}},false);
            ButtonAt(cheatsTab,"Turn all off",560,437,250,35,delegate{foreach(var code in codes)code.Enabled=false;refill();feedback.Text="All cheat switches staged OFF. Save to apply next launch.";},false);

            if(resort)
            {
                LabLabel(toysTab,"Pick toys, then Save and relaunch. Community codes; revision compatibility is not verified.",20,15,790,39,10);
                string[][] toys={
                    new[]{"Endless cycling stamina","infinite cycling stamina","Pedal without running out of energy."},
                    new[]{"Cycling: always first","Cycling Always 1st Place","Finish-line bragging rights."},
                    new[]{"Flyover teleporter","Island Flyover Teleporter","Wii 2 saves a location; Minus teleports back."},
                    new[]{"Golf ball puppet","Control P1 Golf Ball (P1 Wiimote)","Move P1's ball with Wii buttons. Read All cheats notes."},
                    new[]{"Swordplay endless health","Infinite Health- Swordsplay Showdown","Keep fighting in Showdown."},
                    new[]{"Dogfight extra time","Reset Dogfight Game Timer back to 3 Minutes of Time","Wii Minus + 1 resets the clock to 3 minutes."},
                    new[]{"Table tennis score tricks","Make Zero and Match Point in Table Tennis Match","Wii Minus / 2 controls score tricks. See code notes."},
                    new[]{"Basketball score boost","Basketball Pickup Points","Changes the pickup-game points value."}
                };
                for(int i=0;i<toys.Length;i++)
                {
                    var toy=toys[i];var code=codes.FirstOrDefault(x=>x.Name==toy[1]);
                    var card=new DeckCard{Bounds=new Rectangle(20+(i%2)*402,65+(i/2)*101,388,91),Fill=Color.FromArgb(21,33,50)};toysTab.Controls.Add(card);
                    var check=LabCheck(card,toy[0],13,8,365,code!=null && code.Enabled);check.Font=new Font("Segoe UI Semibold",10);check.Enabled=code!=null;
                    LabLabel(card,code==null?"Not available in this game's catalog.":toy[2],14,41,360,43,9);
                    if(code!=null){string codeName=code.Name;toyChecks[codeName]=check;check.CheckedChanged+=delegate{if(!filling){var current=codes.FirstOrDefault(x=>x.Name==codeName);if(current!=null)current.Enabled=check.Checked;refill();}};}
                }
                BuildMotionTab(motionTab,game,feedback);
            }
            refill();
            BuildLiveTab(liveTab,game,feedback);
            var saveAll=ButtonAt(dialog,"Save speed, looks & cheat switches",25,681,435,40,delegate{try{var value=collect();FunLabData.Save(game,codes,value);feedback.Text="Saved "+FunLabData.SpeedLabel(value.Speed)+" for "+game.Title+". Relaunch the game to apply speed, looks and cheats.";}catch(Exception ex){feedback.Text=ex.Message;}},true);
            tabs.SelectedIndexChanged+=delegate{bool motionSelected=motionTab!=null && tabs.SelectedTab==motionTab;saveAll.Enabled=!motionSelected;saveAll.Text=motionSelected?"Motion uses its own Save button above":"Save speed, looks & cheat switches";};
            ButtonAt(dialog,"Close",741,681,135,40,delegate{dialog.Close();},false);
            PanelTheme.Apply(dialog);return dialog;
        }

        void BuildMotionTab(TabPage page,Game game,Label feedback)
        {
            LabLabel(page,"Tune each Resort event for both players. Your controller assignments and button bindings stay in place.",20,14,790,38,10);
            var events=Store.Modes(game);var picker=LabCombo(page,"Resort event to tune",20,63,365,32);foreach(string key in events)picker.Items.Add(Store.FindTemplate(key).Title);
            var values=new[]{MotionSlider(page,"Swing strength",0,1,40,16),MotionSlider(page,"Return / reset speed",1,1,40,2),MotionSlider(page,"Swing travel",2,1,100,50),MotionSlider(page,"Swing arc (degrees)",3,1,180,90),MotionSlider(page,"Spin / tilt strength",4,0,180,45),MotionSlider(page,"Stick deadzone (%)",5,0,40,12)};
            var invert=LabCheck(page,"Invert bowling spin",20,439,355,false);
            Action<MotionPreferences> display=delegate(MotionPreferences p){decimal[] numbers={p.Strength,p.ReturnSpeed,p.Distance,p.Arc,p.Spin,p.Deadzone};for(int i=0;i<values.Length;i++)values[i].Value=Math.Max(values[i].Minimum,Math.Min(values[i].Maximum,numbers[i]));invert.Checked=p.InvertSpin;};
            picker.SelectedIndexChanged+=delegate{display(FunLabData.ReadMotion(FunLabData.MotionSource(game,events[picker.SelectedIndex])));invert.Enabled=events[picker.SelectedIndex]=="resort-bowling";};
            picker.SelectedIndex=Math.Max(0,events.IndexOf(Store.Choice(game).Mode));
            ButtonAt(page,"Gentle",410,63,119,32,delegate{display(new MotionPreferences{Strength=8,ReturnSpeed=2,Distance=35,Arc=60,Spin=25,Deadzone=12,InvertSpin=invert.Checked});},false);
            ButtonAt(page,"Classic feel",545,63,119,32,delegate{display(new MotionPreferences{InvertSpin=invert.Checked});},false);
            ButtonAt(page,"Wild",680,63,119,32,delegate{display(new MotionPreferences{Strength=40,ReturnSpeed=12,Distance=100,Arc=180,Spin=120,Deadzone=8,InvertSpin=invert.Checked});},false);
            LabLabel(page,"These tune the emulated motion; each sport still decides how it reacts.",20,105,790,25,9);
            ButtonAt(page,"Save this event's motion tuning",425,437,374,36,delegate
            {
                try
                {
                    var p=new MotionPreferences{Strength=values[0].Value,ReturnSpeed=values[1].Value,Distance=values[2].Value,Arc=values[3].Value,Spin=values[4].Value,Deadzone=values[5].Value,InvertSpin=invert.Checked};
                    string key=events[picker.SelectedIndex];FunLabData.SaveMotion(game,key,p);
                    feedback.Text="Saved "+Store.FindTemplate(key).Title+" tuning for both players. Select that event and click Sync controls in the main panel.";
                }catch(Exception ex){feedback.Text=ex.Message;}
            },true);
        }

        void BuildLiveTab(TabPage page,Game game,Label feedback)
        {
            bool canRun=!game.Missing && (NativeBridge.Available || Runtime.GameWindow(game)!=IntPtr.Zero && Store.HotkeysReady);
            LabLabel(page,canRun?"Live controls for the running game. Exact custom speed targets are saved in Speed & looks.":"Launch this game to unlock live tools. New shortcut bindings may require restarting Dolphin once.",20,16,790,48,10);
            string[] labels={"Slower - 10%","Faster + 10%","Pause / resume","Screenshot","Quick save - slot 10","Load quick save","Free camera","Mute / unmute"};
            for(int i=0;i<labels.Length;i++)
            {
                int action=i;var button=ButtonAt(page,labels[i],20+(i%2)*402,82+(i/2)*72,388,56,async delegate
                {
                    try
                    {
                        if(action==5 && !System.IO.File.Exists(FunData.SnapshotFile(game)))throw new Exception("Create a slot-10 quick save first.");
                        if(action==4 && System.IO.File.Exists(FunData.SnapshotFile(game)))
                        {string copy=Path.Combine(Store.AppRoot,"Backups","Quick saves",game.Id,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".s10");Directory.CreateDirectory(Path.GetDirectoryName(copy));System.IO.File.Copy(FunData.SnapshotFile(game),copy);}
                        await Runtime.SendFunKey(game,action);feedback.Text=action==6?"Free camera: Shift + WASD / Q / E; hold left mouse to look; Shift + R resets.":"Sent "+labels[action]+". Check Dolphin's in-game display.";
                    }catch(Exception ex){feedback.Text=ex.Message;}
                },false);button.Enabled=canRun;
            }
            LabLabel(page,"Quick saves use slot 10; its previous file is backed up before replacing it. A normal in-game save is separate.",20,386,790,43,9);
            LabLabel(page,"Exact speed, color effects and community cheats apply after relaunching the game.",20,437,790,35,9);
        }

        internal static void RenderFunLabPreview()
        {
            string folder=Path.Combine(Store.AppRoot,"Preview");Directory.CreateDirectory(folder);
            var game=Library.Scan().First(x=>x.Id=="RZTE01");
            using(var panel=new PanelForm())using(var dialog=panel.CreateFunLab(game))
            {
                // Build and render offscreen controls. Never show a window or send desktop input.
                var create=typeof(Control).GetMethod("CreateControl",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(bool)},null);
                Action<Control> prepare=null;prepare=delegate(Control control){create.Invoke(control,new object[]{true});foreach(Control child in control.Controls)prepare(child);};
                prepare(dialog);var tabs=dialog.Controls.OfType<TabControl>().Single();
                for(int i=0;i<tabs.TabPages.Count;i++)
                {
                    tabs.SelectedIndex=i;prepare(dialog);dialog.PerformLayout();
                    using(var bitmap=new Bitmap(dialog.Width,dialog.Height))
                    {
                        dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                        // Hidden native ComboBoxes omit their selected item from WM_PRINT.
                        // Composite the same selected text for the offscreen layout preview.
                        using(var g=Graphics.FromImage(bitmap))
                        foreach(var combo in tabs.SelectedTab.Controls.OfType<ComboBox>())
                        {
                            Point point=combo.Location;Control parent=combo.Parent;
                            while(parent!=dialog){point.Offset(parent.Location);parent=parent.Parent;}
                            int border=(dialog.Width-dialog.ClientSize.Width)/2;
                            point.Offset(border,dialog.Height-dialog.ClientSize.Height-border);
                            var rect=new Rectangle(point.X+2,point.Y+2,combo.Width-23,combo.Height-4);
                            using(var fill=new SolidBrush(PanelTheme.Base))g.FillRectangle(fill,rect);
                            TextRenderer.DrawText(g,Convert.ToString(combo.SelectedItem),combo.Font,rect,PanelTheme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                        }
                        bitmap.Save(Path.Combine(folder,"fun-lab-"+i+".png"),ImageFormat.Png);
                    }
                }
            }
        }
    }
}
