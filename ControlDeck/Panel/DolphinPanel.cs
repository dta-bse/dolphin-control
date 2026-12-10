using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DolphinPanel
{
    public sealed class Template
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string File { get; set; }
        public string Kind { get; set; }
        public string Help { get; set; }
        public bool NeedsTuning { get; set; }
        public string LayoutTitle { get { return Key.StartsWith("sports-") ? "Wii Sports / " + Title : Key.StartsWith("resort-") ? "Resort / " + Title : Key=="gamecube" ? "GameCube / Xbox controller" : Key=="mario-kart" ? "Mario Kart Wii / Xbox controller" : Key=="nsmb" ? "New Super Mario Bros. Wii / Xbox" : Key=="galaxy" ? "Super Mario Galaxy / Xbox" : Title; } }
        public override string ToString() { return Title; }
    }
    public sealed class Game
    {
        public int Revision { get; set; }
        public Game(){Revision=-1;Id="";}
        public string Id { get; set; }
        public string Title { get; set; }
        public string Path { get; set; }
        public string InternalName { get; set; }
        public bool IsGameCube { get; set; }
        public string Managed { get; set; }
        public string Artwork { get; set; }
        public string DisplayLayout { get; set; }
        public string Rating { get; set; }
        public string Platform { get { return Managed ?? (IsGameCube ? "GameCube" : "Wii"); } }
        public bool Missing { get { return String.IsNullOrEmpty(Path) || !System.IO.File.Exists(Path); } }
        public bool IsSports { get { return Id.StartsWith("RSP") || Id.StartsWith("RZT"); } }
        public string StateKey { get { return Missing ? Id : System.IO.Path.GetFullPath(Path).ToLowerInvariant(); } }
        public override string ToString() { return Title + (Missing ? "  ·  NOT INSTALLED" : ""); }
    }
    public sealed class GameChoice
    {
        public string Mode { get; set; }
        public int Players { get; set; }
        public int[] Devices { get; set; }
        public Dictionary<string, string> Overrides { get; set; }
        public GameChoice() { Players = 1; Devices = new[] { 0, 1, 2, 3 }; Overrides = new Dictionary<string, string>(); }
    }
    public sealed class Settings
    {
        public List<string> ExtraFolders { get; set; }
        public Dictionary<string, GameChoice> Games { get; set; }
        public string LastGame { get; set; }
        public bool AlwaysOnTop { get; set; }
        public Settings() { ExtraFolders = new List<string>(); Games = new Dictionary<string, GameChoice>(); }
    }
    public sealed class Ini
    {
        public List<string> Lines;
        public Ini(string path) { Lines = System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path).ToList() : new List<string>(); }
        public string Get(string section, string key, string fallback)
        {
            bool inside = false;
            foreach (string line in Lines)
            {
                string s = line.Trim();
                if (s.StartsWith("[")) { inside = String.Equals(s, "[" + section + "]", StringComparison.OrdinalIgnoreCase); continue; }
                int eq = s.IndexOf('=');
                if (inside && eq >= 0 && String.Equals(s.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) return s.Substring(eq + 1).Trim();
            }
            return fallback;
        }
        public void Set(string section, string key, string value)
        {
            int start = Lines.FindIndex(x => String.Equals(x.Trim(), "[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (start < 0) { if (Lines.Count > 0) Lines.Add(""); Lines.Add("[" + section + "]"); start = Lines.Count - 1; }
            int end = start + 1;
            while (end < Lines.Count && !Lines[end].TrimStart().StartsWith("[")) end++;
            bool found = false;
            for (int i = end - 1; i > start; i--)
            {
                int eq = Lines[i].IndexOf('=');
                if (eq < 0 || !String.Equals(Lines[i].Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                if (!found) { Lines[i] = key + " = " + value; found = true; }
                else Lines.RemoveAt(i);
            }
            if (!found) Lines.Insert(end, key + " = " + value);
        }
        public Dictionary<string,string> Section(string section)
        {
            var result = new Dictionary<string,string>(); bool inside = false;
            foreach (string line in Lines)
            {
                string s = line.Trim();
                if (s.StartsWith("[")) { inside = s.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase); continue; }
                int eq = s.IndexOf('=');
                if (inside && eq >= 0 && !s.StartsWith("#") && !s.StartsWith(";")) result[s.Substring(0,eq).Trim()] = s.Substring(eq+1).Trim();
            }
            return result;
        }
        public void Save(string path) { Store.Atomic(path, String.Join(Environment.NewLine, Lines) + Environment.NewLine); }
    }
    public static class Store
    {
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
        public static readonly string AppRoot = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string Root = Environment.GetEnvironmentVariable("DOLPHIN_ROOT") ?? Directory.GetParent(AppRoot).FullName;
        public static readonly string User = System.IO.Path.Combine(Root, "Dolphin-x64", "User");
        public static readonly string Dolphin = System.IO.Path.Combine(Root, "Dolphin-x64", "Dolphin.exe");
        public static readonly string Config = System.IO.Path.Combine(User, "Config");
        public static Settings State;
        public static List<Template> Templates;
        public static bool HotkeysReady;
        public static void Atomic(string path, string text)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            string temp = path + ".panel-tmp";
            System.IO.File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (System.IO.File.Exists(path)) System.IO.File.Replace(temp, path, null);
            else System.IO.File.Move(temp, path);
        }
        public static void Log(string message) { System.IO.File.AppendAllText(System.IO.Path.Combine(AppRoot, "panel.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine); }
        public static void Load()
        {
            Templates = Json.Deserialize<List<Template>>(System.IO.File.ReadAllText(System.IO.Path.Combine(AppRoot, "templates.json")));
            string path = System.IO.Path.Combine(AppRoot, "settings.json");
            try { State = System.IO.File.Exists(path) ? Json.Deserialize<Settings>(System.IO.File.ReadAllText(path)) : new Settings(); }
            catch { if (System.IO.File.Exists(path)) System.IO.File.Copy(path, path + ".invalid-" + DateTime.Now.ToString("yyyyMMddHHmmss")); State = new Settings(); }
            if (State == null) State = new Settings();
            var normalized=new Dictionary<string,GameChoice>();
            foreach(var pair in State.Games){string key=pair.Key;try{if(key.Contains(":"))key=System.IO.Path.GetFullPath(key).ToLowerInvariant();}catch{}normalized[key]=pair.Value;}State.Games=normalized;
        }
        public static void Save() { Atomic(System.IO.Path.Combine(AppRoot, "settings.json"), Json.Serialize(State)); }
        public static void ConfigureHotkeys()
        {
            string path = System.IO.Path.Combine(Config, "Hotkeys.ini");
            var ini = new Ini(path); bool changed = false;
            if (!System.IO.File.Exists(path))
            {
                ini.Set("Hotkeys","Device","DInput/0/Keyboard Mouse");
                var defaults=new Dictionary<string,string> {
                    {"General/Open","@(Ctrl+O)"},{"General/Toggle Pause","F10"},{"General/Stop","ESCAPE"},
                    {"General/Toggle Fullscreen","@(Alt+RETURN)"},{"General/Take Screenshot","F9"},
                    {"General/Open Achievements","@(Alt+A)"},{"Stepping/Step Into","F11"},
                    {"Stepping/Step Over","@(Shift+F10)"},{"Stepping/Step Out","@(Shift+F11)"},
                    {"Breakpoint/Toggle Breakpoint","@(Shift+F9)"},{"Emulation Speed/Disable Emulation Speed Limit","TAB"},
                    {"Other State Hotkeys/Undo Load State","F12"},{"Other State Hotkeys/Undo Save State","@(Shift+F12)"},
                    {"GBA Core/Load ROM","@(`Ctrl`+`Shift`+`O`)"},{"GBA Core/Unload ROM","@(`Ctrl`+`Shift`+`W`)"},
                    {"GBA Core/Reset","@(`Ctrl`+`Shift`+`R`)"},{"GBA Volume/Volume Down","`SUBTRACT`"},
                    {"GBA Volume/Volume Up","`ADD`"},{"GBA Volume/Volume Toggle Mute","`M`"},
                    {"USB Emulation Devices/Show Skylanders Portal","@(Ctrl+P)"},{"USB Emulation Devices/Show Infinity Base","@(Ctrl+I)"}
                };
                foreach(var pair in defaults)ini.Set("Hotkeys",pair.Key,pair.Value);
                for(int i=1;i<=8;i++){ini.Set("Hotkeys","Load State/Load State Slot "+i,"F"+i);ini.Set("Hotkeys","Save State/Save State Slot "+i,"@(Shift+F"+i+")");}
                for(int i=1;i<=4;i++){ini.Set("Hotkeys","Wii/Connect Wii Remote "+i,"@(Alt+F"+(i+4)+")");ini.Set("Hotkeys","GBA Window Size/"+i+"x","`NUMPAD"+i+"`");}
                ini.Set("Hotkeys","Wii/Connect Balance Board","@(Alt+F9)");
                changed=true;
            }
            for (int i = 0; i < 4; i++)
            {
                string key = "Controller Profile " + (i+1) + "/Next Game Profile";
                string value = FunHotkeys.ProfileExpression(i);
                if (ini.Get("Hotkeys",key,"") != value) { ini.Set("Hotkeys",key,value); changed = true; }
            }
            if (changed)
            {
                if (System.IO.File.Exists(path)) Backup(path, "Hotkeys.ini");
                ini.Save(path);
            }
            HotkeysReady = !changed || Runtime.Dolphins().Length == 0;
        }
        public static void Backup(string path, string name)
        {
            string target = System.IO.Path.Combine(AppRoot, "Backups", name + ".before-panel");
            if (!System.IO.File.Exists(target)) { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)); System.IO.File.Copy(path,target); }
        }
        public static List<string> Modes(Game game)
        {
            if(game.IsGameCube)return new List<string>{"gamecube"};
            if (game.Id.StartsWith("RSP")) return new List<string> {"sports-bowling","sports-tennis","sports-baseball","sports-golf","sports-boxing"};
            if (game.Id.StartsWith("RZT")) return new List<string> {"resort-bowling","resort-archery","resort-swordplay","resort-table-tennis","resort-frisbee","resort-basketball","resort-golf","resort-wakeboarding","resort-power-cruising","resort-canoeing","resort-cycling","resort-air-sports"};
            if (game.Id.StartsWith("RMC")) return new List<string> {"mario-kart"};
            if (game.Id.StartsWith("SMN")) return new List<string> {"nsmb"};
            if (game.Id.StartsWith("SB4")) return new List<string> {"galaxy"};
            if (game.Id.StartsWith("RM8")) return new List<string> {"mario-party-eight"};
            if (game.Id.StartsWith("RLG")) return new List<string> {"lego-saga"};
            if (game.Id.StartsWith("RMG")) return new List<string> {game.Path != null && game.Path.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ? "classic" : "galaxy"};
            return new List<string> {"wii-nunchuk"};
        }
        public static Template FindTemplate(string key) { return Templates.First(x => x.Key == key); }
        public static GameChoice Choice(Game game)
        {
            GameChoice choice;
            if (!State.Games.TryGetValue(game.StateKey, out choice))
            {
                choice = new GameChoice {Mode = Modes(game)[0], Players = game.IsSports || game.Id.StartsWith("RMC") || game.Id.StartsWith("SMN") ? 2 : 1};
                State.Games[game.StateKey] = choice;
            }
            if (choice.Devices == null || choice.Devices.Length != 4) choice.Devices = new[] {0,1,2,3};
            if (choice.Overrides == null) choice.Overrides = new Dictionary<string,string>();
            if (game.IsGameCube && choice.Mode=="wii-nunchuk")
            {
                // The old ID-prefix heuristic assigned some GameCube discs a Wii mode.
                string previous;
                if (!choice.Overrides.ContainsKey("gamecube") && choice.Overrides.TryGetValue(choice.Mode,out previous)
                    && Templates.Any(t=>t.Key==previous && t.Kind=="GC")) choice.Overrides["gamecube"]=previous;
                choice.Mode="gamecube";
            }
            if (!Templates.Any(x=>x.Key==choice.Mode)) choice.Mode = Modes(game)[0];
            return choice;
        }
        public static Template Effective(Game game, GameChoice choice)
        {
            string key;
            if(choice.Overrides.TryGetValue(choice.Mode,out key)){
                var selected=Templates.FirstOrDefault(t=>t.Key==key && (!game.IsGameCube || t.Kind=="GC"));
                if(selected!=null)return selected;
            }
            return FindTemplate(game.IsGameCube?"gamecube":choice.Mode);
        }
        public static string ProfileName(Game game, int player) { return "Dolphin Panel/" + game.Id + "/Player " + (player+1); }
        public static string ProfilePath(Game game, int player, string kind) { return System.IO.Path.Combine(Config,"Profiles",kind=="GC"?"GCPad":"Wiimote",ProfileName(game,player).Replace('/',System.IO.Path.DirectorySeparatorChar)+".ini"); }
        public static void Apply(Game game)
        {
            if (!Regex.IsMatch(game.Id, "^[A-Z0-9]{6}$")) throw new Exception("This file does not have a supported six-character Dolphin game ID.");
            GameChoice choice = Choice(game); Template template = Effective(game,choice);
            string templatePath = System.IO.Path.Combine(AppRoot,"Profiles",template.File);
            var source = new Ini(templatePath);
            string gamePath = System.IO.Path.Combine(User,"GameSettings",game.Id+".ini");
            if (System.IO.File.Exists(gamePath)) Backup(gamePath,game.Id+".ini");
            var ini = new Ini(gamePath);
            for (int i=0;i<4;i++)
            {
                string profilePath=ProfilePath(game,i,template.Kind);
                var profile = new Ini(templatePath);
                profile.Set("Profile","Device","XInput/"+choice.Devices[i]+"/Gamepad");
                profile.Save(profilePath);
                ini.Set("Controls",(template.Kind=="GC"?"PadProfile":"WiimoteProfile")+(i+1),ProfileName(game,i));
                ini.Set("Controls","WiimoteSource"+i,template.Kind=="Wii" && i<choice.Players ? "1":"0");
                ini.Set("Controls","PadType"+i,template.Kind=="GC" && i<choice.Players ? "6":"0");
            }
            ini.Save(gamePath);
            State.LastGame=game.StateKey; Save();
            Log("saved " + game.Id + " " + choice.Mode + " template=" + template.Key + " players=" + choice.Players);
        }
    }
    public static class Library
    {
        static readonly string[] Extensions = {".iso",".rvz",".wbfs",".gcz",".ciso",".wia",".gcm",".wad",".json"};
        static IEnumerable<string> Walk(string dir)
        {
            string[] files,dirs;
            try { files=Directory.GetFiles(dir); dirs=Directory.GetDirectories(dir); } catch { yield break; }
            foreach(string file in files) if(Extensions.Contains(System.IO.Path.GetExtension(file).ToLowerInvariant())) yield return file;
            foreach(string sub in dirs)
            {
                if ((System.IO.File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0) continue;
                foreach(string file in Walk(sub)) yield return file;
            }
        }
        internal static Func<string,string> TestHeaderReader;
        static string Header(string path)
        {
            var start=new ProcessStartInfo(System.IO.Path.Combine(Store.Root,"Dolphin-x64","DolphinTool.exe"),"header -j -i \""+path+"\"") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var proc=Process.Start(start))
            {
                Task<string> output=proc.StandardOutput.ReadToEndAsync(), error=proc.StandardError.ReadToEndAsync();
                if(!proc.WaitForExit(10000)) { proc.Kill(); throw new Exception("Dolphin took too long reading "+System.IO.Path.GetFileName(path)); }
                string text=output.Result;
                if(proc.ExitCode!=0) throw new Exception(error.Result);
                return text;
            }
        }
        public static Game Read(string path)
        {
            path=System.IO.Path.GetFullPath(path);
            string actual=path,title=null;
            if(path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
            {
                var descriptor=Store.Json.Deserialize<Dictionary<string,object>>(System.IO.File.ReadAllText(path));
                if(!descriptor.ContainsKey("type") || Convert.ToString(descriptor["type"])!="dolphin-game-mod-descriptor") return null;
                actual=Convert.ToString(descriptor["base-file"]);
                if(!System.IO.Path.IsPathRooted(actual)) actual=System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),actual));
                if(descriptor.ContainsKey("display-name")) title=Convert.ToString(descriptor["display-name"]);
            }
            var header=Store.Json.Deserialize<Dictionary<string,object>>(TestHeaderReader==null?LibraryCache.Read(actual,Header):TestHeaderReader(actual));
            string id=Convert.ToString(header["game_id"]),name=Convert.ToString(header["internal_name"]);
            if(!Regex.IsMatch(id,"^[A-Z0-9]{6}$")) return null;
            if(title==null)
            {
                title=System.IO.Path.GetFileNameWithoutExtension(path);
                title=Regex.Replace(title,@"\s*\([^)]*\)|\s*\[[^]]*\]","").Trim();
                if(id.StartsWith("GLM")) title="Luigi's Mansion";
                if(id.StartsWith("PZL") && !String.IsNullOrWhiteSpace(name)) title=name;
                if(id.StartsWith("RMC")) title="Mario Kart Wii";
                if(id.StartsWith("SMN")) title="New Super Mario Bros. Wii";
                if(id.StartsWith("RMG")) title="Super Mario Galaxy";
                if(id.StartsWith("RSP")) title="Wii Sports";
                if(id.StartsWith("RZT")) title="Wii Sports Resort";
            }
            // Older DolphinTool builds omit is_wii. Their Wii disc metadata includes a title ID.
            bool isGameCube=header.ContainsKey("is_wii") ? !Convert.ToBoolean(header["is_wii"]) :
                !header.ContainsKey("title_id") && (id.StartsWith("G") || id.StartsWith("P") || id.StartsWith("D"));
            return new Game {Id=id,Title=title,Path=path,InternalName=name,IsGameCube=isGameCube,Revision=header.ContainsKey("revision")?Convert.ToInt32(header["revision"]):-1};
        }
        public static bool SyncToDolphin()
        {
            if(Runtime.Dolphins().Length>0)return false;
            string path=System.IO.Path.Combine(Store.Config,"Dolphin.ini");var ini=new Ini(path);int count;Int32.TryParse(ini.Get("General","ISOPaths","0"),out count);
            var folders=new List<string>();
            for(int i=0;i<count;i++){string folder=ini.Get("General","ISOPath"+i,"");if(!String.IsNullOrWhiteSpace(folder))folders.Add(System.IO.Path.GetFullPath(folder));}
            int before=folders.Count;
            foreach(string folder in Store.State.ExtraFolders.Concat(new[]{System.IO.Path.Combine(Store.Root,"ROMS")}))
            {string normalized=System.IO.Path.GetFullPath(folder);if(Directory.Exists(normalized) && !folders.Any(x=>x.Equals(normalized,StringComparison.OrdinalIgnoreCase)))folders.Add(normalized);}
            if(folders.Count!=before)
            {
                Store.Backup(path,"Library-Dolphin.ini");for(int i=0;i<folders.Count;i++)ini.Set("General","ISOPath"+i,folders[i]);ini.Set("General","ISOPaths",folders.Count.ToString());ini.Set("General","RecursiveISOPaths","True");ini.Save(path);
            }
            return true;
        }
        public static List<Game> Scan()
        {
            var folders=new HashSet<string>(Store.State.ExtraFolders.Select(x=>System.IO.Path.GetFullPath(x)),StringComparer.OrdinalIgnoreCase);
            var ini=new Ini(System.IO.Path.Combine(Store.Config,"Dolphin.ini"));
            int count; if(!Int32.TryParse(ini.Get("General","ISOPaths","0"),out count)) count=0;
            for(int i=0;i<count;i++) { string dir=ini.Get("General","ISOPath"+i,""); if(Directory.Exists(dir)) folders.Add(System.IO.Path.GetFullPath(dir)); }
            folders.Add(System.IO.Path.Combine(Store.Root,"ROMS"));
            return ScanFolders(folders);
        }
        internal static List<Game> ScanFolders(IEnumerable<string> folders)
        {
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase); var games=new List<Game>();
            foreach(string dir in folders.Where(Directory.Exists))
            foreach(string file in Walk(dir))
            {
                if(!paths.Add(System.IO.Path.GetFullPath(file))) continue;
                try { Game game=Read(file); if(game!=null) games.Add(game); }
                catch(Exception ex) {Store.Log("scan skipped "+file+" "+ex.Message);}
            }
            if(!games.Any(x=>x.Id.StartsWith("RSP"))) games.Add(new Game {Id="RSPE01",Title="Wii Sports",InternalName="Wii Sports"});
            if(!games.Any(x=>x.Id.StartsWith("RZT"))) games.Add(new Game {Id="RZTE01",Title="Wii Sports Resort",InternalName="Wii Sports Resort"});
            return games.OrderBy(x=>x.Missing).ThenBy(x=>x.Title).ToList();
        }
    }
    public static class Runtime
    {
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback,IntPtr param);
        delegate bool EnumCallback(IntPtr hwnd,IntPtr param);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int length);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint key,uint map);
        [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] inputs,int size);
        [StructLayout(LayoutKind.Sequential)] struct INPUT {public uint type; public INPUTUNION data;}
        [StructLayout(LayoutKind.Explicit)] struct INPUTUNION {[FieldOffset(0)]public KEYBDINPUT keyboard; [FieldOffset(0)]public MOUSEINPUT mouse;}
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT {public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT {public int x,y;public uint data,flags,time;public UIntPtr extra;}
        public static Process[] Dolphins()
        {
            return Process.GetProcessesByName("Dolphin").Where(p=>{try{return p.MainModule.FileName.Equals(Store.Dolphin,StringComparison.OrdinalIgnoreCase);}catch{return false;}}).ToArray();
        }
        public static Dictionary<IntPtr,string> Windows()
        {
            var pids=new HashSet<int>(Dolphins().Select(x=>x.Id)); var result=new Dictionary<IntPtr,string>();
            EnumWindows(delegate(IntPtr hwnd,IntPtr param) {
                uint pid; GetWindowThreadProcessId(hwnd,out pid);
                if(pids.Contains((int)pid) && IsWindowVisible(hwnd)) {var title=new StringBuilder(1024);GetWindowText(hwnd,title,title.Capacity);result[hwnd]=title.ToString();}
                return true;
            },IntPtr.Zero);
            return result;
        }
        static string Normalize(string text) {return Regex.Replace(text.ToLowerInvariant(),"[^a-z0-9]","");}
        public static IntPtr GameWindow(Game game)
        {
            foreach(var pair in Windows())
            {
                string title=Normalize(pair.Value),name=Normalize(game.InternalName??""),friendly=Normalize(game.Title);
                if(pair.Value.IndexOf(game.Id,StringComparison.OrdinalIgnoreCase)>=0 || (name.Length>4 && title.Contains(name)) || (friendly.Length>4 && title.Contains(friendly))) return pair.Key;
            }
            return IntPtr.Zero;
        }
        public static void Focus(IntPtr window) {if(window!=IntPtr.Zero){ShowWindow(window,9);SetForegroundWindow(window);}}
        static void Key(ushort key,bool up)
        {
            ushort scan=(ushort)MapVirtualKey(key,0);
            var input=new INPUT {type=1,data=new INPUTUNION {keyboard=new KEYBDINPUT {vk=0,scan=scan,flags=(uint)(8|(up?2:0))}}};
            if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(INPUT)))!=1) throw new Exception("Windows did not deliver Dolphin's profile reload key.");
        }
        static async Task Chord(int function,ushort[] modifiers)
        {
            ushort key=(ushort)(0x70+function-1);int pressed=0;
            try{foreach(ushort modifier in modifiers){Key(modifier,false);pressed++;}await Task.Delay(60);try{Key(key,false);await Task.Delay(160);}finally{Key(key,true);}}
            finally{for(int i=pressed-1;i>=0;i--)Key(modifiers[i],true);}
        }
        public static async Task Reload(Game game)
        {
            if(NativeBridge.Available){await NativeBridge.RequireGame(game);await NativeBridge.Call("controls_reload",new {});return;}
            if(!Store.HotkeysReady) throw new Exception("The reload shortcuts are installed. Close and reopen Dolphin once to activate them.");
            IntPtr window=GameWindow(game);
            if(window==IntPtr.Zero) throw new Exception("This game is not the active Dolphin game. Its controls were saved for the next launch.");
            Focus(window); await Task.Delay(180);
            uint foregroundPid;GetWindowThreadProcessId(GetForegroundWindow(),out foregroundPid);
            if(!Dolphins().Any(p=>p.Id==(int)foregroundPid) || GetForegroundWindow()!=window) throw new Exception("Close any Dolphin dialogs, then try again with its game window visible.");
            int players=Store.Choice(game).Players;
            for(int i=0;i<players;i++)
            {
                await Chord(13+i%3,new ushort[]{0xA2,(ushort)(i==3?0xA4:0xA0)});
                await Task.Delay(100);
            }
            Store.Log("live-reload-sent "+game.Id+" "+Store.Choice(game).Mode+" players="+players);
        }
        public static async Task SendFunKey(Game game,int action)
        {
            if(NativeBridge.Available){await NativeBridge.RequireGame(game);await NativeBridge.Fun(action);return;}
            if(action<0 || action>=FunHotkeys.Paths.Length)throw new Exception("Unknown fun control.");
            if(!Store.HotkeysReady)throw new Exception("Restart Dolphin once to activate the new live shortcuts.");
            IntPtr window=GameWindow(game);if(window==IntPtr.Zero)throw new Exception("Launch "+game.Title+" before using a live tool.");
            Focus(window);await Task.Delay(180);uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);if(!Dolphins().Any(p=>p.Id==(int)pid) || GetForegroundWindow()!=window)throw new Exception("Close any Dolphin dialogs, then try again with its game window visible.");
            await Chord(13+(action<6?action%3:action-6),new ushort[]{(ushort)(action<3?0xA4:action<6?0xA2:0xA0)});
            Store.Log("fun-key "+game.Id+" "+FunHotkeys.Paths[action]);
        }
    }
    public sealed partial class PanelForm : Form
    {
        readonly Color background=Color.FromArgb(17,22,29),surface=Color.FromArgb(26,33,43),muted=Color.FromArgb(160,177,193),accent=Color.FromArgb(76,222,190);
        List<Game> games=new List<Game>(); ListBox library;TextBox search;Label heading,subtitle,help,status,runtimeLabel,modeLabel,tuningLabel;ComboBox mode,layout,players;ComboBox[] devices=new ComboBox[4];Button play,apply;CheckBox pin;bool loading,busy;System.Windows.Forms.Timer poll;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public PanelForm() { InitializeDashboard(); }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x8131){m.Result=new IntPtr(1);return;}
            if(m.Msg==0x8130){McpCommands.Pending();GameSelected(this,EventArgs.Empty);return;}
            if(m.Msg==0x812F)
            {
                var modal=OwnedForms.FirstOrDefault(f=>f.Visible);
                if(modal!=null){modal.Activate();return;}
                if(m.WParam.ToInt32()==1 && Visible && WindowState!=FormWindowState.Minimized && GetForegroundWindow()==Handle)Hide();
                else{Show();WindowState=FormWindowState.Normal;Activate();}
                return;
            }
            base.WndProc(ref m);
        }
        Label LabelAt(Control parent,string text,int x,int y,int w,int h,int size,Color color)
        {
            var label=new Label {Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=size<10?PanelTheme.Muted:PanelTheme.Text,Font=new Font("Segoe UI",size),BackColor=Color.Transparent};parent.Controls.Add(label);return label;
        }
        ComboBox ComboAt(Control parent,int x,int y,int w,int h)
        {
            var combo=new ComboBox {Location=new Point(x,y),Size=new Size(w,h),DropDownStyle=ComboBoxStyle.DropDownList,BackColor=PanelTheme.Base,ForeColor=PanelTheme.Text,FlatStyle=FlatStyle.Standard};parent.Controls.Add(combo);return combo;
        }
        Button ButtonAt(Control parent,string text,int x,int y,int w,int h,EventHandler action,bool primary)
        {
            var button=new DeckButton {Primary=primary,Text=text,Location=new Point(x,y),Size=new Size(w,h),FlatStyle=FlatStyle.Flat,BackColor=primary?accent:surface,ForeColor=primary?background:Color.White,Cursor=Cursors.Hand};button.FlatAppearance.BorderColor=Color.FromArgb(54,70,85);button.Click+=action;parent.Controls.Add(button);return button;
        }
        void DrawGame(object sender,DrawItemEventArgs e) { DrawLibraryGame(e); }
        Game Selected {get{return library.SelectedItem as Game;}}
        async Task Scan()
        {
            if(busy)return;busy=true;status.Text="Reading your Dolphin library…";
            try {
                Library.SyncToDolphin();games=await Task.Run(()=>Library.Scan());
                failedCovers.Clear();
                foreach(string id in coverImages.Where(p=>p.Value==null).Select(p=>p.Key).ToArray())coverImages.Remove(id);
                await ReadConsoleLibrary();
                Filter();
                int missing=games.Count(x=>x.Missing);
                status.Text=(games.Count-missing)+" installed games"+(missing>0?" · "+missing+" waiting for game files":"");
            }
            catch(Exception ex){Error(ex);}finally{busy=false;}
        }
        void Filter()
        {
            string selected=Selected!=null?Selected.StateKey:Store.State.LastGame;
            library.BeginUpdate();library.Items.Clear();
            foreach(Game game in games.Concat(consoleGames).Where(MatchesConsole).Where(x=>x.Title.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase))library.Items.Add(game);
            int index=-1;for(int i=0;i<library.Items.Count;i++)if(((Game)library.Items[i]).StateKey==selected)index=i;
            library.SelectedIndex=index>=0?index:library.Items.Count>0?0:-1;library.EndUpdate();
            if(Selected==null)ShowConsole(null);
        }
        void GameSelected(object sender,EventArgs e)
        {
            Game game=Selected;if(game==null)return;
            if(game.Managed!=null){ShowConsole(game);return;}
            SetConsolePage(false);
            loading=true;
            try
            {
                var choice=Store.Choice(game);heading.Text=game.Title;
                modeLabel.Text=game.IsSports?"CHOOSE YOUR EVENT":"CONTROL PRESET";
                mode.Items.Clear();foreach(string key in Store.Modes(game))mode.Items.Add(Store.FindTemplate(key));
                mode.SelectedItem=mode.Items.Cast<Template>().FirstOrDefault(x=>x.Key==choice.Mode)??mode.Items[0];
                choice.Mode=((Template)mode.SelectedItem).Key;
                players.SelectedIndex=Math.Max(0,Math.Min(3,choice.Players-1));
                for(int i=0;i<4;i++){devices[i].SelectedIndex=Math.Max(0,Math.Min(3,choice.Devices[i]));devices[i].Enabled=i<choice.Players;}
                RefreshLayout();play.Text=game.Missing?"Locate game file":"Play game";Store.State.LastGame=game.StateKey;Store.Save();status.Text="";
            }finally{loading=false;}RenderDashboard();UpdateRuntime();
        }
        void RefreshLayout()
        {
            Game game=Selected;if(game==null)return;Template template=Store.Effective(game,Store.Choice(game));
            layout.SelectedItem=Store.Templates.First(x=>x.Key==template.Key);help.Text=template.Help;
            tuningLabel.Text=template.NeedsTuning?"Starter layout · tune as you play":"";RefreshDashboardControls();
        }
        async Task SelectionChanged(bool eventChange)
        {
            Game game=Selected;if(game==null || busy)return;
            var choice=Store.Choice(game);choice.Mode=((Template)mode.SelectedItem).Key;choice.Players=players.SelectedIndex+1;
            for(int i=0;i<4;i++){choice.Devices[i]=devices[i].SelectedIndex;devices[i].Enabled=i<choice.Players;}
            loading=true;RefreshLayout();loading=false;
            await Apply(eventChange);
        }
        async Task LayoutChanged()
        {
            Game game=Selected;if(game==null || layout.SelectedItem==null || busy)return;
            var choice=Store.Choice(game);choice.Overrides[choice.Mode]=((Template)layout.SelectedItem).Key;
            loading=true;RefreshLayout();loading=false;await Apply(true);
        }
        async Task Apply(bool live)
        {
            Game game=Selected;if(game==null || busy)return;busy=true;apply.Enabled=false;
            try
            {
                var choice=Store.Choice(game);
                if(choice.Devices.Take(choice.Players).Distinct().Count()!=choice.Players)throw new Exception("Each player needs a different Xbox controller number.");
                Store.Apply(game);Template template=Store.Effective(game,choice);
                if(live && template.Kind=="Wii" && Runtime.GameWindow(game)!=IntPtr.Zero)
                {
                    status.Text="Sending controls to Dolphin…";await Runtime.Reload(game);
                    status.Text=template.Title+" controls sent to Dolphin for "+choice.Players+" player(s).";
                }
                else status.Text=template.Title+" saved for this game. Player count / controller type takes effect when the game starts.";
            }
            catch(Exception ex){Error(ex);}finally{busy=false;apply.Enabled=true;UpdateRuntime();}
        }
        void UpdateRuntime() { UpdateDashboardRuntime(); }
        void Error(Exception ex){status.Text=ex.Message;Store.Log("error "+ex.ToString());}
        async Task Launch()
        {
            Game game=Selected;if(game==null || busy)return;
            if(game.Missing)
            {
                using(var dialog=new OpenFileDialog {Title="Locate "+game.Title,Filter="Dolphin games|*.iso;*.rvz;*.wbfs;*.gcz;*.gcm;*.ciso;*.wia;*.wad;*.json"})
                {
                    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                    try
                    {
                        Game found=Library.Read(dialog.FileName);
                        if(found==null || found.Id.Substring(0,3)!=game.Id.Substring(0,3))throw new Exception("That file is not "+game.Title+".");
                        Store.State.Games[found.StateKey]=Store.Choice(game);
                        string folder=System.IO.Path.GetDirectoryName(dialog.FileName);if(!Store.State.ExtraFolders.Contains(folder))Store.State.ExtraFolders.Add(folder);
                        Store.State.LastGame=found.StateKey;Store.Save();await Scan();return;
                    }catch(Exception ex){Error(ex);return;}
                }
            }
            if(Runtime.GameWindow(game)!=IntPtr.Zero){await Apply(true);Runtime.Focus(Runtime.GameWindow(game));return;}
            busy=true;play.Enabled=false;
            try
            {
                Process[] processes=Runtime.Dolphins();
                if(processes.Length>0)
                {
                    bool gameRunning=Runtime.Windows().Values.Any(title=>Regex.IsMatch(title,@"\([A-Z0-9]{6}\)") || title.IndexOf("JIT",StringComparison.OrdinalIgnoreCase)>=0);
                    if(gameRunning && MessageBox.Show(this,"Dolphin will close before opening "+game.Title+". Save your current game first.\n\nSwitch games now?","Switch game",MessageBoxButtons.OKCancel,MessageBoxIcon.None)!=DialogResult.OK)return;
                    foreach(Process p in processes)p.CloseMainWindow();
                    for(int n=0;n<100 && Runtime.Dolphins().Length>0;n++)await Task.Delay(100);
                    if(Runtime.Dolphins().Length>0){status.Text="Finish closing Dolphin, then click Play game again.";return;}
                }
                Store.HotkeysReady=true;Library.SyncToDolphin();Store.Apply(game);
                Process.Start(new ProcessStartInfo(Store.Dolphin,"-e \""+game.Path+"\""){WorkingDirectory=System.IO.Path.GetDirectoryName(Store.Dolphin),UseShellExecute=true});
                status.Text="Opening "+game.Title+" with "+Store.Effective(game,Store.Choice(game)).Title+" controls.";
                Store.Log("launch "+game.Path);
            }catch(Exception ex){Error(ex);}finally{busy=false;play.Enabled=true;}
        }
        async void AddFolder()
        {
            using(var dialog=new FolderBrowserDialog {Description="Choose a folder containing your Dolphin games"})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(!Store.State.ExtraFolders.Contains(dialog.SelectedPath))Store.State.ExtraFolders.Add(dialog.SelectedPath);
                Store.Save();await Scan();
            }
        }
        void OpenDolphin()
        {
            try
            {
                var windows=Runtime.Windows();if(windows.Count>0)Runtime.Focus(windows.Keys.First());
                else {Process.Start(new ProcessStartInfo(Store.Dolphin){WorkingDirectory=System.IO.Path.GetDirectoryName(Store.Dolphin),UseShellExecute=true});Store.HotkeysReady=true;}
            }catch(Exception ex){Error(ex);}
        }
        void EditBindings()
        {
            if(Selected==null)return;
            try
            {
                Store.Apply(Selected);
                string kind=Store.Effective(Selected,Store.Choice(Selected)).Kind;
                var dialog=new BindingForm(Selected,kind);PanelTheme.Apply(dialog);dialog.ShowDialog(this);
                loading=true;layout.Items.Clear();foreach(Template template in Store.Templates)layout.Items.Add(template);RefreshLayout();loading=false;
                status.Text="Bindings saved. Click Apply controls to send Wii changes to the running game.";
            }catch(Exception ex){Error(ex);}
        }
    }
    public sealed class BindingForm : Form
    {
        Game game;string kind;ComboBox player;DataGridView grid;Ini ini;
        public BindingForm(Game selected,string controllerKind)
        {
            game=selected;kind=controllerKind;Text="Edit bindings — "+game.Title;Size=new Size(790,620);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);
            player=new ComboBox {Left=16,Top=18,Width=200,DropDownStyle=ComboBoxStyle.DropDownList};player.Items.Add("All players");Controls.Add(player);
            var note=new Label {Left=230,Top=18,Width=520,Height=50,Text="Dolphin input expressions: `Button A`, `Trigger R`, `Right X+`.\nNumbers and True / False are also editable."};Controls.Add(note);
            grid=new DataGridView {Left=16,Top=76,Width=740,Height=430,AllowUserToAddRows=true,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
            grid.Columns.Add("Setting","Setting");grid.Columns.Add("Binding","Binding / value");Controls.Add(grid);
            var save=new Button {Left=550,Top=526,Width=205,Height=38,Text="Save custom bindings"};Controls.Add(save);save.Click+=delegate {SaveBindings();DialogResult=DialogResult.OK;Close();};
            player.SelectedIndexChanged+=delegate {LoadBindings();};player.SelectedIndex=0;
        }
        void LoadBindings(){ini=new Ini(Store.ProfilePath(game,0,kind));grid.Rows.Clear();foreach(var pair in ini.Section("Profile"))if(pair.Key!="Device")grid.Rows.Add(pair.Key,pair.Value);}
        void SaveBindings()
        {
            foreach(DataGridViewRow row in grid.Rows){string key=Convert.ToString(row.Cells[0].Value);if(!row.IsNewRow && !String.IsNullOrWhiteSpace(key))ini.Set("Profile",key,Convert.ToString(row.Cells[1].Value));}
            string customKey="custom-"+game.Id+"-"+Store.Choice(game).Mode;
            string filename=customKey+".ini";string path=System.IO.Path.Combine(Store.AppRoot,"Profiles",filename);ini.Set("Profile","Device","XInput/0/Gamepad");ini.Save(path);
            Template template=Store.Templates.FirstOrDefault(x=>x.Key==customKey);
            if(template==null){template=new Template {Key=customKey,Title="Custom "+Store.FindTemplate(Store.Choice(game).Mode).Title,Kind=kind,File=filename,Help="Your custom bindings for "+game.Title+". Open Edit bindings to adjust them."};Store.Templates.Add(template);}
            Store.Choice(game).Overrides[Store.Choice(game).Mode]=customKey;
            Store.Atomic(System.IO.Path.Combine(Store.AppRoot,"templates.json"),Store.Json.Serialize(Store.Templates));Store.Save();Store.Apply(game);
        }
    }
    static class Program
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string className,string title);
        [DllImport("user32.dll")]static extern bool PostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr result);
        [STAThread] static int Main(string[] args)
        {
            try
            {
                // Framework WinForms executables otherwise negotiate the legacy TLS 1.0 default.
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                Store.Load();
                if(args.Contains("--ui-check")){PanelForm.UiCheck();return 0;}
                if(args.Contains("--library-check"))
                {
                    var clock=Stopwatch.StartNew();int reads=LibraryCache.Reads;var first=Library.Scan();long firstMs=clock.ElapsedMilliseconds;int firstReads=LibraryCache.Reads-reads;
                    clock.Restart();reads=LibraryCache.Reads;var second=Library.Scan();
                    Store.Atomic(System.IO.Path.Combine(Store.AppRoot,"Preview","library-check.json"),Store.Json.Serialize(new{Games=first.Count,FirstScanMs=firstMs,FirstHeaderReads=firstReads,WarmScanMs=clock.ElapsedMilliseconds,WarmHeaderReads=LibraryCache.Reads-reads}));
                    if(second.Count!=first.Count || LibraryCache.Reads-reads!=0)throw new Exception("Warm library scan did not reuse metadata.");return 0;
                }
                int mcpIndex=Array.IndexOf(args,"--mcp-command");
                if(mcpIndex>=0)
                {
                    if(mcpIndex+1>=args.Length)throw new Exception("Supply a request path.");
                    string file=McpCommands.ValidatePath(args[mcpIndex+1]);
                    var command=Store.Json.Deserialize<McpCommand>(System.IO.File.ReadAllText(file));
                    IntPtr existing=FindWindow(null,"Dolphin Control Panel");
                    if(existing!=IntPtr.Zero && command.Operation=="mode")
                    {
                        IntPtr version;SendMessageTimeout(existing,0x8131,IntPtr.Zero,IntPtr.Zero,2,1000,out version);
                        if(version.ToInt32()!=1)throw new Exception("Close and reopen the panel once to load its MCP update.");
                        PostMessage(existing,0x8130,IntPtr.Zero,IntPtr.Zero);
                        var wait=Stopwatch.StartNew();while(!System.IO.File.Exists(file+".result.json") && wait.ElapsedMilliseconds<12000)Thread.Sleep(30);
                        if(!System.IO.File.Exists(file+".result.json"))throw new Exception("The panel is busy; close its open dialog and retry.");
                    }
                    else McpCommands.Run(file);
                    return 0;
                }
                if(args.Contains("--fun-lab-test")){FunLabData.Test();return 0;}
                if(args.Contains("--fun-preview")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);PanelForm.RenderFunLabPreview();return 0;}
                int funCommandIndex=Array.IndexOf(args,"--fun-command");
                if(funCommandIndex>=0){if(funCommandIndex+1>=args.Length)throw new Exception("Supply a JSON request file after --fun-command.");FunLabData.RunCommand(args[funCommandIndex+1]);return 0;}
                if(args.Contains("--build-assets")){DeckArt.BuildAssets();return 0;}
                if(args.Contains("--fun-self-test")){FunData.Test();return 0;}
                if(args.Contains("--cache-catalog"))
                {
                    var results=new Dictionary<string,int>();
                    foreach(string file in Directory.GetFiles(System.IO.Path.Combine(Store.AppRoot,"CheatCatalog"),"*.txt"))
                    {
                        string id=System.IO.Path.GetFileNameWithoutExtension(file);if(!Regex.IsMatch(id,"^[A-Z0-9]{6}$"))continue;
                        results[id]=FunData.CacheCatalog(new Game{Id=id},System.IO.File.ReadAllText(file));
                    }
                    Store.Atomic(System.IO.Path.Combine(Store.AppRoot,"CheatCatalog","index.json"),Store.Json.Serialize(results));return 0;
                }
                if(args.Contains("--configure-visuals"))
                {
                    foreach(Game game in Library.Scan())
                    {
                        string path=System.IO.Path.Combine(Store.User,"GameSettings",game.Id+".ini");
                        if(System.IO.File.Exists(path))Store.Backup(path,game.Id+".ini");
                        var ini=new Ini(path);
                        if(ini.Get("Video_Settings","InternalResolution","")=="")ini.Set("Video_Settings","InternalResolution","6");
                        ini.Set("Video_Settings","HiresTextures","True");ini.Set("Video_Settings","CacheHiresTextures","True");
                        ini.Set("Video_Enhancements","MaxAnisotropy","4");
                        if(game.Id.StartsWith("RZT")){ini.Set("Video_Hacks","VertexRounding","True");ini.Set("Video_Enhancements","ForceTextureFiltering","2");}
                        ini.Save(path);
                    }
                    return 0;
                }
                if(args.Contains("--self-test")){SelfTest();return 0;}
                if(args.Contains("--prepare"))
                {
                    Store.ConfigureHotkeys();var library=Library.Scan();foreach(Game game in library)Store.Apply(game);
                    Store.Atomic(System.IO.Path.Combine(Store.AppRoot,"library.json"),Store.Json.Serialize(library));return 0;
                }
                bool created;using(var mutex=new Mutex(true,"Local\\DolphinControlPanel",out created))
                {
                    if(!created){IntPtr existing=FindWindow(null,"Dolphin Control Panel");if(existing!=IntPtr.Zero)PostMessage(existing,0x812F,args.Contains("--toggle")?new IntPtr(1):IntPtr.Zero,IntPtr.Zero);return 0;}
                    Store.ConfigureHotkeys();FunHotkeys.Configure();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new PanelForm());
                }
                return 0;
            }
            catch(Exception ex){Store.Log("fatal "+ex);if(!args.Any())MessageBox.Show(ex.Message,"Dolphin Control Panel");return 1;}
        }
        static void SelfTest()
        {
            LibraryCache.Test();
            string temp=System.IO.Path.Combine(Store.AppRoot,"self-test.ini");
            System.IO.File.WriteAllText(temp,"# keep this comment\n[Controls]\nWiimoteProfile1 = old\nWiimoteProfile1 = duplicate\n[Video_Settings]\nInternalResolution = 3\n");
            var ini=new Ini(temp);ini.Set("Controls","WiimoteProfile1","Dolphin Panel/RSPE01/Player 1");ini.Set("Controls","WiimoteSource1","1");ini.Save(temp);
            var again=new Ini(temp);
            if(again.Get("Controls","WiimoteSource1","")!="1" || again.Get("Video_Settings","InternalResolution","")!="3" || !again.Lines[0].StartsWith("# keep") || again.Lines.Count(x=>x.StartsWith("WiimoteProfile1 ="))!=1)throw new Exception("INI preservation test failed");
            foreach(Template t in Store.Templates){var p=new Ini(System.IO.Path.Combine(Store.AppRoot,"Profiles",t.File));if(p.Section("Profile").Count<5)throw new Exception("Invalid template: "+t.Key);}
            // Synthetic metadata files exercise discovery and descriptor resolution without any games.
            string fixtures=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"DolphinMetadata-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixtures);
            var samples=new Dictionary<string,string>{{"Luigi.iso","GLME01"},{"Mario.rvz","SMNE01"},{"Galaxy.rvz","RMGP01"}};
            foreach(var sample in samples)System.IO.File.WriteAllText(System.IO.Path.Combine(fixtures,sample.Key),Store.Json.Serialize(new {game_id=sample.Value,internal_name="Synthetic metadata fixture",revision=0}));
            System.IO.File.WriteAllText(System.IO.Path.Combine(fixtures,"collection.rvz"),Store.Json.Serialize(new {game_id="PZLE01",internal_name="Collection fixture",is_wii=false}));
            System.IO.File.WriteAllText(System.IO.Path.Combine(fixtures,"wii.rvz"),Store.Json.Serialize(new {game_id="GTEST1",internal_name="Wii fixture",is_wii=true}));
            System.IO.File.WriteAllText(System.IO.Path.Combine(fixtures,"Galaxy mod.json"),Store.Json.Serialize(new Dictionary<string,object>{{"type","dolphin-game-mod-descriptor"},{"base-file","Galaxy.rvz"},{"display-name","Synthetic mod"}}));
            List<Game> games;
            try{Library.TestHeaderReader=System.IO.File.ReadAllText;games=Library.ScanFolders(new[]{fixtures,fixtures});}
            finally{Library.TestHeaderReader=null;foreach(string file in Directory.GetFiles(fixtures))System.IO.File.Delete(file);Directory.Delete(fixtures);}
            if(!games.Any(x=>x.Id=="GLME01") || !games.Any(x=>x.Id=="SMNE01") || games.Count(x=>x.Id=="RMGP01")!=2 || !games.Any(x=>x.Title=="Synthetic mod"))throw new Exception("Library / mod scan test failed");
            var collection=games.Single(g=>g.Id=="PZLE01");
            if(!collection.IsGameCube || collection.Title!="Collection fixture" || games.Single(g=>g.Id=="GTEST1").IsGameCube) throw new Exception("Disc platform or title ignored");
            Store.State.Games[collection.StateKey]=new GameChoice{Mode="wii-nunchuk",Players=2,Devices=new[]{1,0,2,3},Overrides=new Dictionary<string,string>{{"wii-nunchuk","gamecube"}}};
            var migrated=Store.Choice(collection);
            if(migrated.Mode!="gamecube" || migrated.Overrides["gamecube"]!="gamecube" || migrated.Players!=2 || migrated.Devices[0]!=1) throw new Exception("GameCube preset migration failed");
            if(games.Where(x=>x.Path!=null).Select(x=>System.IO.Path.GetFullPath(x.Path).ToLowerInvariant()).Distinct().Count()!=games.Count(x=>x.Path!=null))throw new Exception("Duplicate path normalization test failed");
            if(Store.Modes(games.First(x=>x.Id=="GLME01")).Count!=1 || Store.Modes(games.First(x=>x.Id=="RSPE01")).Count!=5 || Store.Modes(games.First(x=>x.Id=="RZTE01")).Count!=12)throw new Exception("Event routing test failed");
            System.IO.File.Delete(temp);
            Store.Atomic(System.IO.Path.Combine(Store.AppRoot,"self-test-result.json"),Store.Json.Serialize(new {Passed=true,Games=games.Count,Templates=Store.Templates.Count,Checks=new[]{"INI preserves unrelated settings and comments","duplicate keys removed","all templates exist","RVZ / ISO / mod-descriptor game discovery","GameCube single preset","Wii Sports 5 events","Resort 12 events"}}));
        }
    }
}
