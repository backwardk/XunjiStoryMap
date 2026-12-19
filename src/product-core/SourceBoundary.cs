using System;
namespace Xunji.Product
{
    public enum SourceBoundaryKind { Unknown,FreeStable,DialogueWriting,DialogueWait,ChoiceWait,Busy }
    // 观察回执不携带进入/恢复许可；只有核定的续接合同才能赋予执行能力。
    public sealed class SourceCursor
    {
        public readonly int SceneHandle,LuaOwnerId;public readonly long Generation;
        public readonly string Script,TextKey;
        internal SourceCursor(int scene,int owner,long generation,string script,string text)
        {SceneHandle=scene;LuaOwnerId=owner;Generation=generation;Script=script;TextKey=text;}
        public bool Same(SourceCursor other)=>other!=null && SceneHandle==other.SceneHandle && LuaOwnerId==other.LuaOwnerId && Generation==other.Generation && Script==other.Script && TextKey==other.TextKey;
    }
    public sealed class SourceObservationBuffer
    {
        private int scene,owner;private long generation;private string script;
        public SourceCursor Current {get;private set;}
        public SourceCursor Start {get;private set;}
        public void Begin(int sceneHandle,int luaOwnerId,string currentScript)
        {
            generation++;Current=Start=null;scene=sceneHandle;owner=luaOwnerId;script=currentScript;
            if(sceneHandle==0 || luaOwnerId==0 || string.IsNullOrEmpty(currentScript)){scene=owner=0;script=null;}
            else Start=new SourceCursor(scene,owner,generation,script,null);
        }
        public bool Text(int sceneHandle,int luaOwnerId,string currentScript,string key)
        {
            if(scene==0 || sceneHandle!=scene || luaOwnerId!=owner || currentScript!=script || string.IsNullOrEmpty(key))return false;
            Current=new SourceCursor(scene,owner,generation,script,key);return true;
        }
    }
    public sealed class SourceBoundarySnapshot
    {
        public readonly SourceBoundaryKind Kind;public readonly SourceCursor Cursor;
        public readonly int ChoiceOwnerId,OptionCount;public readonly string OptionSignature;
        public bool ExactRestoreAccepted=>false;
        // 原版ProcessTokens在等待输入时仍保持IsWriting=true；等待标志必须优先。
        public static SourceBoundaryKind WriterKind(bool writing,bool waiting)=>waiting?SourceBoundaryKind.DialogueWait:writing?SourceBoundaryKind.DialogueWriting:SourceBoundaryKind.Busy;
        public SourceBoundarySnapshot(SourceBoundaryKind kind,SourceCursor cursor=null,int choiceOwnerId=0,int optionCount=0,string optionSignature=null)
        {
            if((kind==SourceBoundaryKind.DialogueWriting || kind==SourceBoundaryKind.DialogueWait || kind==SourceBoundaryKind.ChoiceWait) && cursor==null)
                throw new ArgumentException("剧情等待缺少本场脚本观察回执");
            if(kind==SourceBoundaryKind.ChoiceWait && (choiceOwnerId==0 || optionCount<1 || string.IsNullOrEmpty(optionSignature)))
                throw new ArgumentException("未回答选择缺少原面板与选项身份");
            Kind=kind;Cursor=cursor;ChoiceOwnerId=choiceOwnerId;OptionCount=optionCount;OptionSignature=optionSignature;
        }
        public bool SameWaitingPoint(SourceBoundarySnapshot other)=>other!=null &&
            (Kind==SourceBoundaryKind.DialogueWait || Kind==SourceBoundaryKind.ChoiceWait) && Kind==other.Kind &&
            Cursor.Same(other.Cursor) && ChoiceOwnerId==other.ChoiceOwnerId && OptionCount==other.OptionCount && OptionSignature==other.OptionSignature;
        public string Explanation=>Kind==SourceBoundaryKind.DialogueWait?"这句话还停在这里，这会儿只能翻看；先关册页继续原剧情。":
            Kind==SourceBoundaryKind.ChoiceWait?"这道选择还没回答，这会儿只能翻看；关册页后仍由你来选。":
            Kind==SourceBoundaryKind.DialogueWriting?"这句话还没说完。这会儿只能翻看，不能从这里动身。":
            Kind==SourceBoundaryKind.Busy?"原剧情还有事情没办完。这会儿只能翻看，不能从这里动身。":
            "眼下的剧情等待还没核对清楚。这会儿只能翻看，先关册页继续原剧情。";
    }
}
