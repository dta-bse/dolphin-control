// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DolphinPanel
{
    sealed class HeaderCacheEntry
    {
        public long Length,WriteTicks,ToolTicks;
        public string Header;
    }
    static class LibraryCache
    {
        static readonly object gate=new object();
        static Dictionary<string,HeaderCacheEntry> entries;
        internal static int Reads;
        static string CachePath {get{return Path.Combine(Store.AppRoot,"library-metadata.json");}}
        static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=16000000};}
        static void Load()
        {
            if(entries!=null)return;
            try{entries=Serializer().Deserialize<Dictionary<string,HeaderCacheEntry>>(File.ReadAllText(CachePath));}catch{}
            entries=new Dictionary<string,HeaderCacheEntry>(entries??new Dictionary<string,HeaderCacheEntry>(),StringComparer.OrdinalIgnoreCase);
        }
        public static string Read(string file,Func<string,string> reader)
        {
            file=Path.GetFullPath(file);var info=new FileInfo(file);
            long tool=File.GetLastWriteTimeUtc(Path.Combine(Store.Root,"Dolphin-x64","DolphinTool.exe")).Ticks;
            lock(gate)
            {
                Load();HeaderCacheEntry entry;
                if(entries.TryGetValue(file,out entry) && entry!=null && entry.Length==info.Length && entry.WriteTicks==info.LastWriteTimeUtc.Ticks && entry.ToolTicks==tool && !String.IsNullOrEmpty(entry.Header))return entry.Header;
                string result=reader(file);Reads++;
                // A failed/malformed tool result must never poison future scans.
                var parsed=Serializer().Deserialize<Dictionary<string,object>>(result);
                if(parsed==null || !parsed.ContainsKey("game_id"))throw new InvalidDataException("Dolphin returned incomplete game metadata.");
                entries[file]=new HeaderCacheEntry{Length=info.Length,WriteTicks=info.LastWriteTimeUtc.Ticks,ToolTicks=tool,Header=result};
                string temporary=CachePath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(temporary,Serializer().Serialize(entries),new UTF8Encoding(false));
                    if(File.Exists(CachePath))File.Replace(temporary,CachePath,null);else File.Move(temporary,CachePath);
                }
                catch(IOException){}catch(UnauthorizedAccessException){}
                finally{if(File.Exists(temporary))try{File.Delete(temporary);}catch{}}
                return result;
            }
        }
        internal static void Test()
        {
            string file=Path.Combine(Path.GetTempPath(),"DolphinMetadataCache-"+Guid.NewGuid().ToString("N"));
            File.WriteAllText(file,"metadata fixture");int calls=0;
            Func<string,string> read=delegate(string path){calls++;return "{\"game_id\":\"TEST01\",\"internal_name\":\"Synthetic metadata\"}";};
            try
            {
                Read(file,read);Read(file,read);if(calls!=1)throw new Exception("Unchanged game headers were read twice.");
                File.AppendAllText(file," changed");Read(file,read);if(calls!=2)throw new Exception("Changed game metadata was not refreshed.");
            }
            finally{File.Delete(file);lock(gate){if(entries!=null)entries.Remove(file);}}
        }
    }
}
