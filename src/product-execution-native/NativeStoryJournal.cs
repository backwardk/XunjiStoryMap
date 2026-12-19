using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
using UnityEngine.SceneManagement;
using Xunji.Product;

namespace Xunji.ExecutionNative
{
    // 只在原版菜单已稳定时按需取一次。标题和在局共用原版全局记录，出发条件只取本局。
    internal static class NativeStoryJournal
    {
        internal static StoryJournal Capture(BeaconBrowserModel page)
        {
            if(page==null || page.Closed || page.Draft!=null || page.ConditionsOpen ||
                !StoryJournal.Supports(page.Catalog.Build))return null;
            string scene=SceneManager.GetActiveScene().name;
            bool current=(scene=="Free" || scene=="Story") && page.AllowedEntryMode==EntryMode.CurrentWorld;
            if(!current && scene!="Title")return null;
            JournalWorld world=null;
            var history=UniverseLines();
            try
            {
                if(current)
                {
                    var player=NativeFields.Existing<PlayerStatManagerData>();
                    if(player==null)return null;
                    world=Locations(player,scene);
                }
            }
            catch(InvalidOperationException) { return null; }
            catch(MissingFieldException) { return null; }
            catch(InvalidCastException) { return null; }
            return new StoryJournal(page.Catalog,history,world);
        }

        // 与原版 ExistKey 一致，只读键。不得调用 GetStoryText，它会改动记录和快进状态。
        private static IEnumerable<string> UniverseLines()
        {
            try
            {
                var system=NativeFields.Existing<SaveSystem>();
                if(system==null)return null;
                var global=NativeFields.Get<ReadStorySystem>(system,"_readStorySystem");
                if(global==null)return null;
                return NativeFields.Get<Dictionary<string,bool>>(global,"_dicStoryIndex")?.Keys;
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(InvalidCastException){return null;}
        }

        // 读取不到活动条件时只隐藏该提示，仍可查阅其他剧情。
        private static JournalWorld Locations(PlayerStatManagerData player,string scene)
        {
            try
            {
                var time=player.GameTime;
                var missions=NativeFields.Existing<MissionManagerData>();
                if(ReferenceEquals(time,null) || missions==null || missions.FlagsCollection==null)return null;
                var zhu=player.Relationships?.List?.SingleOrDefault(r=>r!=null && r.name=="Relationship_Girl7_郁竹");
                var flags=missions.FlagsCollection.Where(c=>c?.List!=null).SelectMany(c=>c.List)
                    .Where(f=>f!=null && JournalWorld.Relevant(f.name)).Distinct()
                    .Select(f=>new KeyValuePair<string,int>(f.name,f.State));
                bool campus=scene=="Story" && NativeFields.Get<string>(player,"_currentStoryScript")==StoryMenuPolicy.KongtongMenu;
                return new JournalWorld(time.Year*1000+time.Month*10+(int)time.Stage,player.CurrentActionCount,
                    zhu?.Value,campus,scene=="Free",flags);
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(InvalidCastException){return null;}
        }
    }
}
