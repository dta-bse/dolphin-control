// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DolphinPanel
{
    public sealed partial class PanelForm
    {
        static readonly HttpClient artworkClient=new HttpClient { Timeout=TimeSpan.FromSeconds(8), MaxResponseContentBufferSize=2*1024*1024 };
        static readonly SemaphoreSlim coverDownloads=new SemaphoreSlim(3);
        readonly HashSet<string> pendingCovers=new HashSet<string>(), failedCovers=new HashSet<string>();

        static Bitmap ReadCover(string path)
        {
            try {
                using(var stream=File.OpenRead(path))
                using(var decoded=Image.FromStream(stream,true,true))return new Bitmap(decoded);
            } catch(IOException){return null;} catch(ArgumentException){return null;} catch(OutOfMemoryException){return null;} catch(UnauthorizedAccessException){return null;}
        }

        Image Cover(Game game)
        {
            if(game.Managed!=null)return ConsoleCover(game);
            string path=Path.Combine(Store.User,"Cache","GameCovers",game.Id+".png");
            Image image;
            if(!coverImages.TryGetValue(game.Id,out image))coverImages[game.Id]=image=ReadCover(path);
            if(image!=null)return image;
            if(Visible && !game.Missing && !failedCovers.Contains(game.Id) && pendingCovers.Add(game.Id))FetchCover(game,path);
            if(!coverImages.TryGetValue(game.Platform,out image)){
                string resource="Platform_"+(game.IsGameCube?"Gamecube":"Wii")+"@4x.png";
                coverImages[game.Platform]=image=ReadCover(Path.Combine(Store.Root,"Dolphin-x64","Sys","Resources",resource))??Icon.ToBitmap();
            }
            return image;
        }

        static string CoverRegion(char code)
        {
            switch(code){case 'E':return "US";case 'J':return "JA";case 'K':case 'Q':case 'T':return "KO";
                case 'D':return "DE";case 'F':return "FR";case 'I':return "IT";case 'S':return "ES";default:return "EN";}
        }
        static async Task<bool> DownloadCover(string id,string path)
        {
            string preferred=CoverRegion(id[3]);
            foreach(string region in preferred=="EN"?new[]{"EN"}:new[]{preferred,"EN"}){
                using(var response=await artworkClient.GetAsync("https://art.gametdb.com/wii/cover/"+region+"/"+id+".png").ConfigureAwait(false)){
                    if(response.StatusCode==System.Net.HttpStatusCode.NotFound)continue;
                    response.EnsureSuccessStatusCode();
                    byte[] bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    using(var input=new MemoryStream(bytes))
                    using(var decoded=Image.FromStream(input,true,true)){
                        if(decoded.RawFormat.Guid!=ImageFormat.Png.Guid || decoded.Width<16 || decoded.Height<16)return false;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        File.WriteAllBytes(temp,bytes);
                        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                    return true;
                }
            }
            return false;
        }
        async void FetchCover(Game game,string path)
        {
            await coverDownloads.WaitAsync();
            try {
                if(IsDisposed || Disposing)return;
                if(!await Task.Run(()=>DownloadCover(game.Id,path))){failedCovers.Add(game.Id);return;}
                if(IsDisposed || Disposing)return;
                var image=ReadCover(path);
                if(image==null){failedCovers.Add(game.Id);return;}
                coverImages[game.Id]=image;
                if(Selected!=null && Selected.Id==game.Id)cover.Image=image;
                library.Invalidate();
            }catch(Exception){failedCovers.Add(game.Id);}
            finally{pendingCovers.Remove(game.Id);coverDownloads.Release();}
        }
    }
}
