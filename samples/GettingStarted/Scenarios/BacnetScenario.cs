using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景十三：BACnet/IP 楼控 —— 与 PLC 共用 IotDevice 门面，按类型读写对象属性。
///
/// <para>
/// 需要外部仿真器：UDP 47808，DeviceId=1234。地址 <c>1234.AV:1.PV</c> 表示
/// AnalogValue:1 的 presentValue，<c>1234.BV:1.PV</c> 表示 BinaryValue:1。
/// </para>
/// <para>
/// 业务代码里只有 <c>float</c> / <c>byte</c>：对象类型、属性编号、REAL 的大端编码
/// 全部由驱动处理，不需要手工转端序（这一点与场景 12 的 DL/T645 不同——
/// 那里的值是 BCD 且小数位随 DI 变化，驱动刻意只给原始字节）。
/// </para>
/// <para>
/// 本场景只访问 127.0.0.1 的仿真器；不会默认写真实楼控设备。
/// </para>
/// </summary>
public sealed class BacnetScenario : IScenario
{
    public string Title => "13 楼控 BACnet：对象读写";

    public string Description => "用同一个 IotDevice 读写 BACnet 模拟量与二进制对象（float / byte，端序由驱动处理）。需 UDP 47808 仿真器。";

    public ScenarioCategory Category => ScenarioCategory.Industry;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => true;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var config = new DeviceConfig();
        config.SetParam("DeviceId", "BACNET-DEMO");
        config.SetParam("Protocol", "bacnet");
        config.SetParam("DeviceIp", "127.0.0.1");
        config.SetParam("Port", 47808);
        config.SetParam("ReadInterval", 1000);
        config.SetParam("Tags", new List<TagItem>
        {
            // 楼控里最常见的两类对象：模拟量（温度 / 设定值）与二进制（风机启停）
            new()
            {
                Id = "SETPOINT",
                Address = "1234.AV:1.PV",
                DataTypeCode = "float",
                Length = 4,
                AccessMode = AccessMode.ReadWrite,
                Enable = true,
                ScanRate = 1000,
            },
            new()
            {
                Id = "FAN",
                Address = "1234.BV:1.PV",
                DataTypeCode = "byte",
                Length = 1,
                AccessMode = AccessMode.ReadWrite,
                Enable = true,
                ScanRate = 1000,
            },
        });

        using var device = IotDevice.Open(config);
        if (!device.IsConnected)
        {
            log("❌ BACnet 仿真器未连接。");
            LogSimulatorHint(log);
            log("   LastError：" + device.LastError);
            return;
        }

        // ── 1. 模拟量：读 → 写 → 读回比对（一个调用完成）──────────────────
        var before = await device.ReadAsync<float>("SETPOINT", ct).ConfigureAwait(false);
        if (!before.IsSuccess)
        {
            log($"❌ SETPOINT 写前读取失败：{before.Kind} / {before.Message}");
            LogSimulatorHint(log);
            return;
        }

        const float setpoint = 21.5f;
        log($"   SETPOINT（AnalogValue）  写前：{Text(before.Content)}");
        log($"   写入：{Text(setpoint)}");

        var verify = await device.WriteAndVerifyAsync("SETPOINT", setpoint, ct).ConfigureAwait(false);
        if (!verify.Matched)
        {
            log("❌ SETPOINT 写读回不一致：" + Describe(verify));
            return;
        }

        log($"   读回：{Text(verify.ReadBack)}  ⇒ 写入=读回，地址 / 类型 / 端序都对");

        // ── 2. 二进制对象：同一个门面，只是类型换成 byte ───────────────────
        var fanBefore = await device.ReadAsync<byte>("FAN", ct).ConfigureAwait(false);
        if (!fanBefore.IsSuccess)
        {
            log($"❌ FAN 写前读取失败：{fanBefore.Kind} / {fanBefore.Message}");
            return;
        }

        var fan = await device.WriteAndVerifyAsync("FAN", (byte)1, ct).ConfigureAwait(false);
        if (!fan.Matched)
        {
            log("❌ FAN 写读回不一致：" + Describe(fan));
            return;
        }

        log($"   FAN（BinaryValue）        写入 1 → 读回 {fan.ReadBack}");

        // ── 3. 还原仿真器初值，重复运行从同一状态开始 ─────────────────────
        var restoreFan = await device.WriteAsync("FAN", fanBefore.Content, ct).ConfigureAwait(false);
        var restoreSetpoint = await device.WriteAsync("SETPOINT", before.Content, ct).ConfigureAwait(false);
        if (!restoreFan.IsSuccess || !restoreSetpoint.IsSuccess)
        {
            log($"❌ 写读回已通过，但还原仿真器初值失败："
                + $"{restoreFan.Kind}/{restoreFan.Message}；{restoreSetpoint.Kind}/{restoreSetpoint.Message}");
            return;
        }

        log(string.Empty);
        log("要点：REAL 的大端、对象/属性编码都在驱动里 —— 业务代码只有 float / byte；");
        log("      这与场景 12 不同：DL/T645 的值是 BCD 且小数位随 DI 变化，驱动只给原始字节。");
        log("✅ BACnet 对象写读回一致；楼控与 PLC 使用同一套 IotDevice 门面。");
    }

    /// <summary>日志统一用区域无关格式：de-DE 等区域不会把 21.5 显示成 21,5。</summary>
    private static string Text(float value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// 写读回失败的可读说明。写失败时 <see cref="WriteVerifyResult{T}.ReadResult"/> 按约定为 <c>null</c>
    /// （根本没读）⇒ 必须空值安全，否则失败日志自己会抛 NullReferenceException。
    /// </summary>
    private static string Describe<T>(WriteVerifyResult<T> result) =>
        $"Write={result.WriteResult?.IsSuccess}/{result.WriteResult?.Message}"
        + $" Read={(result.ReadResult == null ? "未执行（写入失败）" : result.ReadResult.IsSuccess + "/" + result.ReadResult.Message)}";

    private static void LogSimulatorHint(Action<string> log)
    {
        log("   若尚未启动仿真器，请在另一个终端运行（Git Bash）：");
        log("   plcsim --protocols bacnet --ports bacnet=47808 --headless --stay-alive --auto-start");
        log("   然后重新运行：GettingStarted --headless 13");
    }
}
