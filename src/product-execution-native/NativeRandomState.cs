using System;
using System.Linq;
using System.Reflection;
using Xunji.Execution;
namespace Xunji.ExecutionNative
{
    [Serializable] public sealed class FreeRandomSnapshot {public int Next,NextP;public int[] Seed;}
    internal static class NativeRandomState
    {
        private static void RequireLayout(Random random)
        {
            if(random==null || random.GetType()!=typeof(Random))throw new InvalidOperationException("Free随机源身份不同");
            var fields=typeof(Random).GetFields(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
            var expected=new[]{"inext","inextp","SeedArray"};
            if(fields.Length!=3 || expected.Any(name=>!fields.Any(f=>f.Name==name)))throw new InvalidOperationException("仅支持当前Mono随机数布局，不按种子猜测");
        }
        internal static FreeRandomSnapshot Capture(Random random)
        {
            RequireLayout(random);var seed=NativeFields.Get<int[]>(random,"SeedArray");
            if(seed==null || seed.Length!=56)throw new InvalidOperationException("Free随机状态长度不同");
            return new FreeRandomSnapshot{Next=NativeFields.Get<int>(random,"inext"),NextP=NativeFields.Get<int>(random,"inextp"),Seed=(int[])seed.Clone()};
        }
        internal static void Restore(Random random,FreeRandomSnapshot saved)
        {
            RequireLayout(random);
            if(saved==null || saved.Seed==null || saved.Seed.Length!=56 || saved.Next<0 || saved.Next>55 || saved.NextP<0 || saved.NextP>55)throw new InvalidOperationException("Free随机附件无效");
            NativeFields.Set(random,"inext",saved.Next);NativeFields.Set(random,"inextp",saved.NextP);NativeFields.Set(random,"SeedArray",(int[])saved.Seed.Clone());
            ValueGraph.RequireEqual(saved,Capture(random));
        }
    }
}
