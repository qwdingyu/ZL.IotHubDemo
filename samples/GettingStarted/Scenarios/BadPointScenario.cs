using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Models;
using ZL.IotEngine.Orchestration;
using ZL.IotHub.Testing;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景三：坏点隔离 —— 一个点位报错，不拖垮整块采集。
///
/// <para>
/// 工业现场的真实痛点：几百个点位里有一个地址配错（或设备侧不存在），
/// 如果采集按块进行，**整块都会失败** ⇒ 好点也一起丢。
/// 引擎的做法是：块连续失败若干次后拆成逐点探测，定位到具体坏点后把它隔离，
/// 其余点位恢复正常采集。
/// </para>
/// <para>
/// ⚠️ 本场景用 <c>VirtualPlc</c> 的**确定性故障注入**来复现：
/// 对虚拟设备的指定地址注入"读失败"，因此**不需要真机**也能稳定看到隔离链路。
/// （这解决了旧示例的一个老问题：拿仿真器演示隔离时，
///   仿真器对越界地址也照常返回数据 ⇒ 永远看不到隔离，示例只能写一段"这是预期的"。）
/// </para>
/// </summary>
public sealed class BadPointScenario : IScenario
{
    public string Title => "03 坏点隔离：好点照常";

    public string Description => "注入一个必定读失败的地址，观察引擎把它隔离后其余点位继续正常采集。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Basics;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var config = new DeviceConfig();
        config.SetParam("DeviceId", "BADPOINT-DEMO");
        config.SetParam("Protocol", "virtual");
        config.SetParam("ReadInterval", 100);
        config.SetParam("Tags", new List<TagItem>
        {
            new() { Id = "GOOD_1", Address = "D0",  DataTypeCode = "short", AccessMode = AccessMode.ReadOnly, Enable = true, ScanRate = 100 },
            new() { Id = "BAD_1",  Address = "D2",  DataTypeCode = "short", AccessMode = AccessMode.ReadOnly, Enable = true, ScanRate = 100 },
            new() { Id = "GOOD_2", Address = "D4",  DataTypeCode = "short", AccessMode = AccessMode.ReadOnly, Enable = true, ScanRate = 100 },
        });

        using var device = IotDevice.Open(config);

        // Open 成功 ≠ 已连接：连接失败不抛异常，原因在 LastError。
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return;
        }

        // ── 注入坏点：让 BAD_1 的每次读取都超时 ──────────────────────────────
        // ⚠️ 这里用 device.Raw 属于 docs/840 §6.3 的**诊断/测试**用途：
        //   生产业务禁止拿 Raw（它绕过 deviceLock 与批量帧）。
        //   本场景是"制造一个现场故障"来演示隔离，正属于允许的诊断场景。
        // VirtualPlc.Fail 是 Testing 包的真实 API：
        //   Fail(address, VirtualPlcFault.Timeout, times: int.MaxValue)
        // 选 Timeout 而不是 Exception：现场的"点位坏了"通常表现为设备不响应，
        // 而不是抛底层异常（后者更像驱动 bug）。
        var virtualPlc = device.Raw as VirtualPlc;
        if (virtualPlc == null)
        {
            log("⚠️ 当前设备不是 VirtualPlc，无法注入故障；本场景需要 Protocol=\"virtual\"。");
            return;
        }

        virtualPlc.Fail("D2", VirtualPlcFault.Timeout);
        log("已注入：BAD_1（地址 D2）的每次读取都会超时（模拟设备侧点位损坏）");

        log(string.Empty);
        log("等待后台采集跑若干轮（观察隔离链路：块失败 → 拆点探测 → 隔离）…");
        await Task.Delay(3000, ct);

        var quarantined = device.Diagnostics.GetQuarantinedTagIds();
        log(string.Empty);
        log($"隔离点数：{quarantined.Count}");
        foreach (var id in quarantined)
        {
            log($"  🔴 {id} 已被隔离，不再拖慢采集");
        }

        log(string.Empty);
        log("好点是否仍在采集（这才是隔离机制存在的意义）：");
        var goodOk = true;
        foreach (var id in new[] { "GOOD_1", "GOOD_2" })
        {
            var read = device.Read<short>(id);
            var quality = device.Diagnostics.GetCachedTagValue(id)?.Quality ?? TagQuality.Bad;
            if (!read.IsSuccess) goodOk = false;
            log($"  {(read.IsSuccess ? "✅" : "❌")} {id,-8} 值={read.Content,-8} 质量={quality}");
        }

        log(string.Empty);
        if (quarantined.Count > 0 && goodOk)
        {
            log("✅ 坏点被隔离，好点照常采 —— 这就是隔离机制的意义");
        }
        else if (quarantined.Count == 0 && goodOk)
        {
            log("ℹ️ 本次未观察到隔离（好点全部正常）。");
            log("   隔离的触发链路：通讯块连续失败 ≥3 次 → 拆块逐点探测（每点 3 次 + 退避）→ 3 次全败 → 进隔离区。");
            log("   本场景注入失败 3 秒，若引擎仍在重试窗口内，属正常；延长等待即可观察到。");
        }
        else
        {
            log("❌ 好点也读失败了 —— 这不是预期结果，请把上面的输出一起反馈。");
        }

        log(string.Empty);
        log("恢复边界：清除故障后，引擎默认每 2 分钟重试隔离点，连续成功后自动放回并重建计划。");
        log("  本场景只演示“隔离 + 好点照常”，不等待 2 分钟，避免入门演示过长。");
    }
}
