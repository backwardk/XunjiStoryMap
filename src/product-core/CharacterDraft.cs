using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
namespace Xunji.Product
{
    public enum EntryMode { CurrentWorld,NewRole }
    public sealed class CharacterField
    {
        public readonly string Key,Label,Group;
        internal CharacterField(string key,string label,string group){Key=key;Label=label;Group=group;}
    }
    // 只收集可取消的输入；不读取当前人物，也不调用原版角色初始化。
    public sealed class CharacterDraft
    {
        public static readonly IReadOnlyList<CharacterField> Fields=Array.AsReadOnly(new[]{
            new CharacterField("life","体力","体魄与学识"),new CharacterField("stamina","内力","体魄与学识"),
            new CharacterField("dexterity","轻功","体魄与学识"),new CharacterField("charisma","魅力","体魄与学识"),
            new CharacterField("literacy","学问","体魄与学识"),new CharacterField("mental","心相","性情与处世"),
            new CharacterField("disposition","性情","性情与处世"),new CharacterField("behaviour","处世","性情与处世"),
            new CharacterField("training","修养","性情与处世"),new CharacterField("karma","道德","性情与处世"),
            new CharacterField("talking","嘴力","技艺与学派"),new CharacterField("weapon","锻造","技艺与学派"),
            new CharacterField("poison","炼丹","技艺与学派"),new CharacterField("cook","烹饪","技艺与学派"),
            new CharacterField("internal","阴阳","技艺与学派"),new CharacterField("confucianism","儒学","技艺与学派"),
            new CharacterField("taoism","道学","技艺与学派"),new CharacterField("buddhism","释学","技艺与学派"),
            new CharacterField("money","银两","资源"),new CharacterField("fate","命运","资源")});
        private readonly Dictionary<string,string> values=new Dictionary<string,string>(StringComparer.Ordinal);
        public EntryMode Mode {get;private set;}
        public bool HardMode {get;private set;}
        public bool Closed {get;private set;}
        public string InvalidKey {get;private set;}="";
        public bool CanExecute=>false;
        public readonly bool ModeLocked;
        internal CharacterDraft(EntryMode mode,bool modeLocked=false){SetMode(mode);ModeLocked=modeLocked;}
        public void SetMode(EntryMode mode)
        {if(Closed || ModeLocked)return;if(!Enum.IsDefined(typeof(EntryMode),mode))throw new ArgumentException("人物入口模式无效");Mode=mode;}
        public void SetHardMode(bool hard){if(!Closed && Mode==EntryMode.NewRole)HardMode=hard;}
        public string Get(string key)=>values.TryGetValue(key,out var value)?value:"";
        public bool Set(string key,string value)
        {
            if(Closed || Mode!=EntryMode.NewRole || !Fields.Any(f=>f.Key==key))return false;
            if(value==null || value.Length>32)return false;values[key]=value;return true;
        }
        public IReadOnlyDictionary<string,int> Review(out string error)
        {
            error="";InvalidKey="";var result=new Dictionary<string,int>();
            if(Closed){error="本次配置已关闭，请重新打开。";return null;}
            if(Mode==EntryMode.NewRole)foreach(var field in Fields)
            {
                var text=Get(field.Key).Trim();if(text.Length==0)continue;
                if(text.Any(c=>c<'0'||c>'9') || !int.TryParse(text,out var number) || number>9999)
                {InvalidKey=field.Key;error=field.Label+"请输入0至9999的整数，或留空沿用原版初值。";return null;}
                result[field.Key]=number;
            }
            return new ReadOnlyDictionary<string,int>(result);
        }
        internal void Close(){Closed=true;values.Clear();HardMode=false;InvalidKey="";}
    }
}
