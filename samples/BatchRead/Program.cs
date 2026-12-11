// ═══════════════════════════════════════════════════════════════════════
//  ZL.IotHub 示例：地址合并批量读取
//
//  采集 300 个点位，逐个读就是 300 次请求——采集周期根本压不下来。
//  本示例展示 ZL.IotHub 怎么把它们合并成少量读取块，并打印合并前后的对比。
//
//  默认 **不需要 PLC / 仿真器**（BuildPlan 是纯内存规划）：
//      cd samples/BatchRead && dotnet run -f net8.0
//
//  想顺便验证“写 → 读回一致”，加 --live 并先起仿真器：
//      plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start
//      dotnet run -f net8.0 -- --live
//
//  🔴 设备 IP/端口在 batchread.xml 里；点表可由该文件的 <TagItem> 提供，
//     不写则默认生成 300 个连续 float。改配置不用重新编译。
// ═══════════════════════════════════════════════════════════════════════

using System.Xml.Linq;
using ZL.IotEngine.Orchestration;
using ZL.IotAbstraction.Tag;

var requestedTagCount = int.TryParse(GetArg(args, "--tags", "300"), out var n) ? n : 300;
var live = args.Any(a => a.Equals("--live", StringComparison.OrdinalIgnoreCase));

// 【2026-11-22 新增】**实测引擎规划出的真实块数**用的两个旋钮（不改变默认行为）
//   --max-block-size N（默认 0 = 沿用 batchread.xml/引擎默认 220）
//       用它可以对比"同一份点表、不同块大小"下引擎规划出的块数 ⇒ 验证 `docs/754` §二 的口径。
//   --record-bytes N（默认 0 = 沿用原来的 float 标签）
//       >0 时生成 N 字节的 `byte[]` 记录标签（`DB1.DBB{i*N}`）⇒ 复现"5000 工位 × 30 字节"场景。
var maxBlockSize = int.TryParse(GetArg(args, "--max-block-size", "0"), out var mbs) ? mbs : 0;
var recordBytes = int.TryParse(GetArg(args, "--record-bytes", "0"), out var rb) ? rb : 0;

// ── 1. 读设备配置（IP / 端口）──────────────────────────────────────────
var configPath = ResolveConfigPath(args, "batchread.xml");
if (!File.Exists(configPath))
{
    Console.WriteLine($"找不到配置文件：{configPath}");
    Console.WriteLine("默认读同目录的 batchread.xml；也可以：dotnet run -f net8.0 -- --config 我的设备.xml");
    return 1;
}

var root = XElement.Load(configPath);
if (root.Name != "Device")
{
    Console.WriteLine($"配置文件根节点应为 <Device>，实际是 <{root.Name}>：{configPath}");
    return 1;
}

var cfg = new DeviceConfig();
foreach (var attr in root.Attributes())
{
    cfg.Add(attr.Name.LocalName, attr.Value);
}

// 【2026-11-22 新增】命令行覆盖 `MaxBlockSize`（仅 >0 时生效 ⇒ 默认行为零变化）
if (maxBlockSize > 0) cfg.Add("MaxBlockSize", maxBlockSize);

var deviceId = cfg.Get<string>("DeviceId", "BATCH-DEMO");
var host = cfg.Get<string>("DeviceIp", "127.0.0.1");
var port = cfg.Get<int>("Port", 31002);

// ── 2. 点表：配置文件里有 <TagItem> 就用它，否则生成连续地址做演示 ──────
//   TagKit 是生产环境同一套解析器（与 DeviceRoot 自动加载用的是同一个入口）。
var configuredTags = TagKit.LoadTags(configPath, out var tagDiag);
List<TagItem> tags;
var fromConfig = configuredTags.Count > 0;

if (fromConfig)
{
    tags = configuredTags.Values
        .OrderBy(t => t.Address, StringComparer.Ordinal)
        .ThenBy(t => t.Id, StringComparer.Ordinal)
        .ToList();
}
else if (root.Elements("TagItem").Any())
{
    Console.WriteLine($"点表没有加载出任何点位：{configPath}");
    Console.WriteLine($"{tagDiag.Outcome}：{tagDiag.Message}");
    return 1;
}
else
{
    tags = new List<TagItem>();
    for (var i = 0; i < requestedTagCount; i++)
    {
        // 【2026-11-22 新增】`--record-bytes N` ⇒ 生成"N 字节定长记录"标签（复现大工位量场景）；
        //   默认仍生成原来的 float 标签 ⇒ 不加参数时行为完全不变。
        tags.Add(recordBytes > 0
            ? new TagItem
            {
                Id = $"TAG_{i:D4}",
                Address = $"DB1.DBB{i * recordBytes}",
                DataTypeCode = "byte[]",
                Length = recordBytes,
                TagType = "M",
                StationNo = deviceId,
                // 要写必须显式授权：默认 ReadOnly（fail-safe）
                AccessMode = AccessMode.ReadWrite,
            }
            : new TagItem
            {
                Id = $"TAG_{i:D4}",
                Address = $"DB1.DBD{i * 4}",
                DataTypeCode = "float",
                TagType = "M",
                StationNo = deviceId,
                // 要写必须显式授权：默认 ReadOnly（fail-safe）
                AccessMode = AccessMode.ReadWrite,
            });
    }
}

foreach (var tag in tags)
{
    if (string.IsNullOrWhiteSpace(tag.StationNo)) tag.StationNo = deviceId;
}
cfg.Add("Tags", tags);

// 【2026-11-22 新增】把两个旋钮的实际取值打出来（便于把"块数"与"配置"对应上）
if (maxBlockSize > 0) Console.WriteLine($"      MaxBlockSize = {maxBlockSize}（命令行覆盖）");
if (recordBytes > 0) Console.WriteLine($"      记录宽度 = {recordBytes} 字节/标签（byte[]，DB1.DBB{{i*{recordBytes}}}）");

Console.WriteLine();
Console.WriteLine("══════ ZL.IotHub 示例：地址合并批量读取 ══════");
Console.WriteLine($"  设备 {host}:{port}  点位数 {tags.Count}（{(fromConfig ? "来自配置文件" : "内置生成")}）");
Console.WriteLine();

// ── 3. 创建驱动并规划（BuildPlan 是纯内存规划，不需要连接 PLC）──────────
using var driver = DriverFactory.Create(cfg);
driver.BuildPlan();
// 3.0：`readPlan` 字段已收为内部实现，块数改走**只读快照**（同一口径、不暴露内部结构）。
var plan = driver.GetReadPlanSnapshot();
var blocks = plan.Count;

Console.WriteLine();
Console.WriteLine("【2】采集计划（核心）");
Console.WriteLine($"      点位总数    : {tags.Count}");
Console.WriteLine($"      合并后块数  : {blocks}");
if (blocks > 0)
{
    var reduction = (1 - (double)blocks / tags.Count) * 100;
    Console.WriteLine($"      请求数减少  : {reduction:F2}%");
    Console.WriteLine($"      ⇒ 原来要 {tags.Count} 次请求，现在约 {blocks} 次");
}

Console.WriteLine();
Console.WriteLine("  ✅ 规划完成：这一步不需要连接 PLC，点表对不对先在这里看。");

if (!live)
{
    Console.WriteLine();
    Console.WriteLine("  想看“写入 → 读回一致”？起仿真器后加 --live：");
    Console.WriteLine($"      plcsim --protocols siemens-s7 --ports s7={port} --headless --auto-start");
    Console.WriteLine("      dotnet run -f net8.0 -- --live");
    return 0;
}

// ── 4. 连接（只有 --live 才需要仿真器/真实 PLC）─────────────────────────
Console.WriteLine();
Console.WriteLine($"【3】连接 {host}:{port}");
if (!driver.Connect())
{
    Console.WriteLine($"  ❌ 连接失败 {host}:{port}。忘了起仿真器？");
    Console.WriteLine($"      plcsim --protocols siemens-s7 --ports s7={port} --headless --auto-start");
    Console.WriteLine($"      （端口要一致：改 batchread.xml 里的 Port，或改仿真器 --ports）");
    Console.WriteLine();
    return 1;
}
Console.WriteLine($"      已连接（{driver.GetType().Name}）");
        // 【2026-11-22 新增】**连接后**再看一次块数 —— 这一步很重要：
        //   引擎的 `IBlockSizeRecommender`（如 S7 的"协商 PDU − 56"）**只有连上之后才知道 PDU**
        //   ⇒ 连接成功后引擎会**重建计划** ⇒ 块数会变（例如 S7：220 口径 ⇒ 424 口径，5000 标签 **715 → 358**）。
        //   上面的【2】是**连接前**的数字，别拿它当最终值（此前示例只打连接前的，容易误判"自动取值没生效"）。
        {
            var after = driver.GetReadPlanSnapshot().Count;
            Console.WriteLine(after != blocks
                ? $"      【连接后重新规划】块数 {blocks} → **{after}**（驱动在连接后才给出块大小建议）"
                : $"      【连接后重新规划】块数仍为 {after}（该协议无需协商，或建议与默认一致）");
        }

// ── 5. 写几个已知值再读回（顺便证明"写"也能用同一条链路）──────────────
var writableFloats = tags
    .Where(t => t.AccessMode == AccessMode.ReadWrite && IsFloat(t.DataTypeCode))
    .Take(3)
    .ToList();

Console.WriteLine();
Console.WriteLine("【4】写入 3 个已知值 → 读回验证");
if (writableFloats.Count == 0)
{
    Console.WriteLine("      点表里没有可写的 float 点位，跳过写读验证（规划结果仍然有效）。");
}
else
{
    var probe = new[] { 1.5f, 12.5f, 100.25f };
    for (var i = 0; i < writableFloats.Count; i++)
    {
        var tag = writableFloats[i];
        var w = driver.Write(tag.Id, probe[i]);
        // 读设备实时值：缓存读在写完瞬间可能还没刷新
        var backResult = driver.Device.ReadFloat(tag.Address);
        var back = backResult.Content;
        var ok = w.IsSuccess && backResult.IsSuccess && Math.Abs(back - probe[i]) < 1e-6;
        Console.WriteLine($"      {tag.Id} ({tag.Address}) 写 {probe[i]} → 实时读回 {back}  {(ok ? "✅" : "❌")}");
    }
}

Console.WriteLine();
Console.WriteLine("══════ 完成 ══════");
Console.WriteLine($"  {tags.Count} 个点位 → {blocks} 个读取块，这就是采集周期能压下来的原因。");
Console.WriteLine();
return 0;

static bool IsFloat(string dataTypeCode)
{
    return !string.IsNullOrWhiteSpace(dataTypeCode)
        && (dataTypeCode.Equals("float", StringComparison.OrdinalIgnoreCase)
            || dataTypeCode.Equals("real", StringComparison.OrdinalIgnoreCase)
            || dataTypeCode.Equals("float32", StringComparison.OrdinalIgnoreCase)
            || dataTypeCode.Equals("single", StringComparison.OrdinalIgnoreCase));
}

// 未传 --config 时：优先用输出目录里的默认配置，找不到再按当前目录回退。
static string ResolveConfigPath(string[] args, string defaultFileName)
{
    var explicitPath = GetArg(args, "--config", string.Empty);
    if (!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);

    var besideExe = Path.Combine(AppContext.BaseDirectory, defaultFileName);
    if (File.Exists(besideExe)) return besideExe;

    return Path.GetFullPath(defaultFileName);
}

static string GetArg(string[] args, string name, string fallback)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(args[i + 1]) ? fallback : args[i + 1];
        }
    }
    return fallback;
}
