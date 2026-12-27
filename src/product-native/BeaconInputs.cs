using System;
using MortalStoryMap.NativeJournal;
using UnityEngine;
using UnityEngine.UI;
namespace Xunji.ProductNative
{
    internal static class BeaconInputs
    {
        internal static InputField Create(JournalWidgets widgets,Transform parent,string name,JournalBox box,string value,string placeholder,int limit,bool numeric,Action<string> changed,BeaconPalette palette=null)
        {
            var root=JournalWidgets.Box(parent,name,box);var background=root.gameObject.AddComponent<Image>();background.color=palette?.InputBack??new Color(.94f,.91f,.83f,.94f);
            root.gameObject.AddComponent<BeaconBackTarget>();
            var field=root.gameObject.AddComponent<InputField>();field.targetGraphic=background;field.characterLimit=limit;
            field.textComponent=(Text)widgets.Label(root,"Value",new JournalBox(12,10,box.Width-24,box.Height-16),value,24);
            field.textComponent.verticalOverflow=VerticalWrapMode.Truncate;field.textComponent.horizontalOverflow=HorizontalWrapMode.Overflow;
            field.placeholder=widgets.Label(root,"Hint",new JournalBox(12,10,box.Width-24,box.Height-16),placeholder,24);
            field.placeholder.color=palette?.Placeholder??new Color(.38f,.33f,.27f);field.contentType=numeric?InputField.ContentType.IntegerNumber:InputField.ContentType.Standard;
            field.lineType=InputField.LineType.SingleLine;field.text=value;field.onValueChanged.AddListener(text=>changed?.Invoke(text));
            // Unity 有时先于册页处理 Esc。只在输入框实际取消编辑的这一帧拦下第二次返回。
            field.onEndEdit.AddListener(_=>
            {
                if(!field.wasCanceled || !field.isActiveAndEnabled)return;
                var book=field.GetComponentInParent<BeaconLifetime>();
                if(book!=null && book.isActiveAndEnabled && book.Owner!=null && !book.Owner.PopupOpen)
                    book.Owner.TakeBookInput();
            });
            return field;
        }
    }
}
