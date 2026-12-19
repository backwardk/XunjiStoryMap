using System;
using System.Collections.Generic;
using Xunji.Product;

namespace Xunji.StoryMap
{
    internal sealed partial class StoryFight
    {
        // 一次动身一份。沿用原版报出的脚本和回程，既不执行脚本，也不替原版抽取遭遇。
        internal sealed partial class Journey
        {
            private Step current;
            private string returnTo,second,travel;
            private int scene,owner;
            private long generation;

            // 人物页和细目页共用分支 ID。上元和谷底沿用主线行程，不能按章名推定来路。
            private static readonly Dictionary<string,string> RomanceOpenings=new Dictionary<string,string>(StringComparer.Ordinal)
            {
                ["xiang-lantern-company"]="ch4_7_1",
                ["ye-valley-journey"]="ch5_4_1",
                ["lan-snow-confession"]="S2504_02"
            };

            // 只跟随实际走到的雪山脚本。首战胜出或绕过首战皆可同行，独行、败亡即止。
            private static readonly Dictionary<string,Step> SnowSteps=new Dictionary<string,Step>(StringComparer.Ordinal)
            {
                ["S2504_02"]=new Step(next:new[]{"S2504_02_01"},encounters:new[]{new StoryFight("Combat","S2504_01","S2504_02_02",Follow.Victory)}),
                ["S2504_02_01"]=new Step(next:new[]{"S2504_02_03"}),
                ["S2504_02_02"]=new Step(next:new[]{"S2504_02_03"}),
                ["S2504_02_03"]=new Step(next:new[]{"S2504_02_04"}),
                ["S2504_02_04"]=new Step(next:new[]{"S2504_02_06"}),
                ["S2504_02_06"]=new Step(encounters:new[]{new StoryFight("Combat","S2504_02","S2504_02_07")})
            };

            internal static bool TryOpening(string route,out string start)=>
                Openings.TryGetValue(route,out start) || CampaignOpenings.TryGetValue(route,out start) ||
                RomanceOpenings.TryGetValue(route,out start);

            // 三处原版休憩脚本会重载 Story。只有实际收到了指定休憩开场，才接收新场景。
            internal bool MayReload=>current?.reload!=null;

            internal bool Advance(string opening,SourceCursor start)
            {
                if(start.SceneHandle==0 || start.LuaOwnerId==0 || start.Generation<=generation ||
                   string.IsNullOrEmpty(start.Script) ||
                   !StepsByScript.TryGetValue(start.Script,out var step) &&
                   !CampaignSteps.TryGetValue(start.Script,out step) &&
                   !SnowSteps.TryGetValue(start.Script,out step))
                    return false;
                if(current==null)
                {
                    if(opening!=start.Script)return false;
                }
                else if(MayReload)
                {
                    if(scene==start.SceneHandle || start.Script!=current.reload)return false;
                }
                else
                {
                    if(scene!=start.SceneHandle || owner!=start.LuaOwnerId)return false;
                    string resume=current.resume ? returnTo : current.read==Slot.Second ? second :
                        current.read==Slot.Travel ? travel : null;
                    if(start.Script!=resume && Array.IndexOf(current.next,start.Script)<0)return false;
                }
                generation=start.Generation;
                scene=start.SceneHandle;
                owner=start.LuaOwnerId;
                current=step;
                // 原版两个临时回程槽和旅途进度独立。读档、退出或动身另往时整份行程丢弃。
                if(step.remember!=null)returnTo=step.remember;
                if(step.second!=null)second=step.second;
                if(step.travel!=null)travel=step.travel;
                return true;
            }

            internal StoryFight Resolve(string scene,string level,string script,string next)
            {
                if(current==null || next!="Story")return null;
                foreach(var encounter in current.encounters)
                {
                    if(!encounter.Matches(scene,level,script,next))continue;
                    current=null;
                    // 仅绑定本次动身。静态登记不能持有运行中的场次或选择。
                    return new StoryFight(scene,level,script,encounter.follow,path:this);
                }
                return null;
            }

            private enum Slot { None,Second,Travel }

            private sealed class Step
            {
                internal readonly string[] next;
                internal readonly bool resume;
                internal readonly string remember,second,travel,reload;
                internal readonly Slot read;
                internal readonly StoryFight[] encounters;
                internal Step(string[] next=null,bool resume=false,string remember=null,StoryFight[] encounters=null,
                    Slot read=Slot.None,string second=null,string travel=null,string reload=null)
                {
                    this.next=next??Array.Empty<string>();
                    this.resume=resume;
                    this.remember=remember;
                    this.read=read;
                    this.second=second;
                    this.travel=travel;
                    this.reload=reload;
                    this.encounters=encounters??Array.Empty<StoryFight>();
                }
            }
        }
    }
}
