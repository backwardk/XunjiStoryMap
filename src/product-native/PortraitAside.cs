using System;
using System.Collections;
using System.Collections.Generic;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;

namespace Xunji.ProductNative
{
    // 九人共用一处题签。只改显示，不注册按钮，不调用存档、剧情或输入接口。
    internal sealed class PortraitAside : MonoBehaviour
    {
        internal Graphic Caption, Counter;
        internal RawImage Prop;
        internal NativePortraitLoader Loader;
        internal readonly List<GameObject> Signs=new List<GameObject>();
        internal Func<string,bool[]> Related;
        private PortraitFocus owner;
        private int generation;

        internal void Point(PortraitFocus next)
        {
            if(!isActiveAndEnabled || next==owner)return;
            Clear();
            owner=next;
            StartCoroutine(Show(next,generation));
        }
        internal void Leave(PortraitFocus previous)
        {
            if(previous==owner)Clear();
        }
        internal void Clear()
        {
            ++generation;
            owner=null;
            StopAllCoroutines();
            foreach(var sign in Signs)if(sign!=null)sign.SetActive(false);
            if(Caption!=null)Caption.enabled=false;
            if(Counter!=null)Counter.enabled=true;
            if(Prop!=null){Prop.enabled=false;Prop.texture=null;}
        }
        private void OnDisable()=>Clear();

        private void Item(string key,int stamp)
        {
            if(Loader==null)return;
            // Items 只登记 pic_* 地址，素材包中的文件路径不能用于加载。
            Loader.Request(key,texture=>
            {
                if(this==null || !isActiveAndEnabled || stamp!=generation || Prop==null || texture==null)return;
                Prop.texture=texture;
                Prop.enabled=true;
            });
        }

        private IEnumerator Show(PortraitFocus who,int stamp)
        {
            yield return new WaitForSecondsRealtime(.35f);
            if(who==null || !who.isActiveAndEnabled || stamp!=generation || !who.GetComponent<Button>().IsInteractable())yield break;
            string text,icon=null;
            switch(who.Person)
            {
                case "girl2":text="衣箱里传来一声：「我不看大夫！」";icon="pic_box_001";break;
                case "girl7":text="「大哥，剑名就叫修罗火龙剑，如何？」";break;
                case "girl5":text="「本梅当恶霸，阿活付账。」";icon="pic_moneybag_001";break;
                case "girl6":text="「手伸来。冻坏了，为师使唤谁？」";break;
                case "sister1":text="说是没事，衣角却没松。";break;
                case "girl8":text="下策是打。上策呢？师出有名地打。";icon="pic_letter_001";break;
                case "girl9":text="「赵活！衣领又歪了！」";break;
                case "girl4":text="「赵兄弟，我就尝一口。」";icon="pic_food_111";break;
                case "girl1":text="「赵君，该你落子了。」";break;
                default:yield break;
            }
            var related=Related(who.Person);
            for(int i=0;i<Signs.Count;i++)Signs[i].SetActive(related[i]);
            if(Counter!=null)Counter.enabled=false;
            // 鼠标指向的人和键盘停留的人可能不同。
            JournalTypography.Set(Caption,who.ActorName+"　"+text);
            Caption.enabled=true;
            if(icon==null)yield break;
            Item(icon,stamp);
            // 两张原版小图只切换一次。慢回调不能覆盖下一幅或另一人物。
            if(who.Person!="girl4" && who.Person!="girl2")yield break;
            yield return new WaitForSecondsRealtime(.72f);
            if(stamp==generation && who!=null)Item(who.Person=="girl4"?"pic_food_112":"pic_box_002",++generation);
        }
    }
}
