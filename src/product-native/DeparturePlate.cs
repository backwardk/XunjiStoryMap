using System;
using System.Collections;
using System.Collections.Generic;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
using Xunji.Product;

namespace Xunji.ProductNative
{
    // 核对页右幅独立于文字滚动区。只读已选来路和核对页已有的前情，不申请新的预览或执行许可。
    internal sealed class DeparturePlate:MonoBehaviour
    {
        private NativePortraitLoader loader;
        private string entry,branch;
        private RectTransform stage,guest;
        private float width,height;
        internal float TextWidth {get;private set;}

        internal static DeparturePlate Prepare(RectTransform parent,BeaconBrowserModel model,
            Dictionary<string,string> chapters,Action<NativePortraitLoader,RectTransform,string,float,float> draw)
        {
            var context=model.SelectedBranchContext;
            string branch=context?.BranchId;
            var route=model.RouteMode?model.SelectedRoute:null;
            string scene=branch switch
            {
                "xiang-lantern-company"=>"screen_mountain_road1",
                "lan-snow-confession"=>"screen_snow_mountain",
                "ye-valley-journey"=>"screen_center",
                "ye-return-betrothal"=>"screen_center_evening",
                "mei-confession-vows" or "zhu-relationship-vows"=>"screen_section_001_fist_day",
                _=>StorySceneIndex.Find(route?.Mission)??StorySceneIndex.Find(route?.Script)
            };
            if(scene==null && route==null && model.SelectedId!=null)
            {
                chapters.TryGetValue(model.SelectedId,out scene);
            }
            if(scene==null || parent.rect.width<1120 || parent.rect.height<400)return null;
            var current=parent.GetComponentInChildren<DeparturePlate>();
            if(current!=null && current.entry==model.SelectedId && current.branch==branch)return current;
            float w=Math.Min(760,parent.rect.width*.46f);
            float h=Math.Min(parent.rect.height-48,w*.73f);
            var pane=JournalWidgets.Box(parent,"DeparturePlate",new JournalBox(parent.rect.width-w-12,18,w,h));
            pane.gameObject.AddComponent<RectMask2D>();
            var plate=pane.gameObject.AddComponent<DeparturePlate>();
            plate.stage=pane;plate.width=w;plate.height=h;plate.branch=branch;plate.entry=model.SelectedId;
            plate.TextWidth=parent.rect.width-w-48;
            plate.loader=pane.gameObject.AddComponent<NativePortraitLoader>();
            draw(plate.loader,pane,scene,w,h);
            plate.Opening();
            return plate;
        }

        private void Opening()
        {
            if(branch=="xiang-lantern-company")
            {
                // ch4_7_1：两种来路都有赵活与大师兄，同行人另看 M40014。
                Actor("ZhaoHuo","Player_主角/normal",-481,true);
                Actor("Brother","Brother1/normal",0,true);
            }
            else if(branch=="lan-snow-confession")
            {
                // S2504_02：师父在 L2，赵活从右侧走到 R1 才开口。
                Actor("Teacher","Girl6_小蘭/normal",-481,true);
                var player=Actor("ZhaoHuo","Player_主角/nervous1",681,false);
                Texture2D calm=null;
                loader.Request(NativePortraitLoader.Prefix+"Player_主角/normal.png",t=>calm=t);
                loader.Opening=Arrive(player,false,2f,()=>calm);
            }
            else if(branch=="ye-return-betrothal")
                Actor("Yunshang","Girl2_葉雲裳/normal",0,true);
        }

        // 人物只代表当前采用的前情。预览尚未采用时，不提前安排拟变更的同行人。
        internal void ShowPremise(RomancePremiseOffer offer,bool applied)
        {
            int state=offer!=null && offer.Available && offer.BranchId==branch && offer.EventId==entry
                ?(applied?offer.AfterValue:offer.BeforeValue):-1;
            bool show=branch switch
            {
                "xiang-lantern-company" or "mei-confession-vows"=>state==1,
                "zhu-relationship-vows"=>state==2,
                _=>false
            };
            if(!show)
            {
                if(guest!=null){guest.gameObject.SetActive(false);Destroy(guest.gameObject);guest=null;}
                return;
            }
            if(guest!=null)return;
            bool xiang=branch=="xiang-lantern-company";
            string portrait=xiang?"Girl4_龍湘/normal":branch=="mei-confession-vows"?"Girl5_小梅/laugh1":"Girl7_小竹/normal";
            guest=Actor("Companion",portrait,xiang?481:0,!xiang);
            StartCoroutine(Arrive(guest,!xiang,1.1f,null));
        }

        // 与原版路线插图共用整张画布、站位和基线。贴图未到或已离开本页就不画。
        private RectTransform Actor(string name,string path,int offset,bool right)
        {
            var holder=JournalWidgets.Box(stage,name,new JournalBox(width*(.5f+offset/1920f),height*3/1080,0,height));
            loader.Request(NativePortraitLoader.Prefix+path+".png",texture=>
            {
                if(texture==null || holder==null || !holder.gameObject.activeInHierarchy)return;
                float w=height*texture.width/texture.height;
                var face=JournalWidgets.Box(holder,"Image",new JournalBox(-w/2,0,w,height)).gameObject.AddComponent<RawImage>();
                face.raycastTarget=false;face.texture=texture;
                if(right)face.uvRect=new Rect(1,0,-1,1);
            });
            return holder;
        }

        private IEnumerator Arrive(RectTransform holder,bool left,float duration,Func<Texture2D> settled)
        {
            var end=holder.anchoredPosition;
            var start=new Vector2(left?-width*.5f:width*1.5f,end.y);
            holder.anchoredPosition=start;
            while(holder!=null && holder.gameObject.activeSelf && loader.Loaded+loader.Failed<loader.Requested)yield return null;
            if(holder==null || !holder.gameObject.activeSelf)yield break;
            var face=holder.GetComponentInChildren<RawImage>();
            if(face==null)yield break;
            var walk=StandingPortrait.WalkStage(holder,start,end,duration);
            while(holder!=null && holder.gameObject.activeSelf && walk.MoveNext())yield return walk.Current;
            if(face!=null && settled?.Invoke() is Texture2D normal)face.texture=normal;
        }
    }
}
