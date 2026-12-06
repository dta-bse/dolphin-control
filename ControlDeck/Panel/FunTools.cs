using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DolphinPanel
{
    public sealed class FunCode
    {
        public string Name {get;set;}
        public string Format {get;set;}
        public List<string> Lines {get;set;}
        public string Source {get;set;}
        public string Creator {get;set;}
        public List<string> Notes {get;set;}
        public FunCode(){Lines=new List<string>();Notes=new List<string>();}
        public bool Enabled {get;set;}
        public override string ToString(){return Name+"  ["+(Format=="Gecko"?"Gecko":"AR")+"]";}
    }
    static class FunData
    {
        public static List<string> Raw(Ini ini,string section)
        {
            var result=new List<string>();bool inside=false;
            foreach(string line in ini.Lines){string value=line.Trim();if(value.StartsWith("[")){inside=value.Equals("["+section+"]",StringComparison.OrdinalIgnoreCase);continue;}if(inside)result.Add(line);}
            return result;
        }
        public static void Replace(Ini ini,string section,IEnumerable<string> values)
        {
            int start=ini.Lines.FindIndex(x=>x.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase));
            if(start<0){ini.Lines.Add("");ini.Lines.Add("["+section+"]");ini.Lines.AddRange(values);return;}
            int end=start+1;while(end<ini.Lines.Count && !ini.Lines[end].TrimStart().StartsWith("["))end++;
            ini.Lines.RemoveRange(start+1,end-start-1);ini.Lines.InsertRange(start+1,values);
        }
        static List<FunCode> Parse(Ini ini,string format,string source)
        {
            var result=new List<FunCode>();FunCode code=null;
            foreach(string raw in Raw(ini,format))
            {
                string line=raw.Trim();
                if(line.StartsWith("$")){string title=line.Substring(1).Trim();int author=title.IndexOf('[');code=new FunCode{Name=author>=0?title.Substring(0,author).Trim():title,Creator=author>=0?title.Substring(author).Trim('[',']'):"",Format=format,Lines=new List<string>(),Source=source};result.Add(code);}
                else if(code!=null && Regex.IsMatch(line,@"^[0-9A-Fa-f]{8}\s+[0-9A-Fa-f]{8}$"))code.Lines.Add(line.ToUpperInvariant());
                else if(code!=null && line.StartsWith("*"))code.Notes.Add(line.TrimStart('*'));
            }
            return result.Where(x=>x.Lines.Count>0).ToList();
        }
        public static List<FunCode> Load(Game game)
        {
            var result=new List<FunCode>();var enabled=new HashSet<string>();var disabled=new HashSet<string>();
            string system=Path.Combine(Store.Root,"Dolphin-x64","Sys","GameSettings");
            var files=new List<string>{Path.Combine(system,game.Id.Substring(0,1)+".ini"),Path.Combine(system,game.Id.Substring(0,3)+".ini"),Path.Combine(system,game.Id+".ini")};
            if(game.Revision>=0)files.Add(Path.Combine(system,game.Id+"r"+game.Revision+".ini"));
            files.Add(Path.Combine(Store.AppRoot,"CheatCatalog",game.Id+".ini"));
            files.Add(Path.Combine(Store.User,"GameSettings",game.Id+".ini"));
            foreach(string file in files.Where(System.IO.File.Exists))
            {
                var ini=new Ini(file);
                foreach(string format in new[]{"ActionReplay","Gecko"})
                {
                    foreach(var code in Parse(ini,format,file))
                    {
                        int previous=result.FindIndex(x=>x.Format==code.Format && x.Name==code.Name);if(previous>=0)result[previous]=code;else result.Add(code);
                    }
                    foreach(string line in Raw(ini,format+"_Enabled").Select(x=>x.Trim()).Where(x=>x.StartsWith("$"))){string key=format+":"+line.Substring(1);enabled.Add(key);disabled.Remove(key);}
                    foreach(string line in Raw(ini,format+"_Disabled").Select(x=>x.Trim()).Where(x=>x.StartsWith("$"))){string key=format+":"+line.Substring(1);disabled.Add(key);enabled.Remove(key);}
                }
            }
            foreach(var code in result)code.Enabled=enabled.Contains(code.Format+":"+code.Name) && !disabled.Contains(code.Format+":"+code.Name);
            return result;
        }
        public static bool ValidCode(string text)
        {
            var lines=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).ToList();
            return lines.Count>0 && lines.Count<=4096 && lines.All(x=>Regex.IsMatch(x,@"^[0-9A-Fa-f]{8}\s+[0-9A-Fa-f]{8}$"));
        }
        public static int CacheCatalog(Game game,string text)
        {
            if(text.Length>2000000)throw new Exception("Unexpectedly large cheat catalog response.");
            string[] lines=text.Replace("\r\r\n","\n").Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            if(lines.Length<3 || lines[0].Trim()!=game.Id)throw new Exception("The catalog response does not match "+game.Id+".");
            var codes=new List<FunCode>();FunCode code=null;bool invalid=false;int state=0;
            Action finish=delegate{if(code!=null && code.Lines.Count>0 && !invalid && !codes.Any(x=>x.Name==code.Name))codes.Add(code);code=null;invalid=false;state=0;};
            foreach(string raw in lines.Skip(3))
            {
                string line=raw.Trim();if(line.Length==0){finish();continue;}
                if(state==0)
                {
                    int author=line.IndexOf('[');code=new FunCode{Name=author>=0?line.Substring(0,author).Trim():line,Creator=author>=0?line.Substring(author).Trim('[',']'):"",Format="Gecko"};state=1;continue;
                }
                if(state==1 && Regex.IsMatch(line,@"^[0-9A-Fa-f]{8}\s+[0-9A-Fa-f]{8}$"))code.Lines.Add(line.ToUpperInvariant());
                else
                {
                    if(Regex.IsMatch(line,@"^[0-9A-Za-z?]{8}\s+[0-9A-Za-z?]{8}$") && !Regex.IsMatch(line,@"^[0-9A-Fa-f]{8}\s+[0-9A-Fa-f]{8}$"))invalid=true;
                    code.Notes.Add(line);state=2;
                }
            }
            finish();var ini=new Ini("");var content=new List<string>();
            foreach(var value in codes){content.Add("$"+value.Name+(String.IsNullOrEmpty(value.Creator)?"":" ["+value.Creator+"]"));content.AddRange(value.Lines);content.AddRange(value.Notes.Select(x=>"*"+x));}
            Replace(ini,"Gecko",content);ini.Save(Path.Combine(Store.AppRoot,"CheatCatalog",game.Id+".ini"));return codes.Count;
        }
        public static async Task<int> RefreshCatalog(Game game)
        {
            if(!Regex.IsMatch(game.Id,"^[A-Z0-9]{6}$"))throw new Exception("Invalid game ID.");
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            using(var client=new WebClient())
            {
                string text=await client.DownloadStringTaskAsync("https://codes.rc24.xyz/txt.php?txt="+game.Id);
                int count=CacheCatalog(game,text);Store.Atomic(Path.Combine(Store.AppRoot,"CheatCatalog",game.Id+".txt"),text);return count;
            }
        }
        public static void AddCode(Game game,string name,string format,string text)
        {
            if(String.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[]{'\r','\n','$','[',']'})>=0)throw new Exception("Enter a name without line breaks, brackets, or dollar signs.");
            if(format!="ActionReplay" && format!="Gecko")throw new Exception("Choose AR or Gecko.");
            if(!ValidCode(text))throw new Exception("Use one pair of eight hexadecimal digits per line, for example 04000000 60000000.");
            if(Load(game).Any(x=>x.Format==format && x.Name==name))throw new Exception("A code with this name already exists for this game.");
            string file=Path.Combine(Store.User,"GameSettings",game.Id+".ini");var ini=new Ini(file);if(System.IO.File.Exists(file))Store.Backup(file,"Fun-"+game.Id+".ini");
            var lines=Raw(ini,format);lines.Add("$"+name);lines.AddRange(text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim().ToUpperInvariant()));Replace(ini,format,lines);ini.Save(file);
        }
        public static void SetCodes(Ini ini,List<FunCode> codes)
        {
            foreach(string format in new[]{"ActionReplay","Gecko"})
            {
                var on=new HashSet<string>(Raw(ini,format+"_Enabled").Select(x=>x.Trim()).Where(x=>x.StartsWith("$")));
                var off=new HashSet<string>(Raw(ini,format+"_Disabled").Select(x=>x.Trim()).Where(x=>x.StartsWith("$")));
                foreach(var code in codes.Where(x=>x.Format==format)){if(code.Enabled){on.Add("$"+code.Name);off.Remove("$"+code.Name);}else{on.Remove("$"+code.Name);off.Add("$"+code.Name);}}
                Replace(ini,format+"_Enabled",on.OrderBy(x=>x));Replace(ini,format+"_Disabled",off.OrderBy(x=>x));
                var definitions=Raw(ini,format);var existing=Parse(ini,format,"");
                foreach(var code in codes.Where(x=>x.Format==format && x.Enabled && x.Lines.Count>0 && !existing.Any(old=>old.Name==x.Name)))
                {definitions.Add("$"+code.Name+(String.IsNullOrEmpty(code.Creator)?"":" ["+code.Creator+"]"));definitions.AddRange(code.Lines);definitions.AddRange(code.Notes.Select(x=>"*"+x));}
                Replace(ini,format,definitions);
            }
        }
        public static string BackupSaves(Game game)
        {
            string target=Path.Combine(Store.AppRoot,"Backups","Fun saves",game.Id,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));bool copied=false;
            var sources=new List<string>();
            if(game.Id.StartsWith("G"))sources.Add(Path.Combine(Store.User,"GC"));
            else
            {
                string title=String.Concat(game.Id.Take(4).Select(c=>((int)c).ToString("x2")));
                foreach(string type in new[]{"00010000","00010001","00010004"})sources.Add(Path.Combine(Store.User,"Wii","title",type,title));
            }
            foreach(string source in sources.Where(Directory.Exists))
            {
                string folder=Path.Combine(target,game.Id.StartsWith("G")?"GC":Directory.GetParent(source).Name);
                foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories))
                {
                    string relative=file.Substring(source.Length).TrimStart('\\','/');string dest=Path.Combine(folder,relative);Directory.CreateDirectory(Path.GetDirectoryName(dest));System.IO.File.Copy(file,dest,true);copied=true;
                }
            }
            return copied?target:"No existing game saves found to back up.";
        }
        public static string SnapshotFile(Game game){return Path.Combine(Store.User,"StateSaves",game.Id+".s10");}
        public static void Save(Game game,List<FunCode> codes,string speed,bool wire,bool fog,bool fps)
        {
            string file=Path.Combine(Store.User,"GameSettings",game.Id+".ini");var ini=new Ini(file);if(System.IO.File.Exists(file))Store.Backup(file,"Fun-"+game.Id+".ini");
            bool newlyEnabled=codes.Any(x=>x.Enabled && !Load(game).Any(old=>old.Name==x.Name && old.Format==x.Format && old.Enabled));
            if(newlyEnabled)Store.Log("fun-save-backup "+game.Id+" "+BackupSaves(game));
            SetCodes(ini,codes);
            bool enabled=codes.Any(x=>x.Enabled) || new[]{"ActionReplay","Gecko"}.Any(format=>Raw(ini,format+"_Enabled").Any(x=>x.Trim().StartsWith("$")));
            ini.Set("Core","EnableCheats",enabled?"True":"False");ini.Set("Core","EmulationSpeed",speed);
            ini.Set("Video_Settings","WireFrame",wire?"True":"False");ini.Set("Video_Settings","DisableFog",fog?"True":"False");ini.Set("Video_Settings","ShowFPS",fps?"True":"False");
            ini.Save(file);Store.Log("fun-settings-saved "+game.Id);
        }
        public static void Test()
        {
            string file=Path.Combine(Store.AppRoot,"fun-test.ini");
            System.IO.File.WriteAllText(file,"# keep me\n[Controls]\nWiimoteProfile1 = original\n[ActionReplay_Enabled]\n$External code\n[Gecko]\n$Existing Gecko\n04000000 60000000\n");
            var ini=new Ini(file);SetCodes(ini,new List<FunCode>{new FunCode{Name="Infinite Health",Format="ActionReplay",Enabled=true},new FunCode{Name="Disabled code",Format="ActionReplay",Enabled=false}});ini.Save(file);
            var again=new Ini(file);
            if(again.Get("Controls","WiimoteProfile1","")!="original" || !Raw(again,"ActionReplay_Enabled").Contains("$External code") || !Raw(again,"ActionReplay_Enabled").Contains("$Infinite Health") || !Raw(again,"ActionReplay_Disabled").Contains("$Disabled code") || !Raw(again,"Gecko").Contains("04000000 60000000"))throw new Exception("Cheat settings preservation failed.");
            if(!ValidCode("04000000 60000000") || ValidCode("not a code") || ValidCode("04000000 6000000Z"))throw new Exception("Cheat code input validation failed.");
            var luigi=Load(new Game{Id="GLME01",Revision=0});var wrongRegion=Load(new Game{Id="GLMP01",Revision=0});
            if(!luigi.Any(x=>x.Name=="Infinite Health" && x.Lines.Contains("040B9524 60000000")) || wrongRegion.Any(x=>x.Lines.Contains("040B9524 60000000")) || !wrongRegion.Any(x=>x.Name=="Infinite Health" && x.Lines.Contains("040BC93C 60000000")))throw new Exception("Region-specific cheat routing failed.");
            var example=new Game{Id="TEST00"};string exampleFile=Path.Combine(Store.AppRoot,"CheatCatalog","TEST00.ini");
            if(System.IO.File.Exists(exampleFile))throw new Exception("Test catalog path already exists.");
            int complete=CacheCatalog(example,"TEST00\nTest title\n\nIncomplete [Tester]\n2086E024 00000300\n04D15B98 000000XX\nE0000000 80008000\n\nComplete [Tester]\n04000000 60000000\nRead these notes.\n\n");
            var parsed=Parse(new Ini(exampleFile),"Gecko",exampleFile);
            if(complete!=1 || parsed.Count!=1 || parsed[0].Name!="Complete" || parsed[0].Creator!="Tester" || !parsed[0].Notes.Contains("Read these notes."))throw new Exception("Catalog completeness / notes test failed.");
            parsed[0].Enabled=true;SetCodes(again,parsed);
            if(!Raw(again,"Gecko_Enabled").Contains("$Complete") || Raw(again,"Gecko_Enabled").Contains("$Complete [Tester]") || !Raw(again,"Gecko").Contains("04000000 60000000"))throw new Exception("Catalog cheat activation serialization failed.");
            System.IO.File.Delete(exampleFile);
            System.IO.File.Delete(file);
            for(int i=0;i<8;i++)if(!FunHotkeys.FunExpression(i).Contains("@(") || Regex.IsMatch(FunHotkeys.FunExpression(i),@":F(1[6-9]|2[0-4])`"))throw new Exception("Unsupported live-tool key binding.");
            if(Enumerable.Range(0,4).Select(FunHotkeys.ProfileExpression).Distinct().Count()!=4)throw new Exception("Profile shortcuts collide.");
            Store.Atomic(Path.Combine(Store.AppRoot,"fun-test-result.json"),Store.Json.Serialize(new{Passed=true,LuigiCodes=luigi.Count,Checks=new[]{"preserves other cheats and controller settings","enabled / disabled lists","rejects malformed codes","matches game region","excludes incomplete catalog codes","preserves creator and usage notes","writes catalog definitions with correct activation names"}}));
        }
    }
    static class FunHotkeys
    {
        public static readonly string[] Paths={"Emulation Speed/Decrease Emulation Speed","Emulation Speed/Increase Emulation Speed","General/Toggle Pause","General/Take Screenshot","Save State/Save State Slot 10","Load State/Load State Slot 10","Freelook/Freelook Toggle","Volume/Volume Toggle Mute"};
        static string Input(string key){return "`DInput/0/Keyboard Mouse:"+key+"`";}
        public static string Expression(string modifier,int key){return "@("+Input(modifier)+"+"+Input("F"+key)+")";}
        public static string ProfileExpression(int player){return "@("+Input("LCONTROL")+"+"+Input(player==3?"LMENU":"LSHIFT")+"+"+Input("F"+(13+player%3))+")";}
        public static string FunExpression(int action){return Expression(action<3?"LMENU":action<6?"LCONTROL":"LSHIFT",13+(action<6?action%3:action-6));}
        public static void Configure()
        {
            string file=Path.Combine(Store.Config,"Hotkeys.ini");var ini=new Ini(file);bool changed=false;
            for(int i=0;i<Paths.Length;i++)
            {
                string key=FunExpression(i),old=ini.Get("Hotkeys",Paths[i],"");
                string legacy="`DInput/0/Keyboard Mouse:F"+(17+i)+"`";
                if(old==legacy)old="";else old=old.Replace(" | "+legacy,"");
                if(old.Contains(key))continue;
                ini.Set("Hotkeys",Paths[i],String.IsNullOrWhiteSpace(old)?key:"("+old+") | "+key);changed=true;
            }
            if(changed){if(System.IO.File.Exists(file))Store.Backup(file,"Fun-Hotkeys.ini");ini.Save(file);if(Runtime.Dolphins().Length>0)Store.HotkeysReady=false;}
        }
    }
    public sealed partial class PanelForm
    {
        void OpenFunControls()
        {
            Game selected=Selected;if(selected==null)return;
            using(var lab=CreateFunLab(selected))lab.ShowDialog(this);
        }
        bool AddFunCode(Game game)
        {
            using(var dialog=new Form{Text="Add code · "+game.Id,ClientSize=new Size(560,450),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(15,23,35),ForeColor=Color.White,Font=new Font("Segoe UI",10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false})
            {
                LabelAt(dialog,"Use a code for "+game.Id+" and this game's revision.",20,18,520,42,11,Color.White);
                var name=new TextBox{Bounds=new Rectangle(20,73,344,28)};dialog.Controls.Add(name);var format=ComboAt(dialog,382,73,158,28);format.Items.AddRange(new object[]{"Gecko","ActionReplay"});format.SelectedIndex=0;
                var input=new TextBox{Bounds=new Rectangle(20,123,520,225),Multiline=true,ScrollBars=ScrollBars.Vertical,Font=new Font("Consolas",10)};dialog.Controls.Add(input);
                var error=LabelAt(dialog,"Codes are added disabled.",20,362,520,35,9,Color.FromArgb(158,184,211));
                ButtonAt(dialog,"Add code",20,401,520,34,delegate{try{FunData.AddCode(game,name.Text,Convert.ToString(format.SelectedItem),input.Text);dialog.DialogResult=DialogResult.OK;dialog.Close();}catch(Exception ex){error.Text=ex.Message;}},true);
                PanelTheme.Apply(dialog);return dialog.ShowDialog(this)==DialogResult.OK;
            }
        }
        async void ImportGameFile()
        {
            if(busy)return;
            using(var picker=new OpenFileDialog{Title="Import a Dolphin game file",Filter="Game files|*.iso;*.rvz;*.wbfs;*.gcz;*.gcm;*.ciso;*.wia;*.wad",Multiselect=true})
            {
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                busy=true;
                try
                {
                    foreach(string source in picker.FileNames)
                    {
                        Game imported=await Task.Run(()=>Library.Read(source));if(imported==null)throw new Exception("Unsupported game file: "+Path.GetFileName(source));
                        string root=Path.Combine(Store.Root,"ROMS");Directory.CreateDirectory(root);string destination=Path.Combine(root,Path.GetFileName(source));
                        if(!Path.GetFullPath(source).Equals(Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))
                        {
                            if(System.IO.File.Exists(destination))throw new Exception("A file with this name already exists in Dolphin/ROMS. Rename the incoming file before importing it.");
                            status.Text="Importing "+imported.Title+"…";
                            string temporary=destination+".importing";
                            try{await Task.Run(()=>System.IO.File.Copy(source,temporary));System.IO.File.Move(temporary,destination);}catch{if(System.IO.File.Exists(temporary))System.IO.File.Delete(temporary);throw;}
                        }
                        Store.State.LastGame=Path.GetFullPath(destination).ToLowerInvariant();
                    }
                    Store.Save();Library.SyncToDolphin();busy=false;await Scan();status.Text="Imported into Dolphin/ROMS. Use Dolphin's Refresh button if the games haven't appeared yet.";
                }catch(Exception ex){status.Text=ex.Message;}finally{busy=false;}
            }
        }
    }
}
