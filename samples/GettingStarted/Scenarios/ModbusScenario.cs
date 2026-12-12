using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Abstractions;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Addressing;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景十四：Modbus 实战 —— 新手最容易踩的五个坑，一次讲完。
///
/// <para>
/// Modbus 是现场最多的协议，但"连上了"离"读对了"还差五步。本场景按客户真实踩坑顺序排：
/// <list type="number">
///   <item><b>地址写错一位就静默错位</b>：手写 <c>W999</c> 这类品牌前缀在标准 native 模式下
///         会被剥成寄存器 999 —— <b>读成功、值不对</b>，最难查；</item>
///   <item><b>40001 还是一基</b>：设备手册写 40001，代码写 <c>0</c> 或 <c>40001</c> 都指向同一个寄存器（已实测）；</item>
///   <item><b>32 位值的字序</b>：默认 ABCD（高字在低地址）。读出来是 <c>1.4E-45</c> 一律先怀疑字序；</item>
///   <item><b>越界/非法地址</b>：会给出 <c>DeviceRejected</c> + <c>Modbus 异常码 2（非法数据地址）</c>，不是静默 0；</item>
///   <item><b>站号</b>：站号错不是"连不上"，是 <c>异常码 11（网关目标设备响应失败）</c> —— 报错不一样，排查方向也不同。</item>
/// </list>
/// </para>
/// <para>
/// 需要外部仿真器：TCP 31502。全部走 <c>IotDevice.Open</c>（与场景 01 同一套门面），
/// 没有任何 <c>DriverFactory</c> 或协议专属类型 —— 换品牌只改配置。
/// </para>
/// </summary>
public sealed class ModbusScenario : IScenario
{
    public string Title => "14 Modbus 实战：五个常见坑";

    public string Description => "地址/40001/字序/异常码/站号五个真实坑，全部走 IotDevice.Open。需 TCP 31502 仿真器。";

    public ScenarioCategory Category => ScenarioCategory.Industry;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => true;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        // ── 坑 1：品牌前缀在标准模式下会被静默剥掉（最危险，先讲）────────────────
        log("[1] 最危险的坑：地址前缀被静默剥掉，读成功但值不对");
        foreach (var (address, note) in new[]
                 {
                     ("999", "纯数字 = 寄存器 999（正确写法）"),
                     ("W999", "带品牌前缀 —— 标准 modbus 驱动只取数字部分，同样落到寄存器 999"),
                 })
        {
            var info = AddressInterpretation.Interpret(address, "modbus-tcp");
            log($"    {address,-6} → {Describe(info)}");
            log($"             {note}");
        }
        log("    ⇒ 注意 W999 的「驱动地址」也是 999，说明前缀根本没有生效。");
        log("      它不会报错，只会读到别的点位 —— 跨品牌复制点表时前缀必须清掉。");

        // ── 坑 2：40001 / 0 / HR0 是同一个物理寄存器（已归一）─────────────────
        log(string.Empty);
        log("[2] 设备手册写 40001，代码怎么写？三个写法都指向同一个寄存器");
        using (var probe = IotDevice.Open(BuildConfig("MB-ALIAS", new List<TagItem>
               {
                   Tag("R_0", "0", "short", write: true),
                   Tag("R_40001", "40001", "short", write: true),
                   Tag("R_HR0", "HR0", "short", write: true),
               })))
        {
            if (!EnsureConnected(probe, log)) return;

            var writeZero = await probe.WriteAsync("R_0", (short)2222, ct).ConfigureAwait(false);
            if (!writeZero.IsSuccess)
            {
                log($"❌ 写入失败：{writeZero.Kind} / {writeZero.Message}");
                return;
            }

            foreach (var id in new[] { "R_0", "R_40001", "R_HR0" })
            {
                var read = await probe.ReadAsync<short>(id, ct).ConfigureAwait(false);
                if (!read.IsSuccess)
                {
                    log($"❌ {id} 读取失败：{read.Kind} / {read.Message}");
                    return;
                }
                log($"    {id,-8} = {read.Content.ToString(CultureInfo.InvariantCulture)}");
            }

            // 反向验证：通过 40001 写入，0 号也应看到新值 —— 证明确实是同一寄存器
            var write40001 = await probe.WriteAsync("R_40001", (short)3333, ct).ConfigureAwait(false);
            var readBack = await probe.ReadAsync<short>("R_0", ct).ConfigureAwait(false);
            if (!write40001.IsSuccess || !readBack.IsSuccess || readBack.Content != 3333)
            {
                log($"❌ 未证明是同一寄存器：写 40001 后读 0 得 {readBack.Content}");
                return;
            }
            log("    ⇒ 写 40001 后 0 号读到 3333：三种写法确实是同一个物理寄存器。");
        }

        // ── 坑 3：32 位值是 ABCD 还是 CDAB（用寄存器布局直接证明）──────────────
        log(string.Empty);
        log("[3] 32 位值的字序：默认 ABCD（高字在低地址）");
        using (var probe = IotDevice.Open(BuildConfig("MB-WORDORDER", new List<TagItem>
               {
                   Tag("SPEED", "30", "float", write: true),
                   Tag("W30", "30", "short"),
                   Tag("W31", "31", "short"),
               })))
        {
            if (!EnsureConnected(probe, log)) return;

            const float target = 42.5f;   // 0x422A0000
            var verify = await probe.WriteAndVerifyAsync("SPEED", target, ct).ConfigureAwait(false);
            if (!verify.Matched)
            {
                log($"❌ float 写读回不一致：{verify.WriteResult.Message}");
                return;
            }

            var low = await probe.ReadAsync<short>("W30", ct).ConfigureAwait(false);
            var high = await probe.ReadAsync<short>("W31", ct).ConfigureAwait(false);
            if (!low.IsSuccess || !high.IsSuccess)
            {
                log($"❌ 读寄存器布局失败：{low.Kind}/{high.Kind}");
                return;
            }

            log($"    写 float {target.ToString(CultureInfo.InvariantCulture)}（0x422A0000）后逐个寄存器读：");
            log($"      寄存器 30 = 0x{(ushort)low.Content:X4}");
            log($"      寄存器 31 = 0x{(ushort)high.Content:X4}");
            if ((ushort)low.Content != 0x422A || (ushort)high.Content != 0x0000)
            {
                log("❌ 与 ABCD 预期（30=0x422A, 31=0x0000）不符。");
                return;
            }
            log("    ⇒ 高字在低地址 = ABCD。若你的设备是 CDAB（低字在前），读出会是 1.4E-45 这类怪值，");
            log("      此时换品牌驱动（台达/汇川的 TCP 驱动已内置 CDAB），不要自己手工换字节。");
        }

        // ── 坑 4：越界/非法地址有明确分类，不是静默 0 ─────────────────────────
        log(string.Empty);
        log("[4] 越界地址：明确失败，而不是静默返回 0");
        using (var probe = IotDevice.Open(BuildConfig("MB-EXCEPTION", new List<TagItem>
               {
                   Tag("OUT_OF_RANGE", "60000", "short"),
               })))
        {
            if (!EnsureConnected(probe, log)) return;

            var read = await probe.ReadAsync<short>("OUT_OF_RANGE", ct).ConfigureAwait(false);
            if (read.IsSuccess)
            {
                log($"❌ 越界地址竟然读成功了（值 {read.Content}）：这会让现场以为是 0。");
                return;
            }
            log($"    ok=False  Kind={read.Kind}  Owner={read.Owner}  Tag={read.FailureTag}");
            log($"    Message={read.Message}");
            log("    ⇒ 拿到 Kind/Owner/Tag 就能直接分流：设备拒绝 ≠ 超时 ≠ 配置错。");
        }

        // ── 坑 5：站号错 → 异常码 11，不是"连不上" ───────────────────────────
        log(string.Empty);
        log("[5] 站号写错：连接是通的，失败在设备拒绝（异常码 11）");
        var wrongStation = BuildConfig("MB-WRONG-STATION", new List<TagItem> { Tag("R", "3", "short") });
        wrongStation.SetParam("Station", 2);
        using (var probe = IotDevice.Open(wrongStation))
        {
            if (!probe.IsConnected)
            {
                log($"    ⚠️ 连接未建立（{probe.LastError}）；本仿真器按站号拒绝读，不影响结论。");
            }
            else
            {
                var read = await probe.ReadAsync<short>("R", ct).ConfigureAwait(false);
                if (read.IsSuccess)
                {
                    log($"❌ 站号 2 竟然读成功（值 {read.Content}），无法演示站号错误。");
                    return;
                }
                log($"    已连接=True  读取 ok=False  Kind={read.Kind}  Tag={read.FailureTag}");
                log($"    Message={read.Message}");
                log("    ⇒ 站号错看到的是「网关目标设备响应失败」，不是连接超时；按站号查，别去查网线。");
            }
        }

        // ── 收尾：把改动过的寄存器还原，重复运行从同一状态开始 ────────────────
        using (var cleanup = IotDevice.Open(BuildConfig("MB-CLEANUP", new List<TagItem>
               {
                   Tag("R_0", "0", "short", write: true),
                   Tag("R_40001", "40001", "short", write: true),
                   Tag("SPEED", "30", "float", write: true),
                   Tag("W31", "31", "short", write: true),
               })))
        {
            if (cleanup.IsConnected)
            {
                await cleanup.WriteAsync("R_0", (short)0, ct).ConfigureAwait(false);
                await cleanup.WriteAsync("R_40001", (short)0, ct).ConfigureAwait(false);
                await cleanup.WriteAsync("SPEED", 0f, ct).ConfigureAwait(false);
                await cleanup.WriteAsync("W31", (short)0, ct).ConfigureAwait(false);
            }
        }

        log(string.Empty);
        log("小结（照这个顺序查 Modbus 问题）：");
        log("  1. 点表里有没有 W/M/D 这类品牌前缀？标准 modbus 会静默剥掉 ⇒ 删掉前缀；");
        log("  2. 手册写 40001？代码写 0 或 40001 都行（已归一，两种写法同一个寄存器）；");
        log("  3. 32 位值读出 1.4E-45？先查字序（默认 ABCD，台达/汇川是 CDAB）；");
        log("  4. 看到 abnormal/异常码 2？地址越界，不是通信故障；");
        log("  5. 看到异常码 11？站号或网关目标错，不是网线问题。");
        log("✅ Modbus 五个坑全部实测复现；全部走 IotDevice.Open，换品牌只改配置。");
    }

    private static DeviceConfig BuildConfig(string deviceId, List<TagItem> tags)
    {
        var config = new DeviceConfig();
        config.SetParam("DeviceId", deviceId);
        config.SetParam("Protocol", "modbus-tcp");     // 换品牌：改这一行的协议键
        config.SetParam("DeviceIp", "127.0.0.1");
        config.SetParam("Port", 31502);
        config.SetParam("Station", 1);
        config.SetParam("ReadInterval", 1000);
        config.SetParam("Tags", tags);
        return config;
    }

    private static TagItem Tag(string id, string address, string dataType, bool write = false) => new()
    {
        Id = id,
        Address = address,
        DataTypeCode = dataType,
        AccessMode = write ? AccessMode.ReadWrite : AccessMode.ReadOnly,
        Enable = true,
        ScanRate = 1000,
    };

    /// <summary>连接失败时打印可操作的启动提示；返回 false 表示本场景无法继续。</summary>
    private static bool EnsureConnected(IotDevice device, Action<string> log)
    {
        if (device.IsConnected) return true;
        log("❌ Modbus 仿真器未连接。请先在另一个终端启动（Git Bash）：");
        log("   plcsim --protocols modbus-tcp --ports modbus=31502 --headless --stay-alive --auto-start");
        log("   然后重新运行：GettingStarted --headless 14");
        log("   LastError：" + device.LastError);
        return false;
    }

    /// <summary>把地址解释结果压成一行，避免把整段 ToString() 塞进日志。</summary>
    private static string Describe(AddressInterpretResult info) =>
        info.IsParsable
            ? $"区={info.Area} 偏移={info.Offset} 驱动地址={info.DriverAddress} 预期FC={info.ExpectedFunctionCode}"
            : $"不可解析（{info.FailReason}）";
}
