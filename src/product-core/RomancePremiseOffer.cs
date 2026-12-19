using System;
using System.Collections.Generic;
namespace Xunji.Product
{
    // 展示回执不是写入许可；执行端还要核对自身保存的实例、世界和代次。
    public sealed class RomancePremiseOffer
    {
        public readonly Guid Token;
        public readonly string BranchId,EventId,BeforeName,AfterName,Issue;
        public string FieldLabel {get;private set;}="心上人";
        public readonly int BeforeValue,AfterValue;
        public int? AffinityBefore {get;private set;}
        public bool Available=>Token!=Guid.Empty;
        public bool ChangesWorld=>Available && (BeforeValue!=AfterValue || AffinityBefore<20);
        private RomancePremiseOffer(Guid token,string branch,string entry,int before,int after,string beforeName,string afterName,string issue)
        {Token=token;BranchId=branch;EventId=entry;BeforeValue=before;AfterValue=after;BeforeName=beforeName;AfterName=afterName;Issue=issue;}
        public static RomancePremiseOffer Unavailable(string reason)=>new RomancePremiseOffer(Guid.Empty,null,null,0,0,null,null,reason??"该节点前情尚未核定");
        public static RomancePremiseOffer Create(Guid token,string branch,string entry,int before,int after,string beforeName,string afterName,string fieldLabel="心上人",int? affinityBefore=null)
        {
            if(token==Guid.Empty || string.IsNullOrEmpty(branch) || string.IsNullOrEmpty(entry) || string.IsNullOrWhiteSpace(beforeName) || string.IsNullOrWhiteSpace(afterName))
                throw new ArgumentException("感情前情预览不完整");
            if(affinityBefore.HasValue && (branch!="xiang-lantern-company" || entry!="woyungang-lantern" || after!=1 || affinityBefore.Value<0))
                throw new ArgumentException("好感预览与分支不同");
            return new RomancePremiseOffer(token,branch,entry,before,after,BeaconCatalog.Text(beforeName,80),BeaconCatalog.Text(afterName,80),null){FieldLabel=BeaconCatalog.Text(fieldLabel,24),AffinityBefore=affinityBefore};
        }
        public string ChangeText
        {
            get
            {
                if(!Available)return Issue;
                var lines=new List<string>();
                if(BeforeValue!=AfterValue)lines.Add(FieldLabel+"："+BeforeName+" → "+AfterName);
                if(AffinityBefore.HasValue && AffinityBefore.Value<20)lines.Add("龙湘好感："+AffinityBefore.Value+" → 20");
                return lines.Count==0?"前情不变":string.Join("\n",lines);
            }
        }
    }
    public interface IRomancePremiseExecution
    {
        RomancePremiseOffer PreviewRomancePremise(string branchId,string eventId);
        void ArmRomancePremise(RomancePremiseOffer preview);
    }
    public interface IRomanceBranchExecution
    {
        MenuExecutionState InspectRomanceBranch(string branchId,string eventId,string scene,bool preserving);
        void ArmRomanceBranch(string branchId,string eventId,RomancePremiseOffer adjustment);
    }
}
