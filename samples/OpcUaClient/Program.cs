// ═══════════════════════════════════════════════════════════════════════
//  ZL.IotEngine 示例：OPC UA Client（仿真器作为 OPC UA Server）
//
//  这个示例演示“**PLC 侧本来就是 OPC UA Server**”时的采集方式：
//    仿真器/真实 PLC 暴露 OPC UA 地址空间 → 我们用与 S7/Modbus **同一个门面**读写。
//
//  准备（另开一个窗口，在 samples/OpcUaClient 目录）：
//      plcsim --protocols opcua --ports opcua=4899 \
//             --points-file points.json --headless --stay-alive --auto-start
//  运行：
//      cd samples/OpcUaClient && dotnet run -f net8.0
//
//  想验证“我们的程序作为 OPC UA Server”（普通协议采集 → OPC UA 对外发放）：
//      先启动 samples/OpcUaServer，再：
//      dotnet run -f net8.0 -- --config opcua-server.xml
//
//  🔴 设备/NodeId 在 XML 里：改配置不用重新编译。
//  ★ 3.0 起 `opcua` 已注册进协议表（NativeDriversPlugin，别名 opcua-client / ua）：
//    不需要 `new OpcUaClientDriver`、不需要 `ConnectServer` —— 与 S7/Modbus 用法一致。
// ═══════════════════════════════════════════════════════════════════════

using System.Xml.Linq;
using ZL.IotAbstraction.Abstractions;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

var configPath = ResolveConfigPath(args, "opcua-sim.xml");
if (!File.Exists(configPath))
{
    Console.WriteLine($"找不到配置文件：{configPath}");
    Console.WriteLine("默认读同目录的 opcua-sim.xml；也可以：dotnet run -f net8.0 -- --config opcua-server.xml");
    return 1;
}

var root = XElement.Load(configPath);
if (root.Name != "Device")
{
    Console.WriteLine($"配置文件根节点应为 <Device>，实际是 <{root.Name}>：{configPath}");
    return 1;
}

var host = (string)root.Attribute("DeviceIp") ?? "127.0.0.1";
var port = int.TryParse((string)root.Attribute("Port"), out var p) ? p : 4899;

var tags = TagKit.LoadTags(configPath, out var tagDiag);
if (tags.Count == 0)
{
    Console.WriteLine($"点表没有加载出任何点位：{configPath}");
    Console.WriteLine($"{tagDiag.Outcome}：{tagDiag.Message}");
    return 1;
}

Console.WriteLine();
Console.WriteLine("══════ ZL.IotEngine 示例：OPC UA Client ══════");
Console.WriteLine($"  配置文件：{configPath}");
Console.WriteLine($"  端点：opc.tcp://{host}:{port}");
Console.WriteLine();

// ── 一个入口：与 S7 / Modbus 完全相同的用法 ─────────────────────────────
// NodeId 写在 XML 的 <TagItem Address="ns=2;s=..."> 里，代码只认 TagId。
using var dev = IotDevice.Open(configPath);
if (!dev.IsConnected)
{
    Console.WriteLine($"❌ 连接失败：{dev.LastError}");
    Console.WriteLine("   仿真器启动了吗？端口 / NodeId 是否与配置一致？");
    return 1;
}
Console.WriteLine("✅ 已连接（opcua）");
Console.WriteLine();

var failures = new List<string>();
foreach (var tag in tags.Values)
{
    var type = PlcDataTypeMap.Normalize(tag.DataTypeCode);
    var ok = type switch
    {
        "float" => Print(tag, dev.Read<float>(tag.Id)),
        "ushort" => Print(tag, dev.Read<ushort>(tag.Id)),
        "short" => Print(tag, dev.Read<short>(tag.Id)),
        "bool" => Print(tag, dev.Read<bool>(tag.Id)),
        _ => Unsupported(tag),
    };
    if (!ok) failures.Add(tag.Id);
}

// 写一个已知值 → 门面内置“写后读回比对”（不用自己再读一遍、也不用自己比）
//   仿真器配置里 temp 可写；OpcUaServer 配置里点位只读 ⇒ 自动跳过写入。
var writable = tags.Values.FirstOrDefault(t =>
    t.AccessMode == AccessMode.ReadWrite
    && string.Equals(PlcDataTypeMap.Normalize(t.DataTypeCode), "float", StringComparison.OrdinalIgnoreCase));
if (writable != null)
{
    Console.WriteLine();
    Console.WriteLine($"【写入 → 读回：{writable.Id}】");
    var w = await dev.WriteAndVerifyAsync(writable.Id, 42.5f);
    if (w.Matched)
    {
        Console.WriteLine($"      {writable.Id} 写 42.5 → 读回 {w.ReadBack}  ✅");
    }
    else
    {
        Console.WriteLine($"      {writable.Id} 写校验失败：{w.WriteResult.Kind} / {w.WriteResult.Message}");
        failures.Add(writable.Id + "(写)");
    }
}

Console.WriteLine();
if (failures.Count == 0)
{
    Console.WriteLine($"══════ 完成：OPC UA {(writable != null ? "读/写" : "读取")}链路验证通过 ══════");
    return 0;
}

// 不假绿：任何一个点位读/写失败都返回非 0（CI 与人工都据此判定）。
Console.WriteLine($"❌ {failures.Count} 个点位未通过：{string.Join("、", failures)}");
return 1;

static bool Print<T>(TagItem tag, DeviceResult<T> result)
{
    Console.WriteLine(result.IsSuccess
        ? $"      {tag.Id,-10} = {result.Content}   （{tag.Address}）"
        : $"      {tag.Id,-10} 读取失败：{result.Kind} / {result.Message}");
    return result.IsSuccess;
}

static bool Unsupported(TagItem tag)
{
    Console.WriteLine($"      {tag.Id,-10} 暂不支持的演示类型：{tag.DataTypeCode}");
    return false;
}

static string ResolveConfigPath(string[] args, string defaultFileName)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i].Equals("--config", StringComparison.OrdinalIgnoreCase))
            return Path.GetFullPath(args[i + 1]);
    }

    var besideExe = Path.Combine(AppContext.BaseDirectory, defaultFileName);
    if (File.Exists(besideExe)) return besideExe;

    return Path.GetFullPath(defaultFileName);
}
