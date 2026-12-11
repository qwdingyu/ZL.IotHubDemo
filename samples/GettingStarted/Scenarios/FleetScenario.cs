using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景五：多台设备统一管控 —— 一台坏了不拖垮其余。
///
/// <para>
/// 工业现场不是"一台 PLC"：几十上百台怎么统一启动、怎么一眼看出哪台有问题、
/// 某台连不上时其余是否照常。本场景用 <c>IotFleet</c> 演示这三件事，
/// 其中**故意有一台连不上**，用来证明"故障不扩散"。
/// </para>
/// <para>
/// 用 <c>Protocol = "virtual"</c> 建 3 台可用设备 + 1 台故意配错协议的设备；
/// 不需要仿真器，也不需要真机。
/// </para>
/// </summary>
public sealed class FleetScenario : IScenario
{
    public string Title => "05 多设备舰队：一台坏不拖垮其余";

    public string Description => "4 台设备统一启动，其中 1 台故意失败；观察健康表定位 + 其余照常读写。零外部依赖。";

    public bool RequiresRealDevice => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var configs = new List<DeviceConfig>();
        for (int i = 1; i <= 4; i++)
        {
            var cfg = new DeviceConfig();
            cfg.SetParam("DeviceId", $"PLC-{i:D2}");
            cfg.SetParam("ReadInterval", 100);
            cfg.SetParam("Protocol", "virtual");
            // 第 4 台：协议合法但**指向不存在的虚拟点表地址规则**——
            //   用 s7 + 无人监听的端口来制造"连接失败"，这是运行期失败（不是配置错）。
            //
            // ⚠️ 这里刻意**不用** "no-such-protocol"：不存在的协议在 IotFleet.Open 的
            //   **构造期**就抛 InvalidOperationException（配置错误就该立刻失败，不该混进"舰队运行结果"）。
            //   本场景要演示的是"某台设备连不上，其余照常"，属于**运行期**故障 ⇒ 必须用合法协议。
            if (i == 4)
            {
                cfg.SetParam("Protocol", "siemens-s7");
                cfg.SetParam("DeviceIp", "127.0.0.1");
                // 1 号端口不会有人监听 ⇒ 连接失败（本机 127.0.0.1:1 必定拒绝）
                cfg.SetParam("Port", 1);
            }
            cfg.SetParam("Tags", new List<TagItem>
            {
                new() { Id = "TEMP", Address = i == 4 ? "DB1.DBW0" : "D0", DataTypeCode = "short",
                        AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
            });
            configs.Add(cfg);
        }

        using var fleet = IotFleet.Open(configs);
        log($"舰队规模：{fleet.Count} 台（第 4 台故意指向没人监听的端口，用于演示健康可见）");
        log(string.Empty);

        // ── 1. 统一启动：逐台返回结果，不因一台失败而抛 ─────────────────────
        log("【1】统一启动");
        var started = await fleet.StartAsync(ct);
        foreach (var r in started)
        {
            log($"  {(r.IsSuccess ? "✅" : "🔴")} {r.DeviceId,-8} {r.Message}");
        }

        // ── 2. 健康表：一眼看出哪台有问题 ───────────────────────────────────
        log(string.Empty);
        log("【2】舰队健康表");
        foreach (var h in fleet.Health)
        {
            log($"  {h.DeviceId,-8} {(h.IsHealthy ? "✅" : "🔴")}  {h.StatusText}");
        }

        // ── 3. 坏的那台读不到，但**不影响**其他 ─────────────────────────────
        await Task.Delay(600, ct);
        log(string.Empty);
        log("【3】逐台读同一个点位");
        int ok = 0, bad = 0;
        foreach (var id in fleet.GetDeviceIds())
        {
            var r = await fleet.ReadAsync<short>(id, "TEMP", ct);
            if (r.IsSuccess) ok++; else bad++;
            log(r.IsSuccess
                ? $"  ✅ {id,-8} TEMP={r.Content}"
                : $"  🔴 {id,-8} 读不到：{r.Kind}");
        }

        // ── 4. 统一停止：坏的那台也要干净收尾 ───────────────────────────────
        log(string.Empty);
        log("【4】统一停止");
        var stopped = await fleet.StopAsync(ct);
        log($"  停止结果：成功 {stopped.Count(s => s.IsSuccess)}/{stopped.Count}");

        log(string.Empty);
        log(ok >= 3 && bad >= 1
            ? "✅ 3 台正常 + 1 台故障，故障未扩散 —— 这就是舰队级隔离"
            : $"⚠️ 预期 3 台成功 / 1 台失败，实际 成功={ok} 失败={bad}，请把上面输出一起反馈");
    }
}
