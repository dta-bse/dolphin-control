// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DolphinPanel
{
    static class NativeBridge
    {
        static string BasePath {get{return Path.Combine(Store.Config,"ControlDeck");}}
        public static bool Available {get{return File.Exists(Path.Combine(BasePath,"endpoint.json"));}}
        public static async Task<object> Call(string method,object parameters)
        {
            if(!Available)throw new Exception("Start the Dolphin Control build to use direct live controls.");
            var endpoint=Store.Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(BasePath,"endpoint.json")));
            string directory=Path.GetFullPath(Convert.ToString(endpoint["directory"]));
            if(Convert.ToInt32(endpoint["protocol"])!=1 || Path.GetDirectoryName(directory)!=BasePath || !Regex.IsMatch(Path.GetFileName(directory),"^[a-f0-9]{32}$"))throw new Exception("Invalid Dolphin endpoint.");
            Process.GetProcessById(Convert.ToInt32(endpoint["pid"]));
            string id=Guid.NewGuid().ToString(),request=Path.Combine(directory,id+".request.json"),response=Path.Combine(directory,id+".response.json");
            try
            {
                var expires=(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds+6000;
                Store.Atomic(request,Store.Json.Serialize(new {id=id,token=endpoint["token"],method=method,@params=parameters,expires_at=expires}));
                var clock=Stopwatch.StartNew();
                while(clock.ElapsedMilliseconds<6500)
                {
                    if(File.Exists(response))
                    {
                        var result=Store.Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(response));
                        if(Convert.ToString(result["id"])!=id)throw new Exception("Invalid Dolphin response.");
                        if(result.ContainsKey("error"))throw new Exception(Convert.ToString(result["error"]));
                        return result["result"];
                    }
                    await Task.Delay(35);
                }
                throw new Exception("Dolphin did not answer. Close any modal Dolphin dialog and try again.");
            }
            finally{foreach(string file in new[]{request,response})try{if(File.Exists(file))File.Delete(file);}catch{}}
        }
        public static async Task RequireGame(Game game)
        {
            var state=(Dictionary<string,object>)await Call("status",new {});
            if(Convert.ToString(state["game_id"])!=game.Id)throw new Exception("These settings are saved for "+game.Title+". Launch that game before using its live controls.");
        }
        public static async Task Fun(int action)
        {
            var status=(Dictionary<string,object>)await Call("status",new {});
            switch(action)
            {
                case 0:case 1:
                    double old=Convert.ToDouble(status["speed"]);await Call("speed_set",new {speed=old==0?1:Math.Max(.05,Math.Min(1000,old+(action==0?-.1:.1)))});break;
                case 2:await Call("paused_set",new {paused=Convert.ToString(status["state"])!="paused"});break;
                case 3:await Call("screenshot",new {});break;
                case 4:await Call("savestate_save",new {slot=10});break;
                case 5:await Call("savestate_load",new {slot=10});break;
                case 6:await Call("freelook_toggle",new {});break;
                case 7:await Call("mute_toggle",new {});break;
            }
        }
    }
    public sealed partial class PanelForm
    {
        async Task ConnectMcp()
        {
            string script=Path.Combine(Store.Root,"ControlDeck","Install-MCP.ps1");
            try
            {
                if(!File.Exists(script))throw new Exception("Install the Control Deck companion files first.");
                status.Text="Connecting Dolphin tools to Codex...";
                using(var process=new Process())
                {
                    process.StartInfo=new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -Root \""+Store.Root+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                    process.Start();var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();
                    await Task.Run(()=>process.WaitForExit());await output;string error=await errors;
                    if(process.ExitCode!=0)throw new Exception(error);
                }
                status.Text="Dolphin MCP connected. Refresh the MCP connection in Codex, or start a new chat.";
            }catch(Exception ex){status.Text=ex.Message;}
        }
        static void RefreshShellShortcut()
        {
            string script=Path.Combine(Store.AppRoot,"Install-Shortcut.ps1");
            if(File.Exists(script))Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+script+"\""){UseShellExecute=false,CreateNoWindow=true});
        }
        void OpenDeckUpdater()
        {
            string script=Path.Combine(Store.Root,"ControlDeck","Update.ps1");
            if(!File.Exists(script)){MessageBox.Show(this,"Install the Control Deck updater first.","Update");return;}
            Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \""+script+"\" -Root \""+Store.Root+"\" -Interactive"){UseShellExecute=false,CreateNoWindow=true});
        }
    }
    sealed class McpCommand
    {
        public string Operation {get;set;}
        public string GameId {get;set;}
        public string Mode {get;set;}
        public int? Players {get;set;}
        public int[] Devices {get;set;}
        public LabCommand Lab {get;set;}
    }
    static class McpCommands
    {
        public static string ValidatePath(string path)
        {
            string full=Path.GetFullPath(path),directory=Path.Combine(Store.AppRoot,"Requests");
            if(!String.Equals(Path.GetDirectoryName(full),directory,StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(Path.GetFileName(full),"^[a-f0-9-]{36}\\.mcp\\.json$"))throw new Exception("MCP requests must use a generated file in Panel/Requests.");
            if(new FileInfo(full).Length>65536)throw new Exception("Request is too large.");
            return full;
        }
        public static void Pending()
        {
            string directory=Path.Combine(Store.AppRoot,"Requests");if(!Directory.Exists(directory))return;
            foreach(string file in Directory.GetFiles(directory,"*.mcp.json").Take(16))
                if(!File.Exists(file+".result.json"))Run(file);
        }
        public static void Run(string path)
        {
            path=ValidatePath(path);string response=path+".result.json";
            try
            {
                var command=Store.Json.Deserialize<McpCommand>(File.ReadAllText(path));
                var games=Library.Scan().Where(g=>!g.Missing).ToList();object result;
                if(command.Operation=="library")result=new {Games=games.Select(g=>new {g.Id,g.Title,g.Path,g.Platform,Mode=Store.Choice(g).Mode,Layout=Store.Effective(g,Store.Choice(g)).Key,Modes=Store.Modes(g),Players=Store.Choice(g).Players,Devices=Store.Choice(g).Devices}),Shaders=FunLabData.Shaders()};
                else if(command.Operation=="settings")
                {
                    if(command.Lab==null || !games.Any(g=>g.Id==command.Lab.GameId))throw new Exception("Choose an installed game.");
                    string labPath=path+".lab.json";
                    try{Store.Atomic(labPath,Store.Json.Serialize(command.Lab));FunLabData.RunCommand(labPath);result=Store.Json.DeserializeObject(File.ReadAllText(labPath+".result.json"));}
                    finally{foreach(string file in new[]{labPath,labPath+".result.json"})if(File.Exists(file))File.Delete(file);}
                }
                else if(command.Operation=="mode")
                {
                    var game=games.FirstOrDefault(g=>g.Id==command.GameId);if(game==null)throw new Exception("Choose an installed game.");
                    if(!Store.Modes(game).Contains(command.Mode))throw new Exception("This mode is not valid for this game.");
                    if(command.Players.HasValue && (command.Players<1 || command.Players>4))throw new Exception("Choose 1 through 4 players.");
                    if(command.Devices!=null && (command.Devices.Length!=4 || command.Devices.Any(d=>d<0 || d>3)))throw new Exception("Supply four device indexes from 0 through 3.");
                    var choice=Store.Choice(game);choice.Mode=command.Mode;
                    if(command.Players.HasValue)choice.Players=command.Players.Value;
                    if(command.Devices!=null)choice.Devices=command.Devices;
                    Store.Apply(game);Store.Save();result=new {Saved=true,game.Id,choice.Mode,choice.Players,choice.Devices};
                }
                else throw new Exception("Unknown panel command.");
                Store.Atomic(response,Store.Json.Serialize(result));
            }
            catch(Exception ex){Store.Atomic(response,Store.Json.Serialize(new {Error=ex.Message}));}
        }
    }
}
