using System.Collections.Generic;

namespace Xunji.Product
{
    public interface ITitleSaveLibrary
    {
        bool IsEmpty { get; }
    }

    public interface INewCharacterEntry
    {
        string AvailableSlot(string eventId,out string reason);
        string SettingsIssue(IReadOnlyDictionary<string,int> values,out string field);
        void Begin(string eventId,string slot,bool hard,IReadOnlyDictionary<string,int> values);
    }
}
