using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MortalStoryMap.NativeJournal;

namespace Xunji.ProductNative
{
    // 纸心取原版纸笺的无字区，等比例镜像铺开。底下保留实色，以免卷首透进来。
    internal sealed class LeafPaper:RawImage
    {
        private bool native;
        internal void Bind(Sprite paper)
        {
            raycastTarget=false;
            if(paper!=null && !paper.packed && paper.texture!=null)
            {
                var s=paper.rect;
                texture=paper.texture;
                uvRect=new Rect((s.x+32)/texture.width,(s.y+50)/texture.height,170f/texture.width,201f/texture.height);
                native=true;
            }
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            var r=rectTransform.rect;
            int nx=Mathf.Clamp(Mathf.CeilToInt(r.width/12),1,170),ny=Mathf.Clamp(Mathf.CeilToInt(r.height/12),1,92);
            float Mirror(float v)=>Mathf.PingPong(v,1);
            for(int j=0;j<=ny;j++)
            for(int i=0;i<=nx;i++)
            {
                float a=i/(float)nx,b=j/(float)ny,x=r.width*a,y=r.height*b;
                float edge=Math.Min(Math.Min(x,r.width-x),Math.Min(y,r.height-y));
                float tone=Mathf.PerlinNoise(x*.008f,y*.008f);
                float shade=Mathf.Clamp01(1-edge/45f)*.18f+.07f*(1-tone)+.024f*(1-b);
                var paint=native?new Color(1,.995f,.99f):new Color(.97f,.93f,.83f);
                paint=Color.Lerp(paint,new Color(.42f,.24f,.075f),shade);
                var uv=new Vector2(uvRect.x+Mirror(x/337f+.06f*tone)*uvRect.width,
                                   uvRect.y+Mirror(y/400f+.06f*tone)*uvRect.height);
                int n=m.currentVertCount;
                m.AddVert(new Vector3(r.xMin+x,r.yMin+y),paint,uv);
                if(i>0 && j>0){m.AddTriangle(n-nx-2,n-1,n);m.AddTriangle(n-nx-2,n,n-nx-1);}
            }
        }
    }

    // 笺边双线与画心内沿跟随窗口尺寸，不参与射线和焦点选择。
    internal sealed class LeafBorder:MaskableGraphic
    {
        internal bool Photo;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            void Bar(float l,float b,float h,float t,Color ink)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(new Vector3(l,b),ink,Vector2.zero);
                mesh.AddVert(new Vector3(l,t),ink,Vector2.zero);
                mesh.AddVert(new Vector3(h,t),ink,Vector2.zero);
                mesh.AddVert(new Vector3(h,b),ink,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            void Frame(float margin,float width,Color ink)
            {
                float l=r.xMin+margin,h=r.xMax-margin,t=r.yMax-margin,b=r.yMin+margin;
                Bar(l,b,h,b+width,ink);Bar(l,t-width,h,t,ink);
                Bar(l,b+width,l+width,t-width,ink);Bar(h-width,b+width,h,t-width,ink);
            }
            var dark=new Color(.23f,.135f,.08f,.78f);
            if(Photo)
            {
                Frame(0,4,dark);
                Frame(6,1.5f,new Color(.99f,.87f,.61f,.72f));
                return;
            }
            Frame(11,3,dark);
            Frame(18,1.6f,new Color(.44f,.29f,.16f,.73f));
            foreach(float left in new[]{r.xMin+12,r.xMax-28})
                foreach(float bottom in new[]{r.yMin+12,r.yMax-28})
                {
                    Bar(left,bottom,left+16,bottom+16,dark);
                    Bar(left+5,bottom+5,left+11,bottom+11,new Color(.87f,.69f,.43f));
                }
        }
    }

    public sealed partial class NativeBeaconPage
    {
        private Sprite leafBrush;
        private Font leafHand;
        // 篇名借用原版标题行书。逐字确认覆盖，缺一字则整条仍用正文宋体。
        private float LeafHeading(RectTransform parent,string title,float width)
        {
            var heading=(Text)Text(parent,"Chapter",new JournalBox(24,-4,width-276,68),title,42,Ink,true,TextAnchor.MiddleLeft);
            if(leafHand!=null && MortalStoryMap.NativeMapFont.Missing(leafHand,title,50).Length==0)
            {
                heading.font=leafHand;
                heading.fontSize=50;
            }
            return Math.Min(width-292,heading.preferredWidth+42);
        }
        private void MountPaper(RectTransform surface)
        {
            leafHand=Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f=>f.name=="DFXingShuSC24-W5");
            var loaded=Resources.FindObjectsOfTypeAll<Sprite>();
            Sprite Find(string key,int w,int h)
            {
                var matches=loaded.Where(s=>s!=null && s.name==key && s.texture!=null &&
                    s.rect.width==w && s.rect.height==h).ToArray();
                return matches.Select(s=>s.texture).Distinct().Count()==1?matches[0]:null;
            }
            var paper=Find("pic_paper_002",240,300);
            leafBrush=Find("icon_brush_1",304,88);
            var bg=JournalWidgets.Box(surface,"Fibre",new JournalBox(0,0,0,0));
            JournalWidgets.Stretch(bg);
            bg.gameObject.AddComponent<LeafPaper>().Bind(paper);
            Border(surface,false);
        }
        private static void Border(RectTransform parent,bool photo)
        {
            var box=JournalWidgets.Box(parent,"Mount",new JournalBox(0,0,0,0));
            JournalWidgets.Stretch(box);
            var line=box.gameObject.AddComponent<LeafBorder>();
            line.Photo=photo;
            line.raycastTarget=false;
        }
    }
}
