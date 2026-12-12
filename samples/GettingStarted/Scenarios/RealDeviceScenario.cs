using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景十一：接**真实设备**（有真机时才跑）。
///
/// <para>
/// 前面十个场景都不需要外部设备（进程内 VirtualPlc 或离线规划），保证开箱即跑。但客户最终要连真机，
/// 本场景就是那段"从虚拟切到真实"的落点：**不写死任何设备参数**，
/// 全部从环境变量读 ⇒ 同一份程序既能给 A 客户连西门子，也能给 B 客户连 Modbus。
/// </para>
///
/// <para>
/// 用法（PowerShell / bash 均可）：
/// <code>
/// # 西门子 S7-1200
/// set ZL_DEMO_PROTOCOL=siemens-s7
/// set ZL_DEMO_IP=192.168.0.10
/// set ZL_DEMO_PORT=102
/// set ZL_DEMO_ADDRESS=DB1.DBW0
/// set ZL_DEMO_TYPE=short
///
/// # Modbus TCP
/// set ZL_DEMO_PROTOCOL=modbus-tcp
/// set ZL_DEMO_IP=192.168.0.20
/// set ZL_DEMO_PORT=502
/// set ZL_DEMO_ADDRESS=0
/// </code>
/// 然后运行 `--headless 11`（或点按钮）。
/// </para>
///
/// <para>
/// ⚠️ 没有设置 <c>ZL_DEMO_PROTOCOL</c> 时本场景**只打印引导，不连设备**——
/// 这是刻意的：入门路径不能因为"没真机"就报错。
/// </para>
/// </summary>
public sealed class RealDeviceScenario : IScenario
{
    public string Title => "11 接真实设备";

    public string Description => "用环境变量配置真机（协议/IP/端口/地址），不改代码。未配置时只打印引导。";

    public ScenarioCategory Category => ScenarioCategory.Operations;

    /// <summary>只有本场景需要真实设备。README/按钮会用这个标记提示。</summary>
    public bool RequiresRealDevice => true;

    public bool RequiresSimulator => false;

    public Task RunAsync(Action<string> log, CancellationToken ct)
    {
        string protocol = Env("ZL_DEMO_PROTOCOL");
        if (string.IsNullOrWhiteSpace(protocol))
        {
            log("未设置 ZL_DEMO_PROTOCOL ⇒ 本场景只做引导，不连接设备。");
            log(string.Empty);
            log("有真机时按下面三步即可（把值换成你的设备）：");
            log("  1) 设置环境变量：");
            log("       ZL_DEMO_PROTOCOL = siemens-s7 | modbus-tcp | melsec-mc | omron-fins-tcp | …");
            log("       ZL_DEMO_IP       = 设备 IP（如 192.168.0.10）");
            log("       ZL_DEMO_PORT     = 端口（S7=102，Modbus TCP=502，三菱 MC=5000…）");
            log("       ZL_DEMO_ADDRESS  = 一个点位地址（S7: DB1.DBW0；Modbus: 0；三菱: D100）");
            log("       ZL_DEMO_TYPE     = short | int | float | bool | string（默认 short）");
            log("       ZL_DEMO_WRITE    = 1（可选：做写读回自检，仅对可写点）");
            log("       字符串额外：ZL_DEMO_LENGTH（字节，默认 32）/ ZL_DEMO_ENCODING（默认 UTF-8）/");
            log("                    ZL_DEMO_STRING_KIND（默认 Raw；S7 用 S7String）");
            log("  2) 重新运行本场景：GettingStarted --headless 11");
            log("  3) 连不上时按提示的三条排查：端点 / 协议键 / 先用 virtual 验证代码。");
            log(string.Empty);
            log("ℹ️ 同一个协议键也能直接写进 XML 配置文件（见场景 04），效果相同。");
            return Task.CompletedTask;
        }

        string ip = Env("ZL_DEMO_IP") ?? "127.0.0.1";
        int port = int.TryParse(Env("ZL_DEMO_PORT"), out var p) ? p : DefaultPort(protocol);
        string address = Env("ZL_DEMO_ADDRESS") ?? DefaultAddress(protocol);
        string type = (Env("ZL_DEMO_TYPE") ?? "short").ToLowerInvariant();
        bool doWrite = Env("ZL_DEMO_WRITE") == "1";

        log($"协议={protocol}  端点={ip}:{port}  地址={address}  类型={type}");

        var tag = new TagItem
        {
            Id = "DEMO",
            Address = address,
            DataTypeCode = type,
            AccessMode = doWrite ? AccessMode.ReadWrite : AccessMode.ReadOnly,
        };
        if (type == "string")
        {
            // 字符串不能只给 DataTypeCode：容量/编码/布局必须显式，否则真实 S7 上写读不可控。
            tag.Length = int.TryParse(Env("ZL_DEMO_LENGTH"), out var len) ? len : 32;
            tag.StringEncoding = Env("ZL_DEMO_ENCODING") ?? "UTF-8";
            tag.StringKind = StringKind.Raw;   // 跨协议安全默认；S7 可设 ZL_DEMO_STRING_KIND=S7String
            if (!string.IsNullOrWhiteSpace(Env("ZL_DEMO_STRING_KIND"))
                && Enum.TryParse(Env("ZL_DEMO_STRING_KIND"), ignoreCase: true, out StringKind kind))
            {
                tag.StringKind = kind;
            }
        }

        var cfg = new DeviceConfig();
        cfg.SetParam("DeviceId", "REAL-DEVICE");
        cfg.SetParam("Protocol", protocol);
        cfg.SetParam("DeviceIp", ip);
        cfg.SetParam("Port", port);
        // S7 常用默认值：Rack=0 Slot=1（S7-1200/1500）。其它协议可忽略。
        cfg.SetParam("Rack", 0);
        cfg.SetParam("Slot", 1);
        cfg.SetParam("Tags", new List<TagItem> { tag });

        using var device = IotDevice.Open(cfg);
        if (!device.IsConnected)
        {
            log(string.Empty);
            log("❌ 未连接。按下面三条排查（LastError 只说明最后一次尝试的结果，不一定包含下一步）：");
            log($"   端点：{ip}:{port}   协议：{protocol}   地址：{address}");
            log($"   LastError：{device.LastError}");
            log(string.Empty);
            log("   ① 端点是否可达：对端 PLC/网关是否上电、网线/防火墙、端口是否被别的进程占用；");
            log($"   ② 协议键是否与设备一致：siemens-s7 / modbus-tcp / melsec-mc / omron-fins-tcp（当前 = {protocol}）；");
            log("   ③ 想先验证代码路径：把 ZL_DEMO_PROTOCOL 改成 virtual（或直接跑场景 01）——能跑通就说明是设备侧问题。");
            return Task.CompletedTask;
        }

        log("✅ 已连接。开始读：");
        var r = ReadTyped(device, type);
        if (!r.ok)
        {
            log($"❌ 读失败：{r.kind} / {r.msg}");
            return Task.CompletedTask;
        }
        log($"   读成功：{r.value}");

        if (doWrite)
        {
            log(string.Empty);
            log("写入自检（ZL_DEMO_WRITE=1）：");
            var w = WriteTyped(device, type);
            if (!w.ok)
            {
                log($"❌ 写失败：{w.kind} / {w.msg}");
                return Task.CompletedTask;
            }
            log($"   写成功：{w.msg}");

            var expected = ExpectedTypedValue(type);
            var back = ReadTyped(device, type);
            if (!back.ok)
            {
                log($"❌ 读回失败：{back.kind} / {back.msg}");
                return Task.CompletedTask;
            }
            if (!Equals(back.value, expected))
            {
                log($"❌ 读回值不符：期望 {expected}，实际 {back.value}。");
                return Task.CompletedTask;
            }
            log($"   读回：{back.value}  ⇒ 写入=读回，地址/类型/端序都对");
        }

        log(string.Empty);
        log("提示：连不上时按上面三条排查（端点 / 协议键 / 先用 virtual 验证代码）；");
        log("      想先验证代码路径，把 Protocol 改成 virtual 即可（见场景 01）。");
        return Task.CompletedTask;
    }

    private static string Env(string name) => Environment.GetEnvironmentVariable(name);

    private static int DefaultPort(string protocol) => protocol.ToLowerInvariant() switch
    {
        "siemens-s7" => 102,
        "modbus-tcp" => 502,
        "melsec-mc" => 5000,
        "omron-fins-tcp" => 9600,
        _ => 502,
    };

    private static string DefaultAddress(string protocol) => protocol.ToLowerInvariant() switch
    {
        "siemens-s7" => "DB1.DBW0",
        "modbus-tcp" => "0",
        "melsec-mc" => "D0",
        "omron-fins-tcp" => "D0",
        _ => "0",
    };

    private static object ExpectedTypedValue(string type) => type switch
    {
        "bool" => true,
        "int" or "int32" => 12345,
        "float" => 12.5f,
        "string" => "HELLO",
        _ => (short)12345,
    };

    private static (bool ok, object value, object kind, string msg) ReadTyped(IotDevice dev, string type)
    {
        switch (type)
        {
            case "bool":
            {
                var r = dev.Read<bool>("DEMO");
                return (r.IsSuccess, r.Content, r.Kind, r.Message);
            }
            case "int":
            case "int32":
            {
                var r = dev.Read<int>("DEMO");
                return (r.IsSuccess, r.Content, r.Kind, r.Message);
            }
            case "float":
            {
                var r = dev.Read<float>("DEMO");
                return (r.IsSuccess, r.Content, r.Kind, r.Message);
            }
            case "string":
            {
                var r = dev.ReadString("DEMO");
                return (r.IsSuccess, r.Content, r.Kind, r.Message);
            }
            default:
            {
                var r = dev.Read<short>("DEMO");
                return (r.IsSuccess, r.Content, r.Kind, r.Message);
            }
        }
    }

    private static (bool ok, string kind, string msg) WriteTyped(IotDevice dev, string type)
    {
        switch (type)
        {
            case "bool":
            {
                var w = dev.Write("DEMO", true);
                return (w.IsSuccess, w.Kind.ToString(), w.Message);
            }
            case "int":
            case "int32":
            {
                var w = dev.Write("DEMO", 12345);
                return (w.IsSuccess, w.Kind.ToString(), w.Message);
            }
            case "float":
            {
                var w = dev.Write("DEMO", 12.5f);
                return (w.IsSuccess, w.Kind.ToString(), w.Message);
            }
            case "string":
            {
                var w = dev.Write("DEMO", "HELLO");
                return (w.IsSuccess, w.Kind.ToString(), w.Message);
            }
            default:
            {
                var w = dev.Write("DEMO", (short)12345);
                return (w.IsSuccess, w.Kind.ToString(), w.Message);
            }
        }
    }
}
