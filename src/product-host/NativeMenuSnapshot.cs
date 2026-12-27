using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Xunji.Product;
namespace Xunji.ProductHost
{
    internal sealed class NativeMenuSnapshot
    {
        private static readonly string[] TitlePanels={
            "_slotPanel","_deletePanel","_systemSettingPanel","_libraryPanel",
        };
        private static readonly string[] MenuPanels={"_savePanel","_loadPanel","_systemSettingsPanel"};
        private static readonly string[] FreePanels={"_savePanel","_saveConfirmPanel","_statPanel","_startTransitionPanel"};
        internal MonoBehaviour Owner;
        internal MenuPanel Menu;
        internal Button Template;
        internal Canvas Canvas;
        internal MenuPageContext Context;
        // 菜单淡入时就排好这一行。能否点击仍由 CanBrowse 和 Begin 的完整条件决定。
        internal bool PrepareRow;
        private static object loadedWorld=new object();
        // 只由原版读档、新游戏的既有通知更新。模组内部应用目标副本时不撤掉本局来源。
        internal static void WorldChanging()=>loadedWorld=new object();
        internal static NativeMenuSnapshot Read()
        {
            var world=loadedWorld;
            var scene=SceneManager.GetActiveScene();var name=scene.name;
            MonoBehaviour owner=name=="Title"?(MonoBehaviour)NativeUiFields.Cached<TitleManager>(typeof(TitleManager)):
                name=="Story"?NativeUiFields.Cached<StoryManager>(typeof(StoryManager)):name=="Free"?NativeUiFields.Cached<FreeManager>(typeof(FreeManager)):null;
            if(owner==null || owner.gameObject.scene.handle!=scene.handle)return null;
            var result=new NativeMenuSnapshot{Owner=owner};var title=name=="Title";
            var panel=title?null:NativeUiFields.Read<CommonPanel>(owner,"_menuPanel");result.Menu=panel?.GetComponent<MenuPanel>();
            result.Template=title?NativeUiFields.Read<Button>(owner,"_startButton"):NativeUiFields.Read<Button>(result.Menu,"_loadButton");
            result.Canvas=result.Template?.GetComponentInParent<Canvas>()?.rootCanvas;
            var input=EventSystem.current;
            var controller=NativeUiFields.Cached<SceneController>(typeof(SceneController));
            // IsLoading仅识别状态3，不能把Prepare/Start也当已完成；当前枚举Complete=4。
            var complete=controller!=null && Convert.ToInt32(NativeUiFields.Read<object>(controller,"_status"))==4;
            bool inner=false;
            foreach(var field in title?TitlePanels:MenuPanels)
                inner|=Visible(NativeUiFields.Read<Component>(title?(object)owner:result.Menu,field));
            if(name=="Free")
            {
                bool panels=false;
                foreach(var field in FreePanels)panels|=Visible(NativeUiFields.Read<Component>(owner,field));
                // CL-014：新版官方回想面板开着也算内层面板（直接读原版 IsStoryLogOpen，编译期绑定新版签名）。
                inner|=FreeSourceGuard.InnerOpen(panels,((FreeManager)owner).IsStoryLogOpen);
            }
            // CL-016：新版 _logOpen 由共享的 OnCommonPanelClose 事件→StoryManager.OnPanelClose 清零（任一 CommonPanel 关闭都会触发），
            // 回想面板自身的 IsOpen 一并核；面板引用缺失时按“已开”处理（不开册页，也不在每帧快照里抛异常；场景已核定有此面板）。
            if(name=="Story")inner|=Visible(NativeUiFields.Read<Component>(owner,"_statusPanel")) || NativeUiFields.Read<bool>(owner,"_logOpen") || StoryLogOpen(owner);
            var group=panel?.GetComponent<CanvasGroup>();
            var stable=panel!=null && panel.isActiveAndEnabled && group!=null && group.alpha>=.99f && group.interactable && group.blocksRaycasts && NativeUiFields.Read<bool>(owner,"_menuOpen");
            var usable=title?NativeInteractable(result.Template):NativeInteractable(NativeUiFields.Read<Button>(result.Menu,"_continueButton"));
            var system=title?null:NativeUiFields.Cached<SaveSystem>(typeof(SaveSystem),"_instance");
            if(!title && system==null)return null;
            result.Context=new MenuPageContext(name,scene.handle,owner.GetInstanceID(),result.Menu!=null?result.Menu.GetInstanceID():0,input!=null?input.GetInstanceID():0,
                true,input!=null && input.isActiveAndEnabled && input.currentInputModule!=null && input.currentInputModule.isActiveAndEnabled,complete,
                owner.isActiveAndEnabled && result.Canvas!=null && result.Canvas.isActiveAndEnabled && usable,stable,inner,Time.timeScale<=.0001f,
                name=="Story" && ((StoryManager)owner).IsStoryPause,name=="Free" && ((FreeManager)owner).IsProcessing,
                title?null:system.CurrentSlot,world);
            result.PrepareRow=!inner && owner.isActiveAndEnabled && input!=null &&
                result.Canvas!=null && result.Canvas.isActiveAndEnabled && result.Template!=null && result.Template.isActiveAndEnabled &&
                (title || panel!=null && panel.isActiveAndEnabled && group!=null &&
                    (group.alpha>0 || NativeUiFields.Read<bool>(owner,"_menuOpen")));
            return result;
        }
        private static bool StoryLogOpen(MonoBehaviour owner)
        {var panel=NativeUiFields.Read<StoryLogPanel>(owner,"_storyLogPanel");return panel==null || panel.IsOpen;}
        private static bool Active(GameObject value)=>value!=null && value.activeInHierarchy;
        internal static bool Visible(Component value)
        {if(value==null || !value.gameObject.activeInHierarchy)return false;var group=value.GetComponent<CanvasGroup>();return group==null || group.alpha>.01f;}
        // 只在主线程同步检查父级。复用列表容量，提前返回时也不留场景引用。
        private static readonly List<CanvasGroup> groups=new List<CanvasGroup>(4);
        internal static bool NativeInteractable(Selectable value)
        {
            if(value==null || !value.isActiveAndEnabled || !value.interactable)return false;
            try
            {
                for(var current=value.transform;current!=null;current=current.parent)
                {
                    bool stop=false;
                    groups.Clear();
                    current.GetComponents(groups);
                    foreach(var group in groups)
                    {
                        if(!group.enabled)continue;
                        if(!group.interactable)return false;
                        stop|=group.ignoreParentGroups;
                    }
                    if(stop)break;
                }
                return true;
            }
            finally{groups.Clear();}
        }
        internal string YeAidIssue()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || Context.Scene!="Free")return YeHealing.Unread;
            try
            {
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                var system=NativeUiFields.Cached<SaveSystem>(typeof(SaveSystem),"_instance");
                var items=NativeUiFields.Read<ItemDatabase>(system,"_itemDatabase");
                if(missions==null || items==null)return YeHealing.Unread;
                // 与原版 ItemDatabase.Save 读同一份书目。不调用 GetFlag 或创建存档。
                var vows=missions.FlagsCollection?.Where(c=>c!=null && c.List!=null).SelectMany(c=>c.List)
                    .Where(f=>f!=null && f.name=="G11000").Distinct().Take(2).ToArray();
                var books=items.Books?.List?.Where(b=>b!=null && b.Id=="8109").Take(2).ToArray();
                var book=books?.Length==1?books[0] as Mortal.Core.Book:null;
                return YeHealing.Issue(vows?.Length==1?vows[0].State:(int?)null,book?.CurrentCount,book?.CurrentMartialLevel);
            }
            catch(MissingFieldException){return YeHealing.Unread;}
            catch(MissingReferenceException){return YeHealing.Unread;}
        }
        internal string LastStandIssue()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || (Context.Scene!="Free" && Context.Scene!="Story"))
                return ZhuLastStand.Unread;
            try
            {
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                if(missions==null)return ZhuLastStand.Unread;
                // 和原版 Switch 读取同一套旗标，不用 GetFlag 补造缺项。
                var flags=missions.FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null &&
                    (f.name=="M60015" || f.name=="G11006" || f.name=="M60082" || f.name=="M70069")).Distinct().ToArray();
                int? Flag(string key)=>flags.SingleOrDefault(f=>f.name==key)?.State;
                return ZhuLastStand.Issue(Flag("M60015"),Flag("G11006"),Flag("M60082"),Flag("M70069"));
            }
            catch(InvalidOperationException){return ZhuLastStand.Unread;}
            catch(MissingFieldException){return ZhuLastStand.Unread;}
            catch(NullReferenceException){return ZhuLastStand.Unread;}
            catch(ArgumentNullException){return ZhuLastStand.Unread;}
        }
        internal KongtongVisit CampusVisit()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || (Context.Scene!="Free" && Context.Scene!="Story"))return null;
            try
            {
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
                if(missions==null || player==null)return null;
                var time=player.GameTime;
                if(ReferenceEquals(time,null))return null;
                var flags=missions.FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null &&
                    (f.name=="S2900_02" || f.name=="S2901_01" || f.name=="M20011" || f.name=="G10004" || f.name=="M20066")).Distinct().ToArray();
                int? Flag(string name)=>flags.SingleOrDefault(f=>f.name==name)?.State;
                var lover=player.Stats.List.SingleOrDefault(v=>v!=null && v.name=="Player_Lover")?.Value;
                var mei=player.Relationships.List.SingleOrDefault(v=>v!=null && v.name=="Relationship_Girl5_虞小梅")?.Value;
                var groups=NativeUiFields.Optional<SubMissionsData>(missions,"_subMissions");
                var outing=groups?.List?.SingleOrDefault(m=>m!=null && m.Name=="S2310");
                return new KongtongVisit(lover,Flag("S2900_02"),Flag("S2901_01"),
                    time.Year*1000+time.Month*10+(int)time.Stage,Flag("M20011"),Flag("G10004"),mei,Flag("M20066"),outing?.CurrentKey);
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(NullReferenceException){return null;}
            catch(ArgumentNullException){return null;}
        }
        internal JianglingJourney Jiangling()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || (Context.Scene!="Free" && Context.Scene!="Story"))return null;
            try
            {
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
                if(missions==null || player==null)return null;
                var flags=missions.FlagsCollection.SelectMany(c=>c.List)
                    .Where(f=>f!=null && (f.name=="M30071" || f.name=="M30080")).Distinct().ToArray();
                int? Flag(string name)=>flags.SingleOrDefault(v=>v.name==name)?.State;
                int? Stat(string name)=>player.Stats.List.SingleOrDefault(v=>v!=null && v.name==name)?.Value;
                int? Affinity(string name)=>player.Relationships.List.SingleOrDefault(v=>v!=null && v.name==name)?.Value;
                return new JianglingJourney(Stat("Player_Lover"),Stat("Player_Behaviour"),Flag("M30071"),
                    Affinity("Relationship_Girl5_虞小梅"),Flag("M30080"),Affinity("Relationship_Brother2"),
                    Affinity("Relationship_Sister1_小師妹"));
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(NullReferenceException){return null;}
            catch(ArgumentNullException){return null;}
        }
        internal KongtongFarewell Farewell()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || (Context.Scene!="Free" && Context.Scene!="Story"))return null;
            try
            {
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
                if(missions==null || player==null)return null;
                // 不用 GetFlag 补项。快照与确认都只读当前世界，两个入口共用这一处判断。
                int? Flag(string key)=>missions.FlagsCollection.SelectMany(c=>c.List)
                    .Where(f=>f!=null && f.name==key).Distinct().SingleOrDefault()?.State;
                int? Stat(string key)=>player.Stats.List.SingleOrDefault(v=>v!=null && v.name==key)?.Value;
                int? Affinity(string key)=>player.Relationships.List.SingleOrDefault(v=>v!=null && v.name==key)?.Value;
                var master=Flag("S0014_02");
                if(!master.HasValue)return null;
                var lover=master==1?null:Stat("Player_Lover");
                if(lover!=6)return KongtongFarewell.FromWorld(master.Value,lover,null,null,null,null,null,null);
                return KongtongFarewell.FromWorld(master.Value,lover,
                    Affinity("Relationship_Girl5_虞小梅"),Affinity("Relationship_Girl6_夏侯蘭"),
                    Affinity("Relationship_Girl7_郁竹"),Affinity("Relationship_Girl8_魏菊"),
                    Flag("M20011"),Stat("Player_Karma"));
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(NullReferenceException){return null;}
            catch(ArgumentNullException){return null;}
        }
        internal ProductNative.TangmenLodging Departure()
        {
            if(Context.Mode!=EntryMode.CurrentWorld || (Context.Scene!="Free" && Context.Scene!="Story"))return null;
            try
            {
                var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                if(player==null || missions==null)return null;
                var time=player.GameTime;
                var ye=player.Relationships.List.SingleOrDefault(r=>r!=null && (int)r.Type==8 && r.name==ProductNative.TangmenLodging.Ye);
                if(ReferenceEquals(time,null) || ye==null)return null;
                var flags=missions.FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null &&
                    (f.name=="E12000" || f.name=="E14000" || f.name=="Facility_001" || f.name=="M20027")).Distinct().ToArray();
                int Flag(string name)=>flags.SingleOrDefault(f=>f.name==name)?.State??-1;
                var groups=NativeUiFields.Optional<SubMissionsData>(missions,"_subMissions");
                var group=groups?.List?.SingleOrDefault(m=>m!=null && m.Name=="S0027");
                return ProductNative.TangmenLodging.FromWorld(time.Year*1000+time.Month*10+(int)time.Stage,
                    Flag("E12000"),ye.Value,Flag("Facility_001"),Flag("M20027"),Flag("E14000"),group?.CurrentKey);
            }
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(NullReferenceException){return null;}
            catch(ArgumentNullException){return null;}
        }
        internal ProductNative.ForgeVisit ForgeProgress()
        {
            if(Context.Scene!="Story")return null;
            try
            {
                var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
                if(player==null || NativeUiFields.Read<string>(player,"_currentStoryScript")!=StoryMenuPolicy.KongtongMenu)return null;
                var missions=NativeUiFields.Cached<MissionManagerData>(typeof(MissionManagerData),"_instance");
                var time=player.GameTime;
                var zhu=player.Relationships.List.SingleOrDefault(r=>r!=null && r.name=="Relationship_Girl7_郁竹");
                if(missions==null || ReferenceEquals(time,null) || zhu==null)return null;
                var flags=missions.FlagsCollection.SelectMany(c=>c.List).Where(f=>f!=null &&
                    (f.name=="M20017" || f.name=="E21007" || f.name=="E21005" || f.name=="E21006" ||
                     f.name=="S2915_01" || f.name=="S2900_01")).Distinct().ToArray();
                int Flag(string key)=>flags.SingleOrDefault(f=>f.name==key)?.State??-1;
                return ProductNative.ForgeVisit.FromCampus(time.Year*1000+time.Month*10+(int)time.Stage,
                    player.CurrentActionCount,Flag("M20017"),zhu.Value,Flag("E21007"),Flag("S2915_01"),Flag("S2900_01"),
                    Flag("E21005"),Flag("E21006"));
            }
            // 缺项或同名不同对象时沿用册中原文，不推断本局进度。
            catch(InvalidOperationException){return null;}
            catch(MissingFieldException){return null;}
            catch(NullReferenceException){return null;}
            catch(ArgumentNullException){return null;}
        }
        internal string Location(BeaconCatalog catalog)
        {
            if(Context.Scene=="Title")return "标题菜单";
            if(Context.Scene=="Free")return "自由行动";
            var player=NativeUiFields.Cached<PlayerStatManagerData>(typeof(PlayerStatManagerData),"_instance");
            var script=player!=null?NativeUiFields.Read<string>(player,"_currentStoryScript"):null;
            if(script==StoryMenuPolicy.FourthBrotherMenu || script==StoryMenuPolicy.RoomMenu)return "弟子房";
            if(script==StoryMenuPolicy.JianglingMenu)return "江陵街头";
            if(script==StoryMenuPolicy.KongtongCaveMenu)return "玄功洞";
            if(script==StoryMenuPolicy.KongtongMenu)return "崆峒日常";
            foreach(var entry in catalog.Events)foreach(var detail in entry.Details)if(detail.Script==script)return entry.Title+" · "+detail.DisplayTitle(false);
            return "剧情中";
        }
    }
}
