using System.Collections.Generic;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景二：读取计划的块合并效果（离线可跑，不连设备）。
///
/// <para>
/// 回答「为什么快」：相邻点位会被合并成少数几个读取块，请求数下降一到两个数量级。
/// 这一步不需要真的连上 PLC 去读数据——点表对不对、能合并成几块，
/// 在规划阶段就能看出来（交付前最便宜的一次检查）。
/// </para>
///
/// <para>
/// ⚠️ **为什么本场景用 siemens-s7 而不是 virtual**（重要，别改错）：
/// 进程内 VirtualPlc 的内存是**按地址字符串精确匹配**的，不支持"读一段连续字节"，
/// 因此它的协议描述符声明了 <c>isSingleValue: true</c> ——
/// 引擎对单值类协议**刻意不做块合并**（否则块里第 2 个及以后的点都拿不到值，
/// 这是本仓踩过的真实事故）。
/// 拿 virtual 演示合并只会得到「300 点 = 300 块」，那是错的教学。
/// 而块合并在**规划阶段**只依赖点表地址 + 协议的地址单位/块上限，不需要连接
/// ⇒ 用 s7 协议 + 代码构造的点表即可离线演示，全程不碰网络。
/// </para>
/// </summary>
public sealed class BatchReadScenario : IScenario
{
    /// <summary>生成 300 个连续短整型点位（模拟一条产线的采集清单）。</summary>
    private const int TagCount = 300;

    public string Title => "02 批量合并：300 点 → 3 块";

    public string Description => "离线可见的「为什么快」：相邻点位合并成读取块，请求数大幅下降（不连设备）。";

    public ScenarioCategory Category => ScenarioCategory.Basics;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var tags = new List<TagItem>(TagCount);
        for (int i = 0; i < TagCount; i++)
        {
            tags.Add(new TagItem
            {
                Id = $"TAG_{i:D4}",
                // DB1 内连续排布：每个 short 占 2 字节
                Address = $"DB1.DBW{i * 2}",
                DataTypeCode = "short",
                AccessMode = AccessMode.ReadOnly,
                Enable = true,
                ScanRate = 100,
            });
        }

        var config = new DeviceConfig();
        config.SetParam("DeviceId", "BATCH-DEMO");
        // s7：块合并能力真实存在（PDU 上限 220 字节起步）
        config.SetParam("Protocol", "siemens-s7");
        config.SetParam("DeviceIp", "127.0.0.1");
        config.SetParam("Port", 31002);
        config.SetParam("Tags", tags);

        // ⚠️ 本场景**故意**用 C 层 DriverFactory，这属于 docs/840 允许的例外：
        //   我们要的是"**规划能力**"——它只在 DeviceRoot/DeviceBase 上暴露，
        //   A 层门面（IotDevice/IotFleet）刻意不暴露计划内部结构。
        //   ⇒ 这一处是"离线看规划"的诊断用途，不是业务读写入口。
        //   ⚠️ 业务代码请勿照抄：正常读写一律用 IotDevice / IotFleet（docs/840 §2.2）。
        //   DriverFactory 必须自己 Dispose，否则连接/后台任务/授权计数不会归还。
        //
        //   另外：DriverFactory.Create 是纯构造（会异步发起首连，但我们不等待），
        //   BuildPlan 是纯内存规划 ⇒ 本场景**不依赖任何网络/设备**。
        using var driver = DriverFactory.Create(config);
        driver.BuildPlan();

        var plan = driver.GetReadPlanSnapshot();

        log($"点位总数    : {tags.Count}");
        log($"合并后块数  : {plan.Count}");
        if (plan.Count > 0)
        {
            var reduction = (1 - (double)plan.Count / tags.Count) * 100;
            log($"请求数减少  : {reduction:F2}%");
            log($"⇒ 原来要 {tags.Count} 次请求，现在约 {plan.Count} 次");
            log(string.Empty);
            log("前 5 个块的覆盖范围（起始位置 / 长度 / 点数）：");
            for (int i = 0; i < plan.Count && i < 5; i++)
            {
                var b = plan[i];
                // StartByte 是**地址原生单位**；字节位置 = StartByte × AddressUnitBytes
                log($"  块 {i + 1}: {b.DataBlock}{b.StartByte}" +
                    $"  长度={b.Length} 字节  地址单位={b.AddressUnitBytes}B/单位  点位={b.TagCount}");
            }
        }

        log(string.Empty);
        // 真断言：300 个连续点位必须合并成**远少于**点位数量的块；
        //   仅打印"✅"而不比较，规划失灵时也会报成功（假绿）。
        if (plan.Count == 0)
            log("❌ 读取计划为空 —— 点表未生效或规划失败");
        else if (plan.Count >= tags.Count)
            log($"❌ 未发生合并（{tags.Count} 点 → {plan.Count} 块）—— 检查地址是否连续、协议是否为单值类");
        else
            log("✅ 这一步不需要连接设备：点表对不对、能压到几块，先在这里看。");
        log("   提示：真机连接后块数还会再变一次——S7 要连上才知道实际 PDU 大小，");
        log("        届时引擎会用协商后的块上限重新规划。");
        return Task.CompletedTask;
    }
}
