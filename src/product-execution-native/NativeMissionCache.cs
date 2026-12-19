using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class MissionCacheItem {public string Mission,CheckKey,ResourceName;}
    [Serializable] public sealed class MissionAttachment
    {
        public bool MainStart;public PositionType MainPosition;public string MainKey;
        public MissionCacheItem MainCheck;public List<MissionCacheItem> Active;
    }
    internal static class NativeMissionCache
    {
        internal static MissionAttachment Capture()
        {
            var manager=NativeFields.Existing<MissionManagerData>();
            MissionCacheItem Item(string mission,MissionCheckData check)=>check==null?null:new MissionCacheItem{Mission=mission,CheckKey=check.Key,ResourceName=check.name};
            var active=manager.ActiveSubMissions;
            return new MissionAttachment{MainStart=manager.MainMissionStart,MainPosition=manager.MainMissionPosition,MainKey=manager.MainMissionKey,
                MainCheck=Item(NativeFields.Get<MissionData>(manager,"_main").Name,manager.MainCheckData),
                Active=active==null?null:active.Select(pair=>Item(pair.Key,pair.Value)??throw new InvalidOperationException("空活动任务缓存")).ToList()};
        }
        private static MissionCheckData Resolve(MissionCacheItem saved,bool main)
        {
            if(saved==null)return null;var manager=NativeFields.Existing<MissionManagerData>();
            var data=main?NativeFields.Get<MissionData>(manager,"_main"):
                NativeFields.Get<SubMissionsData>(manager,"_subMissions").List.Single(m=>m.Name==saved.Mission);
            if(data.Name!=saved.Mission)throw new InvalidOperationException("任务资源身份不同");
            // GetByKey 只定位已有静态资源；不调用条件检查或 UpdateActiveSubMissions。
            var check=data.GetByKey(saved.CheckKey);
            if(check==null || check.name!=saved.ResourceName)throw new InvalidOperationException("任务缓存资源已变化");return check;
        }
        internal static void Validate(MissionAttachment saved)
        {if(saved==null)throw new InvalidOperationException("任务附件缺失");Resolve(saved.MainCheck,true);if(saved.Active!=null)foreach(var item in saved.Active)Resolve(item,false);}
        internal static void Restore(MissionAttachment saved)
        {
            Validate(saved);var manager=NativeFields.Existing<MissionManagerData>();
            var active=saved.Active?.ToDictionary(i=>i.Mission,i=>Resolve(i,false),StringComparer.Ordinal);
            NativeFields.Set(manager,"<MainMissionStart>k__BackingField",saved.MainStart);
            NativeFields.Set(manager,"<MainMissionPosition>k__BackingField",saved.MainPosition);
            NativeFields.Set(manager,"<MainMissionKey>k__BackingField",saved.MainKey);
            NativeFields.Set(manager,"<MainCheckData>k__BackingField",Resolve(saved.MainCheck,true));
            NativeFields.Set(manager,"<ActiveSubMissions>k__BackingField",active);
        }
    }
}
