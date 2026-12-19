using UnityEngine;
using Xunji.Product;
namespace Xunji.ProductNative
{
    // UI-001：册页配色。取到原版大窗时用原版存读档的暗底配色（数值在 MenuSkinSpec），否则保持原来的浅底深墨色。
    // CL-002：同时按大窗/底板是否取到决定是否套底板（MenuSkinSpec.UsePlate），流程图卡片底色随之区分精灵着色与纯色矩形。
    internal sealed class BeaconPalette
    {
        internal Color Text,Highlight,Muted,Dim,InputBack,Placeholder,ChartInk,ChartFaint,ChartCard,ChartFinale,ChartIdle,ChartBand;
        internal float DisabledAlpha;internal bool Dark,Plates;
        private static Color C(float[] v,float alpha=-1)=>new Color(v[0],v[1],v[2],alpha<0?(v.Length>3?v[3]:1):alpha);
        internal static BeaconPalette For(bool frame,bool plate)
        {
            var plates=MenuSkinSpec.UsePlate(frame,plate);var card=C(MenuSkinSpec.CardTint(frame,plates));
            if(!frame)return new BeaconPalette{Text=new Color(.17f,.14f,.11f,1),Highlight=new Color(.91f,.88f,.82f,1),Muted=new Color(.43f,.40f,.35f,1),
                Dim=new Color(0,0,0,.68f),InputBack=new Color(.94f,.91f,.83f,.94f),Placeholder=new Color(.38f,.33f,.27f,1),
                ChartInk=new Color(.36f,.33f,.30f,1),ChartFaint=new Color(.66f,.64f,.61f,1),ChartCard=card,
                ChartFinale=new Color(.93f,.85f,.83f,1),ChartIdle=new Color(.82f,.81f,.78f,1),ChartBand=new Color(.80f,.76f,.68f,1),DisabledAlpha=.45f,Plates=plates};
            var text=C(MenuSkinSpec.DarkText);
            return new BeaconPalette{Dark=true,Plates=plates,Text=text,Highlight=C(MenuSkinSpec.DarkHighlight),Muted=C(MenuSkinSpec.DarkText,.6f),
                Dim=new Color(0,0,0,MenuSkinSpec.PanelBackingAlpha),InputBack=new Color(0,0,0,.45f),Placeholder=C(MenuSkinSpec.DarkText,.55f),
                ChartInk=C(MenuSkinSpec.DarkText,.85f),ChartFaint=C(MenuSkinSpec.DarkText,.4f),ChartCard=card,
                ChartFinale=new Color(.45f,.24f,.20f,.85f),ChartIdle=new Color(0,0,0,.35f),ChartBand=new Color(0,0,0,.45f),DisabledAlpha=MenuSkinSpec.DisabledTextAlpha};
        }
    }
}
