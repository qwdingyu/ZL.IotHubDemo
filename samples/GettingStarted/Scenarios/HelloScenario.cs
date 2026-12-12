using System.Collections.Generic;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景一：连接 → 写 → 读回。
///
/// <para>
/// 这是最短的一条完整链路，回答"这东西怎么用"。整个核心逻辑只有 5 行；
/// 用 `Protocol = "virtual"` 接进程内虚拟 PLC ⇒ **不需要仿真器、不需要真机**。
/// 客户只需写 README 的 **10 行**；本文件额外包含演示日志、连接检查和断言（CI 需要），
/// 不是要求客户照抄全部 80 多行。
/// </para>
/// <para>
/// ⚠️ 想把同一段代码指向真实设备：只改两处——
/// ① <c>Protocol</c> 换成 `siemens-s7` / `modbus-tcp` 等；
/// ② 补 <c>IP</c> / <c>Port</c> 与真实点表地址。
/// </para>
/// </summary>
public sealed class HelloScenario : IScenario
{
    public string Title => "01 Hello：连接 / 写 / 读回";

    public string Description => "最短的完整链路：连上设备、写一个值、再读回来比对。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Basics;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        // ── 1. 配置（生产环境通常从 XML/JSON 文件加载，见 04 场景）───────────
        var config = new DeviceConfig();
        config.SetParam("DeviceId", "DEMO-01");
        config.SetParam("Protocol", "virtual");     // 进程内虚拟 PLC
        config.SetParam("ReadInterval", 100);
        config.SetParam("Tags", new List<TagItem>
        {
            new()
            {
                Id = "COUNT",
                Address = "D0",
                DataTypeCode = "short",
                AccessMode = AccessMode.ReadWrite,   // 要写就必须显式声明（默认只读，fail-safe）
                Enable = true,
                ScanRate = 100,
            },
        });

        // ── 2. 打开设备（配置错误抛异常；连接失败不抛，用结果判断）───────────
        using var device = IotDevice.Open(config);

        // 🔴 关键：Open 成功 ≠ 已连接。
        //   配置错（协议拼错/点表缺失）会**抛异常**；但"连不上设备"不抛——
        //   引擎会保留实例并后台重连，同时把原因放进 LastError。
        //   ⇒ 必须显式看 IsConnected / LastError，否则用户只会看到后面那句
        //     晦涩的 "Device 为 null，无法读取"（现场真实踩过）。
        if (!device.IsConnected)
        {
            log("❌ 未连接：");
            log("   " + device.LastError);
            log(string.Empty);
            log("   提示：本场景用 Protocol=\"virtual\"（进程内虚拟 PLC）应当总是连通；");
            log("        若换成真实设备后看到这里，按场景 11 的三条排查（端点 / 协议键 / 先用 virtual 验证代码）。");
            return;
        }

        log($"已打开设备，点表 {device.Tags.Count} 个点位");

        // ── 3. 写 → 读回（这就是交付前最便宜的一次自检）──────────────────────
        var write = device.Write("COUNT", (short)12345);
        if (!write.IsSuccess)
        {
            log($"❌ 写入失败：{write.Kind} / {write.Message}");
            return;
        }

        var read = device.Read<short>("COUNT");
        if (!read.IsSuccess)
        {
            log($"❌ 读回失败：{read.Kind} / {read.Message}");
            return;
        }

        log($"写入 12345 → 读回 {read.Content}");
        log(read.Content == 12345
            ? "✅ 一致：地址 / 类型 / 端序都对"
            : $"❌ 不一致：期望 12345，实际 {read.Content} ⇒ 检查地址 / 数据类型 / 端序");
    }
}
