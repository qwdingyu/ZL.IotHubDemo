using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Orchestration;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景九：数组 / 连续区域读写（真实执行类型化数组与分片区域往返）。
///
/// <para>
/// 现场典型用法：一条产线 20 个工位的读数、一台仪表的 8 通道温度、
/// 一个配方块的 32 个参数。逐个点读会变成 20/8/32 次请求；
/// 地址语义的数组/区域 API 可以一次取回整段。
/// </para>
/// <para>
/// ⚠️ 两个容易混淆的概念：
/// <list type="bullet">
///   <item><c>TagItem.Length</c> 是**字节数**（8 个 short = 16 字节），不是元素个数；</item>
///   <item>数组读写走<b>地址语义</b>（<c>Raw.WriteAsync(addr, short[])</c> / <c>ReadArray&lt;T&gt;</c>），
///     点表的 Length 不会把缓存值自动变成 <c>short[]</c>。</item>
/// </list>
/// 本场景用进程内 VirtualPlc：它在**同一地址字符串**上支持类型化数组与区域分片往返，
/// 不需要外部仿真器；真实 S7/Modbus 上由驱动按协议限制自行分片。
/// </para>
/// </summary>
public sealed class ArrayScenario : IScenario
{
    public string Title => "09 数组与区域读写";

    public string Description => "真实执行 short[] 类型化写/读与 4 字节分片区域往返；Length 是字节数。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Engine;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        const int count = 8;
        const int byteLength = count * sizeof(short);   // 8 个 short = 16 字节

        var config = new DeviceConfig();
        config.SetParam("DeviceId", "ARRAY-DEMO");
        config.SetParam("Protocol", "virtual");
        config.SetParam("ReadInterval", 100);
        config.SetParam("Tags", new List<TagItem>
        {
            // Length 是字节数；这个点用于描述地址/类型/长度，真正的数组 API 按地址读写
            new() { Id = "ARR", Address = "D0", DataTypeCode = "short", Length = byteLength,
                    AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
        });

        using var device = IotDevice.Open(config);
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return;
        }

        var values = Enumerable.Range(100, count).Select(i => (short)i).ToArray();

        // ── 1. 类型化数组：一次写一段、一次读回整段 ─────────────────────────
        log(string.Empty);
        log($"[1] 类型化数组 short[{count}]（Length={byteLength} 字节）");
        var write = await device.Raw.WriteAsync("D0", values).ConfigureAwait(false);
        if (!write.IsSuccess)
        {
            log($"❌ 数组写失败：{write.Kind} / {write.Message}");
            return;
        }

        var read = device.Raw.ReadArray<short>("D0", count);
        var arrayOk = read.IsSuccess && read.Content.SequenceEqual(values);
        log(arrayOk
            ? $"✅ 类型化数组写/读回一致：{string.Join(", ", read.Content)}"
            : $"❌ 类型化数组读回不一致：{(read.IsSuccess ? string.Join(", ", read.Content) : read.Message)}");

        // ── 2. 区域 API：A 层直接可用，分片对调用方透明 ──────────────────────
        log(string.Empty);
        log("[2] 区域写/读回（maxChunkBytes=4，验证分片拼接）");
        var payload = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        var regionWrite = device.WriteRegion("D0", payload, maxChunkBytes: 4);
        if (!regionWrite.IsSuccess)
        {
            log($"❌ 区域写失败：{regionWrite.Kind} / {regionWrite.Message}");
            return;
        }

        var regionRead = device.ReadRegion("D0", payload.Length, maxChunkBytes: 4);
        var regionOk = regionRead.IsSuccess && regionRead.Content.SequenceEqual(payload);
        log(regionOk
            ? $"✅ 区域写/读回一致：{string.Join(", ", regionRead.Content)}"
            : $"❌ 区域读回不一致：{(regionRead.IsSuccess ? string.Join(", ", regionRead.Content) : regionRead.Message)}");

        log(string.Empty);
        log("要点：");
        log($"  · TagItem.Length 是**字节数**：{count} 个 short 要填 {byteLength}，不是 {count}；");
        log("  · 类型化数组：Raw.WriteAsync(addr, short[]) / ReadArray<short>(addr, count)；");
        log("  · 区域块：IotDevice.WriteRegion / ReadRegion，内部分片，调用方不用算 65535/125 等上限；");
        log("  · ReadArray<T> / WriteArray<T> 的约束是 where T : struct（不是 unmanaged）；");
        log("  · VirtualPlc 按地址字符串精确匹配；本场景始终读写**同一地址**，不依赖跨地址连续内存。");

        if (!arrayOk || !regionOk)
            log($"❌ 数组或区域往返不一致（arrayOk={arrayOk}, regionOk={regionOk}）");
        else
            log("✅ 8 个元素全部一致；10 字节区域分片往返也全部一致");
    }
}
