using System;
using System.Linq;
using Mortal.Core;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    internal static class NativeWorld
    {
        internal static GameSave Capture()
        {
            var system=NativeFields.Existing<SaveSystem>();var player=NativeFields.Existing<PlayerStatManagerData>();
            var missions=NativeFields.Existing<MissionManagerData>();var shop=NativeFields.Get<ShopDatabase>(system,"_shopDatabase");
            // 不调用 CreateSaveData/MissionManagerData.Save：后者会写 Alpha_001。
            // 时间戳属于捕获元数据而非世界；固定为0，不在比较时任意忽略玩法字段。
            var result=new GameSave{Version=UnityEngine.Application.version,TimeTick=0,IsDemo=NativeFields.Get<bool>(system,"_isDemo")};
            player.Save(result);
            result.CurrentStoryScript=NativeFields.Get<string>(player,"_currentStoryScript");
            result.FreeRandomState=ValueGraph.Copy(NativeFields.Get<UnityRandomState>(player,"_freeRandomState"));
            var main=NativeFields.Get<MissionData>(missions,"_main");
            result.MainMission.Name=main.Name;result.MainMission.Key=main.CurrentKey;
            result.IsTriggerSubMission=NativeFields.Get<bool>(missions,"_isTriggerSubMission");
            result.TriggerSubMissionKey=NativeFields.Get<string>(missions,"_triggerSubMissionKey");
            foreach(var item in NativeFields.Get<SubMissionsData>(missions,"_subMissions").List)
                result.SubMissions.Add(new MissionSave{Name=item.Name,Key=item.CurrentKey});
            foreach(var collection in missions.FlagsCollection)
                foreach(var flag in collection.List)result.EventFlags.Add(new EventFlagSave{Name=flag.name,State=flag.State});
            NativeFields.Get<ItemDatabase>(system,"_itemDatabase").Save(result);
            shop.Save(result);
            if(shop.Consumables==null)throw new InvalidOperationException("商店消耗品未初始化");
            result.Shop.Consumables=shop.Consumables.Select(item=>new ShopItemSave{Id=item.Data.Id,Count=item.Count}).ToList();
            result.RestoreData=NativeFields.Get<string>(system,"_restoreData");
            // CL-015：GameSave.StoryLogs 按原版 CreateSaveData(true) 的规则投影（Story 场景只到重启位置），不调用 CreateSaveData/StoryLogData.Save。
            NativeStoryLog.Project(result,NativeStoryLog.Capture(),player.CurrentScene=="Story");
            return ValueGraph.Copy(result);
        }
        internal static void Load(GameSave copy)
        {
            var system=NativeFields.Existing<SaveSystem>();
            // CL-015：ExecuteLoadGameData 不调用 StoryLogData.Load（26237817 IL 已核），copy.StoryLogs 不会被读入；回想运行记录保持原样，首指令前另行核对。
            NativeFields.Method(typeof(SaveSystem),"ExecuteLoadGameData",typeof(GameSave)).Invoke(system,new object[]{copy});
            // 原生 Load 只用 StartStoryScript；此字段必须与保存锚点分开恢复。
            NativeFields.Set(NativeFields.Existing<PlayerStatManagerData>(),"_currentStoryScript",copy.CurrentStoryScript);
            NativeFields.Set(NativeFields.Existing<PlayerStatManagerData>(),"_startStoryScript",copy.StartStoryScript);
        }
    }
}
