// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DolphinPanel
{
    static class SportsAudio
    {
        public static bool Supported(Game game){return game.Id=="RSPE01" && game.Revision==1;}
        public static bool MusicMuted(Ini ini){return String.Equals(ini.Get("Main.ControlDeck","MuteMusic","False"),"True",StringComparison.OrdinalIgnoreCase);}
        public static int Volume(Ini ini){
            int value;
            string fallback=new Ini(Path.Combine(Store.Config,"Dolphin.ini")).Get("DSP","Volume","100");
            return Int32.TryParse(ini.Get("DSP","Volume",fallback),out value)?Math.Max(0,Math.Min(100,value)):100;
        }
        public static void Write(Ini ini,Game game,int? volume,bool? musicMuted){
            if(volume.HasValue && (volume.Value<0 || volume.Value>100))throw new ArgumentOutOfRangeException("volume","Choose a volume from 0 to 100.");
            if(musicMuted.HasValue && !Supported(game))throw new InvalidOperationException("Music control requires Wii Sports USA, revision 1.");
            if(volume.HasValue)ini.Set("DSP","Volume",volume.Value.ToString());
            if(musicMuted.HasValue)ini.Set("Main.ControlDeck","MuteMusic",musicMuted.Value?"True":"False");
        }
    }

    public sealed partial class PanelForm
    {
        Button soundButton;
        void OpenSportsSound(){
            var game=Selected;
            if(game==null || game.Missing || !game.Id.StartsWith("RSP"))return;
            var saved=new Ini(FunLabData.GameFile(game));
            using(var dialog=new Form{Text="Wii Sports sound",ClientSize=new Size(460,295),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10)}){
                var music=new CheckBox{Text="Mute music",Checked=SportsAudio.MusicMuted(saved),Enabled=SportsAudio.Supported(game),Bounds=new Rectangle(22,18,400,28)};
                var note=new Label{Text=music.Enabled?"Silence the soundtrack and fanfares on the next game launch.":"Music control is available for the US revision 1 disc.",Bounds=new Rectangle(43,48,395,40)};
                var master=new CheckBox{Text="Mute all sound",Checked=FunLabData.Read(game).Muted,Bounds=new Rectangle(22,94,400,28)};
                var volume=new TrackBar{Minimum=0,Maximum=100,SmallChange=1,LargeChange=10,TickFrequency=10,Value=SportsAudio.Volume(saved),Bounds=new Rectangle(18,165,420,45),AccessibleName="Wii Sports volume"};
                var level=new Label{Bounds=new Rectangle(24,137,410,25)};
                Action refresh=delegate{volume.Enabled=!master.Checked;level.Text="Game volume   "+volume.Value+"%";};
                master.CheckedChanged+=delegate{refresh();};volume.ValueChanged+=delegate{refresh();};refresh();
                var save=new Button{Text="Save sound",DialogResult=DialogResult.OK,Bounds=new Rectangle(205,239,115,35)};
                var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(330,239,108,35)};
                dialog.Controls.AddRange(new Control[]{music,note,master,level,volume,save,cancel});dialog.AcceptButton=save;dialog.CancelButton=cancel;
                PanelTheme.Apply(dialog);
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    string file=FunLabData.GameFile(game);var ini=new Ini(file);
                    if(File.Exists(file))Store.Backup(file,"Sound-"+game.Id+".ini");
                    SportsAudio.Write(ini,game,volume.Value,music.Enabled?(bool?)music.Checked:null);
                    ini.Set("DSP","Muted",master.Checked?"True":"False");ini.Save(file);
                    ApplySportsMaster(game,master.Checked,volume.Value);
                }catch(Exception ex){Error(ex);}
            }
        }
        async void ApplySportsMaster(Game game,bool muted,int volume){
            status.Text="Wii Sports sound saved for the next launch.";
            if(!NativeBridge.Available)return;
            try{
                var current=(Dictionary<string,object>)await NativeBridge.Call("status",new {});
                if(Convert.ToString(current["game_id"])!=game.Id)return;
                await NativeBridge.Call("game_audio_set",new {game_id=game.Id,muted=muted,volume=volume});
                status.Text="Game volume applied. Music changes take effect when Wii Sports restarts.";
            }catch(Exception){status.Text="Wii Sports sound saved. Relaunch the game to apply it.";}
        }
    }
}
