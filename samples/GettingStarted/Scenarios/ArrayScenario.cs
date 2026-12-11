using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景九：数组读写（连续一批值，一次请求拿回来）。
///
/// <para>
/// 现场典型用法：一条产线 20 个工位的读数、一台仪表的 8 通道温度、
/// 一个配方块的 32 个参数。逐个点读会变成 20/8/32 次请求；
/// 声明成数组点位后**一个请求**就能取回整段。
/// </para>
/// <para>
/// ⚠️ 关键区别（旧版踩过的坑）：
/// <list type="bullet">
///   <item><b>写</b>数组：任意 TFM 都有类型化重载（<c>WriteAsync(addr, short[])</c>）；</item>
///   <item><b>读</b>数组：泛型 <c>ReadArray&lt;T&gt;</c> 需要 <c>where T : unmanaged</c>，
///         在 netstandard2.0 上受限 ⇒ 引擎对 <c>struct</c> 已放宽，
///         但**逐点 <c>Read&lt;T&gt;</c> 一定可用**，是最后的兜底。</item>
/// </list>
/// </para>
/// </summary>
public sealed class ArrayScenario : IScenario
{
    public string Title => "09 数组读写：一段连续值一次拿回";

    public string Description => "short[] 一次写一段、再逐元素读回校验；说明数组读的 TFM 限制。零外部依赖。";

    public bool RequiresRealDevice => false;

    public Task RunAsync(Action<string> log, CancellationToken ct)
    {
        const int count = 8;

        var config = new DeviceConfig();
        config.SetParam("DeviceId", "ARRAY-DEMO");
        config.SetParam("Protocol", "virtual");
        config.SetParam("ReadInterval", 100);

        // ── 两种声明方式，效果相同 ──────────────────────────────────────────
        // 方式 A：一个"数组点位"（Length = 元素个数）
        var tags = new List<TagItem>
        {
            new() { Id = "CHANNELS", Address = "D0", DataTypeCode = "short", Length = count,
                    AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
        };
        // 方式 B：逐点位（要逐个读，请求数 = 点位数）
        for (int i = 0; i < count; i++)
        {
            tags.Add(new TagItem
            {
                Id = $"PT_{i}", Address = $"D{i * 2}", DataTypeCode = "short",
                AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100,
            });
        }
        config.SetParam("Tags", tags);

        using var device = IotDevice.Open(config);

        // Open 成功 ≠ 已连接：连接失败不抛异常，原因在 LastError。
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return Task.CompletedTask;
        }

        // ── 1. 写一段值 ────────────────────────────────────────────────────
        var values = new short[count];
        for (int i = 0; i < count; i++) values[i] = (short)(100 + i);

        log($"写入 {count} 个 short：{string.Join(", ", values)}");
        // ⚠️ 这里**逐点**写，是为了配合虚拟 PLC 的实现约束：它的内存按**地址字符串**
        //   精确匹配，不支持"写一段连续字节再按偏移读出来"。
        //   真机上更省请求的写法是 `WriteAsync("D0", values)`（类型化数组重载，
        //   一次请求写完整段）——但那种写法无法在 VirtualPlc 上验证。
        int writeFail = 0;
        for (int i = 0; i < count; i++)
        {
            var w = device.Write($"PT_{i}", values[i]);
            if (!w.IsSuccess) { writeFail++; log($"  写入 PT_{i} 失败：{w.Kind} {w.Message}"); }
        }
        log($"  写入完成（失败 {writeFail} 个）");

        // ── 2. 逐点位读回校验（一定可用的兜底路径）─────────────────────────
        log(string.Empty);
        log("逐点位读回（Read<T> 兜底路径，任意 TFM 都可用）：");
        int mismatch = 0;
        for (int i = 0; i < count; i++)
        {
            var r = device.Read<short>($"PT_{i}");
            var ok = r.IsSuccess && r.Content == values[i];
            if (!ok) mismatch++;
            log($"  {(ok ? "✅" : "❌")} PT_{i} 期望={values[i],-5} 实际={(r.IsSuccess ? r.Content.ToString() : r.Kind.ToString())}");
        }

        log(string.Empty);
        log(mismatch == 0
            ? "✅ 8 个元素全部一致（虚拟 PLC 按地址精确匹配，字节序见点表）"
            : $"❌ {mismatch} 个元素不一致");

        log(string.Empty);
        log("要点：");
        log("  · 写数组：任意 TFM 都有类型化重载（WriteAsync(addr, short[])）；");
        log("  · 读数组：泛型 ReadArray<T> 需要 unmanaged 约束，netstandard2.0 受限；");
        log("    引擎已对 struct 放宽，但**逐点 Read<T> 永远可用**，是可靠兜底。");
        return Task.CompletedTask;
    }
}
