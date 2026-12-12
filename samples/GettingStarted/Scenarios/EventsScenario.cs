using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Notifications;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景七：变化上报（而不是反复轮询）。
///
/// <para>
/// 现场最常见的浪费写法：上位机每秒把几百个点位全读一遍，只为判断"变没变"。
/// 引擎已经在后台按 <c>ScanRate</c> 采集并缓存，本场景演示**订阅变化**：
/// 只有值真的变了才回调，回调里拿到值、质量、时间戳。
/// </para>
/// <para>
/// ⚠️ 两点必须知道：
/// <list type="bullet">
///   <item>回调在**后台线程**执行 —— 不要在里面阻塞、不要抛异常（会拖慢采集）；</item>
///   <item>订阅基于**采集缓存**的变化，不是每次回调都去读 PLC；
///         需要实时穿透时用 <c>Read&lt;T&gt;</c>。</item>
/// </list>
/// </para>
/// </summary>
public sealed class EventsScenario : IScenario
{
    public string Title => "07 变化上报：值变才通知";

    public string Description => "用 Watch 订阅点位变化，避免上位机全量轮询。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Engine;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var config = new DeviceConfig();
        config.SetParam("DeviceId", "EVENT-DEMO");
        config.SetParam("Protocol", "virtual");
        config.SetParam("ReadInterval", 100);
        config.SetParam("Tags", new List<TagItem>
        {
            new() { Id = "COUNTER", Address = "D0", DataTypeCode = "short",
                    AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
        });

        // ── 全局事件总线：同一 hub 也承载 Connection / TagChanges ───────────
        // 必须先订阅再 Open。回调只做记账：PlcNotificationHub 会隔离回调异常并计入
        // CallbackErrorCount，但"业务静默没执行"仍要避免 ⇒ 回调内部自行 try/catch。
        // ⚠️ 实测：A 层 IotDevice.Open(virtual) 只发布 TagChanges；Connection 事件
        //    取决于驱动/入口（旧 C 层 Connect 路径会发布），不能假设所有入口都发。
        var hubGate = new object();
        var hubChangeCount = 0;
        using var hubSubscription = PlcNotificationHub.Instance.Subscribe(evt =>
        {
            if (!string.Equals(evt.DeviceId, "EVENT-DEMO", StringComparison.OrdinalIgnoreCase)) return;
            if (evt.Kind != PlcRealtimeEventKind.TagChanges) return;
            lock (hubGate) hubChangeCount += evt.Changes?.Count ?? 0;
        });

        using var device = IotDevice.Open(config);

        // Open 成功 ≠ 已连接：连接失败不抛异常，原因在 LastError。
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return;
        }

        var changes = new List<string>();
        var gate = new object();

        // ── 订阅：回调在后台线程，这里只做"记账"，不做耗时操作 ──────────────
        using (device.Watch("COUNTER", change =>
        {
            // ⚠️ 不阻塞、不抛异常：本示例只往一个 List 里加字符串（加锁保护）。
            lock (gate) changes.Add($"{change.TagId}={change.Value}（质量={change.Quality}）");
        }))
        {
            log("已订阅 COUNTER 的变化；下面故意写两次**相同值**、再写一次**不同值**：");

            device.Write("COUNTER", (short)100);
            await Task.Delay(400, ct);

            device.Write("COUNTER", (short)100);   // 值没变 ⇒ 不应产生变化事件
            await Task.Delay(400, ct);

            device.Write("COUNTER", (short)200);   // 值变了 ⇒ 应产生变化事件
            await Task.Delay(600, ct);
        }   // using 结束即退订（不释放设备）

        log(string.Empty);
        log($"收到 {changes.Count} 次变化通知：");
        lock (gate)
        {
            foreach (var c in changes) log("  · " + c);
        }

        log(string.Empty);
        // 真断言：两次写同值 100 只该产生 1 次「=100」通知；写 200 再产生 1 次。
        //   不加断言的话，"一次都没收到"也会打印 ✅ —— 那是示例最不该有的假绿。
        int n100 = 0, n200 = 0;
        lock (gate)
        {
            foreach (var c in changes)
            {
                if (c.Contains("=100")) n100++;
                if (c.Contains("=200")) n200++;
            }
        }
        if (changes.Count == 0)
            log("❌ 一次变化通知都没收到（订阅未生效或采集未启动）");
        else if (n100 > 1)
            log($"❌ 写相同值产生了 {n100} 次通知（应 ≤1）—— 去重失效");
        else if (n200 < 1)
            log("❌ 写入不同值（200）却没有产生通知 —— 变化检测失效");
        else
        {
            log("✅ 写相同值不重复通知、写不同值才通知 —— 上位机不必再全量轮询");
            log($"   （本次：=100 共 {n100} 次，=200 共 {n200} 次）");
        }
        int hubCount;
        lock (hubGate) hubCount = hubChangeCount;
        if (hubCount > 0)
            log($"✅ 全局 PlcNotificationHub 也收到 {hubCount} 条 TagChanges（同一中枢还承载 Connection，是否发布取决于驱动/入口）");
        else
            log("❌ 全局 PlcNotificationHub 未收到 TagChanges（全局订阅未生效）");

        log("   门面 Dispose 时也会统一退订；显式 using 只是更早释放。");
    }
}
