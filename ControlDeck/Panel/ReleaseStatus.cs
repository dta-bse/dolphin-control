// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace DolphinPanel
{
    public sealed partial class PanelForm
    {
        Label releaseStatus;
        Button updateButton;
        Timer releaseTimer;
        string installedTag;
        static readonly HttpClient releaseClient=new HttpClient{Timeout=TimeSpan.FromSeconds(10)};

        void StartReleaseChecks()
        {
            string file=Path.Combine(Store.Root,"ControlDeck","version.json");
            if(!File.Exists(file))return;
            try{installedTag=ReadTag(File.ReadAllText(file),"tag");}
            catch(Exception){releaseStatus.Text="Build version unavailable";return;}
            releaseStatus.Text="Installed "+installedTag;
            releaseTimer=new Timer{Interval=15000};
            releaseTimer.Tick+=CheckForRelease;
            releaseTimer.Start();
        }
        static string ReadTag(string json,string key)
        {
            var fields=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            return Convert.ToString(fields[key]);
        }
        internal static bool NewerRelease(string current,string latest)
        {
            return Version.Parse(latest.TrimStart('v'))>Version.Parse(current.TrimStart('v'));
        }
        async void CheckForRelease(object sender,EventArgs args)
        {
            releaseTimer.Stop();
            try{
                using(var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/dta-bse/dolphin-control/releases/latest")){
                    request.Headers.UserAgent.ParseAdd("Dolphin-Control-Panel/1.0");
                    using(var response=await releaseClient.SendAsync(request)){
                        response.EnsureSuccessStatusCode();
                        string latest=ReadTag(await response.Content.ReadAsStringAsync(),"tag_name");
                        if(IsDisposed || Disposing)return;
                        bool newer=NewerRelease(installedTag,latest);
                        releaseStatus.Text=newer?installedTag+"  ·  "+latest+" available":installedTag+"  ·  Up to date";
                        updateButton.Text=newer?"Update now":"Updates";
                    }
                }
            }catch(Exception){if(!IsDisposed && !Disposing)releaseStatus.Text=installedTag+"  ·  Update check unavailable";}
            finally{if(!IsDisposed && !Disposing){releaseTimer.Interval=600000;releaseTimer.Start();}}
        }
    }
}
