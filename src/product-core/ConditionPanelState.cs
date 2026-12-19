using System;
using System.Collections.Generic;
namespace Xunji.Product
{
    public sealed class ConditionPanelState
    {
        public readonly bool Available,Enabled;
        public readonly string Status;
        public readonly IReadOnlyList<ObservedCondition> Records;
        public ConditionPanelState(bool available,bool enabled,string status,ObservedCondition[] records)
        {
            Available=available;Enabled=available && enabled;Status=status??"条件观察尚未连接";
            if(records==null)records=Array.Empty<ObservedCondition>();
            if(records.Length>ConditionObservationBuffer.MaximumRecords || Array.Exists(records,r=>r==null))throw new ArgumentException("条件记录数量或内容无效");
            Records=Array.AsReadOnly((ObservedCondition[])records.Clone());
        }
        public static ConditionPanelState Disconnected=>new ConditionPanelState(false,false,"条件观察尚未连接；没有读取本局条件。",null);
    }
}
