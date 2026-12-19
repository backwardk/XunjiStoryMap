using System;
namespace MortalStoryMap.NativeJournal
{
    public readonly struct JournalBox
    {
        public readonly float X,Y,Width,Height;
        public JournalBox(float x,float y,float width,float height){X=x;Y=y;Width=width;Height=height;}
        public float Right=>X+Width;public float Bottom=>Y+Height;
    }
    public sealed class JournalLayout
    {
        public float Scale {get;private set;}
        public float Width {get;private set;}
        public float Height {get;private set;}
        public JournalBox Sheet,Index,Details,Header,Location,Close,Primary,Secondary;
        public static JournalLayout ForCanvas(float width,float height)
        {
            if(float.IsNaN(width) || float.IsNaN(height) || float.IsInfinity(width) || float.IsInfinity(height) || width<640 || height<360)throw new ArgumentOutOfRangeException("原版画布尺寸不可用");
            var scale=Math.Min(width/1920f,height/1080f);
            var l=new JournalLayout{Scale=scale,Width=width/scale,Height=height/scale};
            l.Sheet=new JournalBox(64,48,l.Width-128,l.Height-96);
            l.Header=new JournalBox(110,86,640,66);
            l.Location=new JournalBox(760,98,l.Width-1140,48);
            l.Close=new JournalBox(l.Width-320,84,190,60);
            l.Index=new JournalBox(106,190,340,l.Height-330);
            l.Details=new JournalBox(502,190,l.Width-630,l.Height-330);
            l.Primary=new JournalBox(l.Width-492,l.Height-116,350,54);
            l.Secondary=new JournalBox(508,l.Height-116,510,54);
            return l;
        }
    }
}
