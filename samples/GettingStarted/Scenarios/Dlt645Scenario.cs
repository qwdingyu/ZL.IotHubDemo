using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Abstractions;
using ZL.IotAbstraction.Tag;
using ZL.IotDriver.DLT645;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景十二：DL/T645 电表计量 —— 同一套门面，正确处理 BCD 与 DI 小数位。
///
/// <para>
/// DLT645 驱动刻意只交付原始值区字节：不同 DI 的小数位/符号规则不同，
/// 不能按 float 直读。这里复用产品自带的 DI 表与 <see cref="MeterBcd"/> 解成工程值。
/// </para>
/// <para>
/// 需要外部仿真器：TCP 2010（驱动默认是 9000，必须显式对齐）。
/// 本场景**只读**：驱动与仿真器的电表写帧格式不同，不用“仿真器写成功”证明真机可写。
/// </para>
/// </summary>
public sealed class Dlt645Scenario : IScenario
{
    public string Title => "12 电表计量：DI → 工程值";

    public string Description => "读 DL/T645 标准 DI，用产品 DI 表 + BCD 解码得到电压/电流/功率/电能。需 TCP 2010 仿真器，只读。";

    public ScenarioCategory Category => ScenarioCategory.Industry;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => true;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var points = new[]
        {
            (Id: "UA", Di: "02010100", Unit: "V", Expected: 231.1m),
            (Id: "IA", Di: "02020100", Unit: "A", Expected: 12.345m),
            (Id: "P", Di: "02030000", Unit: "kW", Expected: 12.3456m),
            (Id: "ENERGY", Di: "00010000", Unit: "kWh", Expected: 123456.13m),
        };

        var tags = new List<TagItem>(points.Length);
        foreach (var point in points)
        {
            if (!Dlt645DataIdentifiers.TryGet(point.Di, out var spec))
            {
                log($"❌ 产品 DI 表未收录 {point.Di}，不能猜测它的小数位/符号规则。");
                return;
            }

            tags.Add(new TagItem
            {
                Id = point.Id,
                Address = "000000000001;" + point.Di,
                DataTypeCode = "byte[]",
                Length = spec.ByteLength,
                AccessMode = AccessMode.ReadOnly,
                Enable = true,
                ScanRate = 1000,   // 后台采集 1 秒一轮：缓存 / 工作台立刻有值（首轮在首个 ScanRate 后到达）
            });
        }

        var config = new DeviceConfig();
        config.SetParam("DeviceId", "DLT645-DEMO");
        config.SetParam("Protocol", "dlt645");
        config.SetParam("DeviceIp", "127.0.0.1");
        config.SetParam("Port", 2010);   // 仿真器端口；驱动默认 9000，不能依赖默认值
        config.SetParam("MeterAddress", "000000000001");
        config.SetParam("DefaultDi", "02010100");
        config.SetParam("ReadInterval", 1000);
        config.SetParam("Tags", tags);

        using var device = IotDevice.Open(config);
        if (!device.IsConnected)
        {
            log("❌ DLT645 仿真器未连接。请先启动（Git Bash）：");
            log("   plcsim --protocols dlt645 --ports dlt645=2010 --headless --stay-alive --auto-start");
            log("   然后重新运行：GettingStarted --headless 12");
            log("   LastError：" + device.LastError);
            return;
        }

        foreach (var point in points)
        {
            ct.ThrowIfCancellationRequested();
            var read = await device.ReadAsync<byte[]>(point.Id, ct).ConfigureAwait(false);
            if (!read.IsSuccess)
            {
                log($"❌ {point.Id}（DI={point.Di}）读取失败：{read.Kind} / {read.Message}");
                return;
            }

            if (!Dlt645DataIdentifiers.TryGet(point.Di, out var spec))
            {
                log($"❌ DI={point.Di} 的规格在读取后变为不可用，停止解码。");
                return;
            }

            // DLT645 值区低字节在前；MeterBcd 会反序、校验 BCD 并除以 10^Decimals。
            var sign = spec.SignedByHsl ? BcdSignMode.SignBit7 : BcdSignMode.Unsigned;
            if (!MeterBcd.TryToEngineering(read.Content, spec.Decimals, sign, out decimal value, out string error))
            {
                log($"❌ {point.Id}（DI={point.Di}）BCD 解码失败：{error}");
                return;
            }
            // 日志统一用区域无关格式：de-DE 等区域不会把 231.1 显示成 231,1。
            log($"   {point.Id,-6} DI={point.Di}  原始={BitConverter.ToString(read.Content)}"
                + $"  小数位={spec.Decimals}  ⇒  {value.ToString(CultureInfo.InvariantCulture)} {point.Unit}");
            if (value != point.Expected)
            {
                log($"❌ {point.Id} 工程值不符：期望 {point.Expected.ToString(CultureInfo.InvariantCulture)} {point.Unit}，"
                    + $"实际 {value.ToString(CultureInfo.InvariantCulture)} {point.Unit}。");
                return;
            }
        }

        log("✅ 四个标准 DI 全部解码一致；没有把 BCD 原始字节误当 float。");
        return;
    }
}
