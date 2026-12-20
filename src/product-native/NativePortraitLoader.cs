using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Xunji.ProductNative
{
    // STAGE2 墨卷总览（2026-11-16，未上机）：按原版 Addressables 地址异步加载人物立绘。
    // 挂在总览根物件上：每帧轮询未完成的加载；物件销毁时释放全部句柄（不留内存）。
    // 用反射调用 Addressables，不给共用代码加程序集引用；取不到 Addressables 或加载失败就回调 null，调用方显示名字印章。
    internal sealed class NativePortraitLoader:MonoBehaviour
    {
        internal const string Prefix="Assets/__Project/Images/Characters/";
        private sealed class Pending{internal object Handle;internal Type Type;internal readonly List<Action<Texture2D>> Waiters=new List<Action<Texture2D>>();internal Texture2D Result;internal bool Done;internal float Started;}
        private readonly Dictionary<string,Pending> loads=new Dictionary<string,Pending>(StringComparer.Ordinal);
        // 仅轮询尚未完成的请求。回调可以追加请求，留到下一帧处理。
        private readonly List<KeyValuePair<string,Pending>> polling=new List<KeyValuePair<string,Pending>>();
        private static Type addressables;private static System.Reflection.MethodInfo load,release;private static bool resolved;
        internal int Requested,Loaded,Failed;internal float SlowestMs;
        // 重开时可能先恢复详情，随后才显示册页。只有舞台第一次可用时才能启动协程。
        internal System.Collections.IEnumerator Opening;
        private void Start()
        {
            var opening=Opening;
            Opening=null;
            if(opening!=null)StartCoroutine(opening);
        }
        private static bool Resolve()
        {
            if(resolved)return load!=null && release!=null;resolved=true;
            try
            {
                addressables=Type.GetType("UnityEngine.AddressableAssets.Addressables, Unity.Addressables",false);if(addressables==null)return false;
                load=addressables.GetMethods().First(m=>m.Name=="LoadAssetAsync" && m.IsGenericMethodDefinition && m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType==typeof(object)).MakeGenericMethod(typeof(Texture2D));
                release=addressables.GetMethods().FirstOrDefault(m=>m.Name=="Release" && m.IsGenericMethodDefinition && m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType.IsGenericType && m.GetParameters()[0].ParameterType.Name.StartsWith("AsyncOperationHandle"))?.MakeGenericMethod(typeof(Texture2D));
                return release!=null;
            }
            catch(Exception error){Debug.Log("XUNJI_PORTRAIT Addressables 不可用 "+error.GetBaseException().Message);load=null;return false;}
        }
        // folder 如 "Girl6_小蘭"；加载 normal.png。完成或失败都在主线程回调一次。
        private static void Deliver(Action<Texture2D> done,Texture2D result)
        {
            try{done?.Invoke(result);}
            catch(Exception error){Debug.Log("XUNJI_PORTRAIT 回调失败 "+error.Message);}
        }
        internal void Request(string folder,Action<Texture2D> done)
        {
            if(string.IsNullOrEmpty(folder)){Deliver(done,null);return;}
            if(loads.TryGetValue(folder,out var known)){if(known.Done)Deliver(done,known.Result);else known.Waiters.Add(done);return;}
            var pending=new Pending{Started=Time.realtimeSinceStartup};pending.Waiters.Add(done);loads[folder]=pending;Requested++;
            if(!Resolve()){Finish(folder,pending,null);return;}
            try
            {
                pending.Handle=load.Invoke(null,new object[]{folder});
                pending.Type=pending.Handle.GetType();
                polling.Add(new KeyValuePair<string,Pending>(folder,pending));
            }
            catch(Exception error){Debug.Log("XUNJI_PORTRAIT 加载失败 "+folder+" "+error.GetBaseException().Message);Finish(folder,pending,null);}
        }
        private void Update()
        {
            for(int i=polling.Count-1;i>=0;--i)
            {
                var pair=polling[i];
                var p=pair.Value;
                try
                {
                    if(!(bool)p.Type.GetProperty("IsDone").GetValue(p.Handle))
                    {
                        if(Time.realtimeSinceStartup-p.Started<=15f)continue;
                        Debug.Log("XUNJI_PORTRAIT 超过15秒 "+pair.Key);
                        Finish(pair.Key,p,null);
                    }
                    else Finish(pair.Key,p,p.Type.GetProperty("Result").GetValue(p.Handle) as Texture2D);
                }
                catch(Exception error){Debug.Log("XUNJI_PORTRAIT 处理失败 "+pair.Key+" "+error.GetBaseException().Message);Finish(pair.Key,p,null);}
                polling.RemoveAt(i);
            }
        }
        private void Finish(string folder,Pending p,Texture2D texture)
        {
            p.Done=true;p.Result=texture;var ms=(Time.realtimeSinceStartup-p.Started)*1000f;
            if(texture!=null){Loaded++;SlowestMs=Math.Max(SlowestMs,ms);}else Failed++;
            Debug.Log("XUNJI_PORTRAIT "+(texture!=null?"完成":"失败")+" "+folder+" ms="+ms.ToString("0")+(texture!=null?" tex="+texture.width+"x"+texture.height+" "+texture.format:""));
            foreach(var w in p.Waiters.ToArray())Deliver(w,texture);
            p.Waiters.Clear();
        }
        private void OnDestroy()
        {
            int released=0;
            foreach(var p in loads.Values)
            {
                p.Waiters.Clear();
                if(p.Handle==null || release==null)continue;
                try{release.Invoke(null,new[]{p.Handle});released++;}catch(Exception error){Debug.Log("XUNJI_PORTRAIT 释放失败 "+error.GetBaseException().Message);}
            }
            Debug.Log("XUNJI_PORTRAIT 总览关闭 请求="+Requested+" 完成="+Loaded+" 失败="+Failed+" 最慢ms="+SlowestMs.ToString("0")+" 释放="+released);
            polling.Clear();
            loads.Clear();
        }
    }
}
