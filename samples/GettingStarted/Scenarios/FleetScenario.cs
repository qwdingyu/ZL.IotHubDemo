using System;
using System.Collections.Generic;
using System.IO;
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
    public string Title => "05 多设备舰队：故障隔离";

    public string Description => "4 台设备统一启动，其中 1 台故意失败；观察健康表定位 + 其余照常读写。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Engine;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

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
        var fleetOk = ok >= 3 && bad >= 1;
        log(fleetOk
            ? "✅ 3 台正常 + 1 台故障，故障未扩散 —— 这就是舰队级隔离"
            : $"❌ 预期 3 台成功 / 1 台失败，实际 成功={ok} 失败={bad}");

        // ── 5. 文件舰队：IotFleet.Open(path) + 相对 TagFilePath + LogCallback ──
        log(string.Empty);
        log("【5】文件舰队（临时 JSON：相对点表路径 + 日志回调）");
        var fileFleetOk = await RunFileFleetAsync(log, ct);

        log(string.Empty);
        log(fleetOk && fileFleetOk
            ? "✅ 舰队场景全部通过（内存舰队隔离 + 文件舰队/相对点表/日志回调）"
            : "❌ 舰队场景未全部通过（见上面失败项）");
    }

    private static async Task<bool> RunFileFleetAsync(Action<string> log, CancellationToken ct)
    {
        var dir = Path.Combine(Path.GetTempPath(), "zl-fleet-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var previousLog = IotFleet.LogCallback;
        var logCount = 0;

        try
        {
            var tagsPath = Path.Combine(dir, "tags.json");
            var devicesPath = Path.Combine(dir, "devices.json");
            File.WriteAllText(tagsPath,
                "[{\"Id\":\"TEMP\",\"Address\":\"D0\",\"DataTypeCode\":\"short\",\"TagType\":\"M\"}]");
            File.WriteAllText(devicesPath,
                "{\"fleet\":[{\"DeviceId\":\"FILE-01\",\"Protocol\":\"virtual\",\"ReadInterval\":100," +
                "\"TagFilePath\":\"tags.json\"}]}");

            IotFleet.LogCallback = _ => { Interlocked.Increment(ref logCount); };
            using var fleet = IotFleet.Open(devicesPath);
            var started = await fleet.StartAsync(ct);
            var startOk = started.Count == 1 && started[0].IsSuccess;
            var read = await fleet.ReadAsync<short>("FILE-01", "TEMP", ct);
            var readOk = read.IsSuccess;
            await fleet.StopAsync(ct);
            var logs = Volatile.Read(ref logCount);

            log($"  启动成功={startOk} 读取成功={readOk} 日志回调={logs} 次");
            if (!startOk)
                log("❌ 文件舰队启动失败：" + (started.Count > 0 ? started[0].Message : "无结果"));
            else if (!readOk)
                log("❌ 文件舰队读取失败（检查相对 TagFilePath）：" + read.Message);
            else if (logs == 0)
                log("❌ IotFleet.LogCallback 未触发");
            else
                log("✅ IotFleet.Open(path) + 相对 TagFilePath + LogCallback 全部通过");

            return startOk && readOk && logs > 0;
        }
        catch (Exception ex)
        {
            log("❌ 文件舰队异常：" + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
        finally
        {
            IotFleet.LogCallback = previousLog;
            try { Directory.Delete(dir, recursive: true); } catch { /* 临时目录清理失败不影响结果 */ }
        }
    }
}
