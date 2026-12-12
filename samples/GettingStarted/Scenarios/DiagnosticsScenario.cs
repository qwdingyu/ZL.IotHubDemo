using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Models;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景六：交付/运维阶段真正用得上的四件事。
///
/// <para>
/// 前五个场景回答"怎么用"；本场景回答"上线后怎么确认它真的在工作、出问题怎么取证"：
/// <list type="number">
///   <item>可判别读（失败有原因，不是静默 0）；</item>
///   <item>缓存 + 质量码（HMI/看板应该这么读，不产生 PLC IO）；</item>
///   <item>诊断快照 + 指标（交付前自检 / 故障取证）；</item>
///   <item>运行时增删设备（不重启进程加一台）。</item>
/// </list>
/// </para>
/// </summary>
public sealed class DiagnosticsScenario : IScenario
{
    public string Title => "06 诊断与运维";

    public string Description => "可判别读 / 质量码 / 诊断快照 / 运行时增删设备。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Engine;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var cfg = new DeviceConfig();
        cfg.SetParam("DeviceId", "OPS-01");
        cfg.SetParam("Protocol", "virtual");
        cfg.SetParam("ReadInterval", 100);
        cfg.SetParam("Tags", new List<TagItem>
        {
            new() { Id = "SETPOINT", Address = "D0", DataTypeCode = "short",
                    AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
        });

        using var fleet = IotFleet.Open(new[] { cfg });
        var started = await fleet.StartAsync(ct);
        // ⚠️ 必须检查启动结果：不检查的话，即使设备没起来，后面每步"看起来"也会跑完，
        //    最后无条件打印 ✅ 就是**假绿**（示例最不该有的东西）。
        var startOk = false;
        foreach (var s in started) if (s.DeviceId == "OPS-01" && s.IsSuccess) startOk = true;
        if (!startOk)
        {
            log("❌ 舰队启动失败：" + string.Join("；", System.Linq.Enumerable.Select(started, s => $"{s.DeviceId}={s.Message}")));
            return;
        }
        await fleet.WriteAsync("OPS-01", "SETPOINT", (short)42, ct);
        await Task.Delay(600, ct);
        var failures = new List<string>();

        // ── 1. 可判别读：失败带 Kind，不是静默 default ─────────────────────
        log("【1】可判别读");
        var good = await fleet.ReadAsync<short>("OPS-01", "SETPOINT", ct);
        log($"  ReadAsync(SETPOINT)  = 成功={good.IsSuccess} 值={good.Content}");
        if (!good.IsSuccess) failures.Add($"读 SETPOINT 应成功，实际 {good.Kind}: {good.Message}");

        var missing = await fleet.ReadAsync<short>("OPS-01", "NO_SUCH_TAG", ct);
        log($"  ReadAsync(不存在)     = 成功={missing.IsSuccess} 分类={missing.Kind}");
        log($"    原因：{missing.Message}");
        if (missing.IsSuccess) failures.Add("读不存在的点位竟然成功（应失败）");
        if (missing.Kind == ZL.IotAbstraction.Abstractions.DeviceFailureKind.Unspecified)
            failures.Add("读失败却未分类（Kind=Unspecified），下游无法分支");
        log("  ⇒ 失败能拿到 Kind/Message，可以直接据此分支（重试/告警/丢点），不必靠猜。");

        // ── 2. 缓存 + 质量码：HMI 的正确读法（不产生 PLC IO）───────────────
        log(string.Empty);
        log("【2】缓存值 + 质量码（展示用，不产生 PLC IO）");
        // 按 docs/840 §6.2：需要 A 层 API 时用 TryGetDevice **借**一个 IotDevice，
        //   ⚠️ 它是借用引用（生命周期归 fleet）：用完必须 Dispose（只退订 Watch，不释放设备），
        //   不得跨舰队生命周期缓存。
        if (!fleet.TryGetDevice("OPS-01", out var dev))
        {
            failures.Add("TryGetDevice(OPS-01) 失败（应能借到）");
        }
        else
        {
            try
            {
                var has = dev.TryGetCached<short>("SETPOINT",
                    out var cached, out var quality, out var stamp);
                log(has
                    ? $"  TryGetCached(SETPOINT) = 值={cached} 质量={quality} 时间={stamp:HH:mm:ss}"
                    : "  TryGetCached(SETPOINT) = 暂无缓存");
                if (!has) failures.Add("TryGetCached 未命中（已等待 600ms，采集应已有值）");

                // 诊断快照（交付前自检 / 现场取证都用它）
                var snap = dev.Diagnostics.CaptureSnapshot();
                log($"  CaptureSnapshot：{snap.Count} 项");

                // 页面上真正该用的指标：实时性能报告 + 引擎内部计数
                var report = dev.Diagnostics.GetReport();
                log($"  GetReport：{report.Metrics.Count} 类操作指标");
                foreach (var kv in report.Metrics)
                {
                    log($"    {kv.Key,-18} 次数={kv.Value.TotalCount,-5} 成功率={kv.Value.SuccessRate:P0}");
                }

                foreach (var kv in dev.Diagnostics.GetEngineMetrics())
                {
                    log($"    引擎指标 {kv.Key} = {kv.Value}");
                }

                log($"  SilentDefaultReadCount = {dev.Diagnostics.SilentDefaultReadCount}" +
                    "（仍在用 ReadOrDefault 做判断的点位次数，越少越好）");
            }
            finally
            {
                dev.Dispose();   // 只退订 Watch，不释放底层设备（docs/840 §6.2）
            }
        }

        // ── 3. 运行时增删设备：不重启进程 ──────────────────────────────────
        log(string.Empty);
        log("【3】运行时增删设备（不重启进程）");
        var newCfg = new DeviceConfig();
        newCfg.SetParam("DeviceId", "OPS-02");
        newCfg.SetParam("Protocol", "virtual");
        newCfg.SetParam("ReadInterval", 100);
        newCfg.SetParam("Tags", new List<TagItem>
        {
            new() { Id = "TEMP", Address = "D0", DataTypeCode = "short",
                    AccessMode = AccessMode.ReadOnly, Enable = true, ScanRate = 100 },
        });

        var added = await fleet.AddDeviceAsync(newCfg, ct);
        log($"  AddDeviceAsync(OPS-02) = 成功={added.IsSuccess} {added.Message}");
        if (!added.IsSuccess)
        {
            failures.Add($"AddDeviceAsync 失败：{added.Kind} / {added.Message}");
        }
        else
        {
            await Task.Delay(500, ct);
            var r = await fleet.ReadAsync<short>("OPS-02", "TEMP", ct);
            log($"  新设备读数 = {(r.IsSuccess ? r.Content.ToString() : r.Kind.ToString())}");
            if (!r.IsSuccess) failures.Add($"新设备读 TEMP 失败：{r.Kind} / {r.Message}");

            var removed = await fleet.RemoveDeviceAsync("OPS-02", ct);
            log($"  RemoveDeviceAsync(OPS-02) = 成功={removed.IsSuccess} {removed.Message}");
            if (!removed.IsSuccess) failures.Add($"RemoveDeviceAsync 失败：{removed.Message}");
        }

        log(string.Empty);
        log($"舰队剩余设备：{string.Join("、", fleet.GetDeviceIds())}");
        await fleet.StopAsync(ct);

        log(string.Empty);
        if (failures.Count == 0)
        {
            log("✅ 可判别读 / 质量码 / 诊断快照 / 运行时增删 全部走通");
        }
        else
        {
            // ⚠️ 不得"跑了就算成功"：把每条不达标显式列出，避免示例假绿。
            log($"❌ {failures.Count} 项未达标：");
            foreach (var f in failures) log("   · " + f);
        }
    }
}
