# ZL.IotEngine 示例

**ZL.IotEngine 是面向 .NET 的工业 PLC 数据采集运行时。**
一句话：**它让"把几百个点位采回来"这件事变得又快又稳。**

本仓库是官方示例，每个示例都能独立编译运行，可以直接拷进你的项目。

> ✅ **只依赖 NuGet 3.1.0**：全部示例使用 `PackageReference`（`ZL.IotEngine` / `ZL.IotDriver` / `ZL.IotHub.Server`），
> **没有任何 `ProjectReference`** ⇒ 在 GitHub clone 后 `dotnet restore` 即可，不需要主仓源码。
> 版本单一真源：根目录 [`Directory.Build.props`](./Directory.Build.props) 的 `IotEngineVersion` / `IotServerVersion`。

---

> 📚 **API 参考（在线）**：<https://qwdingyu.github.io/ZL.IotHubDemo/api/>
> —— 由 docfx 从 `ZL.IotEngine` / `ZL.IotDriver` / `ZL.IotAbstraction` 的 XML 注释生成，
> 403 个类型/成员页，支持搜索。

## 推荐阅读顺序（不要从目录名猜）

> ### 👉 第一次来？先跑 **[GettingStarted](./samples/GettingStarted)**
>
> ```bash
> cd samples/GettingStarted
> dotnet run -f net8.0-windows
> ```
>
> 一个窗口，左边点场景、右边**上交互下日志**。**不需要 PLC、不需要装仿真器** —— 它用进程内的虚拟 PLC。
> 共 **10 个场景**：01–09 零外部依赖（从 hello → 批量合并 → 坏点隔离 → 诊断运维），
> 10 演示从虚拟切到真机（只需改环境变量）。
> 上方交互区可直接读写演示点位（写后自动读回比对），也可**打开真实配置**。
>
> 跑通之后再按下面的顺序深入。

建议**按这个顺序看**，每一步都建立在前一步的基础上：

| 顺序 | 示例 | 你会得到什么 |
|---|---|---|
| 0 | **[GettingStarted](./samples/GettingStarted)** ⭐ | **零依赖引导页**：一个窗口跑 10 个场景（01–09 不用 PLC/仿真器）+ **点表工作台**（读写/质量码/打开真实配置） |
| 1 | **[QuickStart](./samples/QuickStart)** | **接真实设备的最小闭环**：连上 → 读到值 → 写进去 → 读回一致 |
| 2 | **[BatchRead](./samples/BatchRead)** | **直接看到核心价值**：300 个点位 → 3 个读取块，请求数减少 99% |
| 3 | [Events](./samples/Events) / [Modbus](./samples/Modbus) / [ArrayIO](./samples/ArrayIO) / [StringIO](./samples/StringIO) / [BadPointIsolation](./samples/BadPointIsolation) | **按现场问题查**：变化上报、Modbus 地址、数组、字符串编码、坏点隔离 |
| 4 | **[MultiDevice](./samples/MultiDevice)** | **多设备故障隔离**：统一启动/健康可见/一台坏了不拖垮其他 |
| 5 | **[Advanced](./samples/Advanced)** | **交付/运维阶段**：业务壳、可判别读、诊断快照、运行时增删设备 |
| 6 | **[OpcUaClient](./samples/OpcUaClient)** / **[OpcUaServer](./samples/OpcUaServer)** | **OPC UA 两个方向**：PLC 是 OPC UA Server 时怎么采；普通协议采集后怎么以 OPC UA 发放 |

> 只想先看“它凭什么快”？直接跑 [GettingStarted](./samples/GettingStarted) 的场景 `02`，
> 或者跳到 [BatchRead](./samples/BatchRead)——**都不需要 PLC** 就能看到合并结果。
>
> 每一步的 README 末尾都有“下一步”链接，可以一路点下去。
>
> **只装驱动包**（不引入引擎）的独立入口 → [`DriverOnly`](./samples/DriverOnly)。

### OPC UA 专题（两个方向，都覆盖）

| 方向 | 场景 | 示例 |
|---|---|---|
| **我们做客户端** | PLC / 仿真器本身是 OPC UA Server，我们按 `ns=2;s=...` 采集 | [OpcUaClient](./samples/OpcUaClient) |
| **我们做服务端** | 普通协议（S7/Modbus/…）采集 → `ZL.IotHub.Server` 自动包装为 OPC UA，供 SCADA/MES 读取 | [OpcUaServer](./samples/OpcUaServer) |

> `OpcUaServer` 还同时暴露 REST 与 SignalR，三个出口共用同一份采集结果；
> 包含初值播种、逐设备故障隔离、质量码/时间戳保留等 Server 侧优化。

---

## 改设备 / 点表：只改配置文件，不重新编译

每个示例的 **IP、端口、点表** 都在同目录的配置文件里（XML 或 JSON），
`<TagItem>` 由 **`ZL.IotAbstraction.Tag.TagKit`** 解析（与生产环境同一套）：

| 示例 | 配置文件 |
|---|---|
| QuickStart | `quickstart.xml` |
| BatchRead | `batchread.xml`（也可写 `<TagItem>` 用自己的点表） |
| Events | `events.xml` |
| Modbus | `modbus.xml` |
| MultiDevice | `devices.json` + `tags.json`（`fleet.json` 只给仿真器） |
| ArrayIO | `arrayio.xml` |
| StringIO | `stringio.xml` |
| BadPointIsolation | `badpoint.xml` |
| Advanced | `devices.json` + `tags.json`（`fleet.json` 只给仿真器） |
| OpcUaClient | `opcua-sim.xml` / `opcua-server.xml` + `points.json` |
| OpcUaServer | `appsettings.json`（`Scada:Devices` + `OpcUa`） |
| DriverOnly | 无配置文件，命令行 `--protocol` / `--ip` / `--port` |

```bash
# 换一套配置运行（不用改代码、不用重新编译）
dotnet run -f net8.0 -- --config 我的设备.xml
```

---

## 只装 `ZL.IotDriver`（不引入引擎）

如果你已经有自己的调度器、线程池、数据库、日志和重连逻辑，**只想拿驱动直接读写 PLC**：

```bash
dotnet add package ZL.IotDriver --version 3.1.0
```

```csharp
using var plc = new SiemensS7Driver(
    SiemensCpuType.S7_1200, "127.0.0.1", 31002, rack: 0, slot: 1);

plc.ConnectServer();

plc.Write("DB1.DBW2", (short)1234);
var read = plc.ReadInt16("DB1.DBW2");            // 3.0 起返回 DeviceResult<short>，不是 short
if (read.IsSuccess) Console.WriteLine(read.Content);
else                Console.WriteLine($"{read.Kind}: {read.Message}");
```

> 上面**故意不检查** `ConnectServer()` 的返回值，只为把重点放在"驱动能直接用"；
> 生产代码请像 [DriverOnly](./samples/DriverOnly) 一样先 `var conn = plc.ConnectServer();`
> 检查 `conn.IsSuccess`。没接 PLC 时读操作会返回 `NotConnected`（可判别失败），不是抛异常、也不是静默 0。

- **不需要** `ZL.IotEngine`；
- 没有 `DriverFactory` / 舰队编排（`IotFleet`）/ 后台持续重连 / 缓存 / 批量合并，这些由你的程序自己管；
- S7 / Modbus / Omron / 三菱 MC 四种协议、bool/short/int/float/string 示例：
  **[DriverOnly](./samples/DriverOnly)** ⭐


> [!] **版本要求：3.0.0 起（当前 3.1.0）**（2026-12-11）
>
> 本节及以下涉及 `ReadArray` / `WriteArray` / `WriteBytes` / `WriteString` 的示例，
> **都已在 3.0.0 起提供**（`ZL.IotDriver` 依赖的 `ZL.IotAbstraction` 同步升级）：
>
> | 用到的 API | 2.3.0 及以前 | **3.1.0（当前）** |
> |---|---|---|
> | `IPlcDevice.WriteBytes` / `WriteString`（同步）| ❌ 不存在（只能写 `Write(addr, byte[])`）| ✅ 契约成员 |
> | `ReadArray<T>` / `WriteArray<T>` 扩展 | ❌ 在 `ZL.IotEngine.Orchestration` ⇒ 只装 Driver **拿不到** | ✅ 在 `ZL.IotAbstraction.Orchestration` |
> | `WriteString`（`StringKind` 5 参）| ⚠️ `ZL.IotEngine` 里的扩展方法（靠接口分派 + 兜底）| ✅ 契约成员，不支持的格式明确 `Fail` |
>
> 历史：2.4.0 发布前，本示例工程无法编译（它演示的就是新 API），
> 当时可退回 `git checkout c70e657`（只含 2.3.0 可用的示例）。

### 数组 / 原始字节块 / 字符串（**契约收归后的版本**起）

```csharp
using ZL.IotAbstraction.Abstractions;   // IPlcDevice 契约
using ZL.IotAbstraction.Orchestration;  // ReadArray / WriteArray（泛型扩展，最容易漏的 using）
using ZL.IotAbstraction.Tag;            // StringKind

IPlcDevice plc = new MitsubishiMcDriver(MitsubishiVersion.Qna_3E, "127.0.0.1", 32000);
plc.ConnectServer();

// (1) 数组读写：端序由驱动的 EndianConverter 处理，调用方不用管
plc.WriteArray("D100", new[] { 1, 2, 3, 4 });       // 泛型扩展
var ints = plc.ReadArray<int>("D100", 4);
await plc.WriteAsync("M0", new[] { true, false });  // 契约自带的 bool[] 重载

// (2) 读一大块原始字节 -> 按自己的协议自己解析
var raw = plc.ReadBytes("D200", 24);                // length 恒为字节
var total = (raw.Content[4] << 24) | (raw.Content[5] << 16)
          | (raw.Content[6] << 8)  |  raw.Content[7];

// (3) 契约成员（契约收归后）：接口变量直接可用，不需要额外 using
plc.WriteBytes("D200", payload);                                     // 同步字节块写
plc.WriteString("D300", "HELLO", StringKind.Raw, 8, Encoding.ASCII); // 格式化字符串写
```

> **`WriteBytes` / `WriteString` 已是 `IPlcDevice` 的契约成员**（契约收归后的版本起；
> 本文按 **3.1.0** 表述，**版本号以实际发布为准**）。
> 2.3.0 及以前：`WriteString` 是**扩展方法**，且在 **`ZL.IotEngine/Orchestration/`** 里⇒ 只装 Driver 时**拿不到**（必须额外引 `ZL.IotEngine` 并 `using ZL.IotEngine.Orchestration;`）；它内部还按能力接口分派、未实现时走兜底，
> 而**同步 `WriteBytes` 根本不在契约里**（只能写 `Write(addr, byte[])`）⇒ 接口变量上 `plc.WriteBytes(...)` **编译不过**。
> 现在两者都是契约成员 ⇒ 任意实现 `IPlcDevice` 的驱动都提供，**不支持的格式会明确返回 `Fail` 并说明原因**（不会静默按 Raw 写出）。
>
> 能力差异是**显式**的（按协议事实，不是遗漏）：Modbus 无字符串类型 ⇒ 只支持 `Raw`；
> AB 的 STRING 是结构体类型 ⇒ 只支持 `Raw`；S7 原生有 STRING/WSTRING ⇒ `S7String`/`S7WString`/`Raw` 都支持。
> 完整矩阵见 ZL.PlcBase 的 `docs/748` 第 8 节。

完整可运行示例（数组 / 字节块自解析 / 字符串，全部走 `IPlcDevice`）：

```bash
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol arrays
```

→ **[ArrayAndRawExample.cs](./samples/DriverOnly/ArrayAndRawExample.cs)**

### 大场景：5000 工位 × 30 字节 = 150 KB，整块读 + 站位映射

```bash
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk
# 规模可调：-- --protocol bulk --stations 2000 --block-bytes 240 --base-word 1000
```

**⚠️ 先纠正一个常见误解：150 KB「一次读回来」是做不到的，原因有两层**

| 层 | 硬约束 | 后果 |
|---|---|---|
| **契约** | `ReadBytes(address, **ushort** length)` ⇒ 单次 **≤ 65535 字节** | 150 KB **至少要 3 次** |
| **协议** | Modbus TCP：**125 寄存器 = 250 字节/次**（`count > 125` 直接拒）| 150 KB 在 Modbus 上 **≥ 600 次** |
| **设备地址空间**<br/>（**协议相关**）| **单区型**（MC 的 D 区）≈ D32767（64 KB）<br/>**多块型**（S7 的 DB）每块 ≤ 64 KB、块数不限 | MC：75,000 字 ⇒ **单区装不下**<br/>S7：**5 个 DB 即装下**（见「四点六」）|

> 实测（本仓仿真器 `melsec-mc`）：**1000 工位(30 KB) ✅ / 2000 工位(60 KB) ✅ / 2200 工位(66 KB) ❌**
> 第 264 块起报 `4031 起始设备号+点数过长` / `C056 起始设备号超出可设范围`。
>
> ⇒ **对「单区型」PLC（如三菱 MC）：正确解法是「拆到多个设备区/多台 PLC」**（按产线/工段分段），
> 而不是找一个"能一次读 150 KB"的 API —— **没有这样的 API，也不该有**。

**推荐做法（示例即按此实现）**：把区域切成 **N 个"块标签"**（≤ 协议/地址空间上限），
逐块 `ReadBytes` → **`for` 循环按 30 字节切站位 → 映射到自己的类**。

实测（2000 工位 / 240 B/块）：**250 块**，读耗时 **27 ms（≈2.1 MB/s）**、写 **128 ms**，**2000 个站位全部映射正确**。

> **为什么不把这件事做进 Engine**：`ReadBlockBuilder` 已经会按协议上限自动合并相邻标签；
> 而「30 字节 → 业务类」是**业务 schema**（字段/字节序/缩放/位域每个项目都不同）⇒ 属**应用层**。
> **顶层设计与实测数据**（三层约束、块经济性 13× 压缩、周期预算、决策矩阵）见 `ZL.PlcBase` 的 **`docs/749`**。

→ **[BulkStationMapExample.cs](./samples/DriverOnly/BulkStationMapExample.cs)** ⭐

**西门子 S7-1500 版**（同一场景的另一条线 —— **项目选西门子的原因就在这里**）：

```bash
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start   # 默认放行任意 DB
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk-s7   # 默认 5000 工位 / 5 个 DB
```

- **每 DB ≤ 64 KB**（标准/非优化 DB，绝对地址 `DBn.DBBx` 的要求），但 **DB 可以有多个** ⇒ **同一台 PLC 内**用 5 个 DB 装下 150 KB
- **布局**：每 DB 1000 工位 = 30,000 字节 ⇒ 5000 工位 = DB100..DB104
- **S7 驱动自动按 PDU 分片**（`MaxReadLength = PDU − 28`）⇒ 调用方直接请求 30,000 字节，**不用手工切块**（与 MC 版不同）
- 实测：写 1 DB 190 ms、读 1 DB + 映射 **11–16 ms**、1000 站位校验 **全部正确**
- ✅ **已实测：仿真器支持多 DB** —— 5000 工位 / 5 个 DB / 146 KB 全部通过（写 130 ms、读+映射 **43 ms**、5000 站位全对）
- ⚠️ 真实的两条坑：① `--allow s7=db:100,110` 是**列表**、`db:100-104` 才是**范围**（不在白名单的 DB：写静默成功、读回全 0）；② 绝对地址只能读**标准（非优化）DB**

→ **[BulkStationMapS7Example.cs](./samples/DriverOnly/BulkStationMapS7Example.cs)** ⭐

---

## 核心功能 → 看哪个示例

| 核心功能 | 一句话说明 | 示例 |
| --- | --- | --- |
| **地址合并批量读取** | 几百个点位自动合并成几个请求，采集周期才压得下来 | **[BatchRead](./samples/BatchRead)** ⭐ |
| **坏点隔离 / 恢复** | 一个坏点，拖不垮整块采集 | [BadPointIsolation](./samples/BadPointIsolation) |
| **变化上报** | 值变了才回调你，不用自己轮询比对 | [Events](./samples/Events) |
| **采集最小闭环** | 连上 → 读到值 → 写进去 → 读回一致 | [QuickStart](./samples/QuickStart) |
| **多协议接入** | 换 Modbus 只改三样东西 | [Modbus](./samples/Modbus) |
| **字符串读写** | 中文 PLC 最容易踩的 4 个坑（编码/S7 头/容量/代码页）| **[StringIO](./samples/StringIO)** ⭐ |
| **数组批量** | 一次搬一批；数组读的跨 TFM 差异 | [ArrayIO](./samples/ArrayIO) |
| **多设备编排** | 一台坏了不拖垮其他 | [MultiDevice](./samples/MultiDevice) |
| **高级编排** | 业务壳 / 可判别读 / 诊断 / 运行时增删设备 | **[Advanced](./samples/Advanced)** ⭐ |
| **OPC UA 客户端** | PLC/仿真器是 OPC UA Server 时，按 NodeId 采集 | **[OpcUaClient](./samples/OpcUaClient)** ⭐ |
| **OPC UA 网关** | 普通协议采集后，统一以 OPC UA 对外发放（ZL.IotHub.Server） | **[OpcUaServer](./samples/OpcUaServer)** ⭐ |
| **只装驱动包** | 不引入引擎，直接 `new` 驱动读写 S7/Modbus/Omron/三菱 MC | **[DriverOnly](./samples/DriverOnly)** ⭐ |

---

## ⚠️ 从 ZL.IotHub 升级（2026-11-07）

`ZL.IotHub` 已**冻结停发**，拆成两个包 —— **必须同时引用**：

```bash
dotnet add package ZL.IotEngine    # 编排内核（地址合并/批量采集/事件）
dotnet add package ZL.IotDriver    # 64 个协议驱动（独立插件包）
```

| 旧 | 新 |
| --- | --- |
| `using ZL.IotHub;` + `using ZL.IotHub.Core;` | `using ZL.IotEngine.Orchestration;` |
| `using ZL.IotHub.Notifications;` | `using ZL.IotEngine.Notifications;` |
| `using ZL.Tag;` | `using ZL.IotAbstraction.Tag;` |

> 🔴 **只装 `ZL.IotEngine`**（没装驱动包）时，`IotDevice.Open` 会抛这句：
> `配置错误：不支持的协议 'siemens-s7'。请检查 Protocol 拼写，或确认对应插件已加载。`
> —— 别怀疑拼写：这时协议表是空的（**设计如此**）。
> 修法：`dotnet add package ZL.IotDriver`（两个包必须同时引用）。

**另两处行为差异**（都是刻意设计 ✓）：

| 项 | 说明 |
| --- | --- |
| **写入需显式授权** | 点表要写入必须配 `AccessMode = AccessMode.ReadWrite`（默认只读 ✗）|
| **GB2312 编码** | .NET 8 默认**不带**代码页；宿主需注册 `CodePagesEncodingProvider` 后 `Encoding.GetEncoding(936)` 才可用。示例默认用 UTF-8（跨 TFM 确定） |

---

## 目标框架（TFM）

`ZL.IotEngine` / `ZL.IotDriver` **同时提供 4 个 TFM**，按你的项目自动选最合适的：

| 你的项目 | 用哪个 TFM | 说明 |
| --- | --- | --- |
| **.NET Framework 4.8（WinForm 主力）** | `net48` | ✅ 完整支持；串口协议用框架自带 `System.IO.Ports` |
| .NET 8 / 10 | `net8.0` / `net10.0` | ✅ 推荐；串口走 `System.IO.Ports` NuGet 包 |
| 老框架 / 库项目 | `netstandard2.0` | ✅ 最低公约数 |

> ✅ **本仓示例已改为多目标 `net8.0;net48`** ✓ —— 全部示例源码在 net48 下**编译 0 error** ✓
> ⚠️ **例外**：`OpcUaServer` 单目标 `net8.0`（`ZL.IotHub.Server` 只提供 net8.0 / net10.0）。
> 运行它时仍然显式带 `-f net8.0`，与其它示例命令保持一致 ✓
> ⚠️ `net48` 只能在 **Windows** 上运行（Linux/macOS 无 .NET Framework 运行时 ✗）
> ```bash
> # Windows 上跑 net48 版本（WinForm 同款运行时）
> dotnet run --project samples/QuickStart/QuickStart.csproj -f net48
> # 其它平台跑 net8.0
> dotnet run --project samples/QuickStart/QuickStart.csproj -f net8.0
> ```

---

## 写入点位必须显式授权

```csharp
new TagItem {
    Id = "COUNT", Address = "DB1.DBW2", DataTypeCode = "short",
    AccessMode = AccessMode.ReadWrite,   // ← 不写就**只读**，写入会失败
}
```

> 🔴 默认 `AccessMode` 是**只读** ✓ —— 这是刻意的安全设计（防止误写 PLC）✓
> 报错信息会明确提示：`标签为只读模式，无法写入: COUNT`。

---

## 判断「点位值是否可信」必须用**质量码**

> ✅ **版本边界**：本文早期（2026-11-07）记录的"断网后 `IsConnected` 恒 `true`"缺陷
> **已在 2.2.20 修复**（断网 ⇒ 隔离清空计划 ⇒ 明确标记断开；重连后自动恢复）。
> **示例当前版本：3.1.0** ⇒ 用本仓构建的直接受益 ✓；仍 pin 2.2.19 的项目请升级。
> 以下实测记录保留，作为「为什么 2.2.19 上必须用质量码」的依据 ✓。

实测（2026-11-07，杀仿真器进程模拟断网，观察 60 秒）：

| 指标 | 断网后（2.2.19） | 可信？ |
| --- | --- | --- |
| `device.IsConnected` | **始终 `true`** | 不可信 |
| `device.ConnectionState.IsConnected` | **始终 `true`** | 不可信 |
| `device.ConnectionState.IsOperational` | **始终 `true`** | 不可信 |
| `device.ConnectionState.SuccessRate` | 卡住不动 | 不可信 |
| **点位缓存的质量码** | **`Bad`** | **唯一可信** |

**当前版本的正确做法**（`localCache` 已是内部字段，不再对调用方开放）：

```csharp
using var dev = IotDevice.Open(config);

// ① 在 A 层门面上直接取"值 + 质量 + 时间戳"（读的是后台采集缓存，不产生 PLC IO）
if (dev.TryGetCached<short>("COUNT", out var value, out var quality, out var stamp)
    && quality == TagQuality.Good)
{
    Console.WriteLine($"COUNT={value} @ {stamp:HH:mm:ss}（可信）");
}

// ② 只拿到 TagValue 时（诊断/看板场景）
var tv = dev.Diagnostics.GetCachedTagValue("COUNT");
var online = tv != null && tv.Quality == TagQuality.Good;

// ③ 需要"实时穿透"而不是缓存时，用可判别读
var r = dev.Read<short>("COUNT");
if (!r.IsSuccess) { /* 通信失败，按 Kind 处理 */ }
else if (r.Content == 0) { /* 设备真的报了 0 */ }
```

> 为什么不能用 `IsConnected` 替代：见上表——2.2.19 上它恒 `true`；
> 即便在 3.0（已修），`IsConnected` 回答的是"链路通不通"，
> 而"这个点位的值可不可信"只有质量码能回答（例如点位被隔离、读回校验失败）。
>
> ⚠️ **不要用 `ReadOrDefault<T>` 做在线判断**：它失败时返回 `default(T)`，
> 对 `bool` 就是 `false`，与"设备真的停机"无法区分。
> 心跳连续失败 5 次也只进 `Suspect` 态，而 `IsConnected` **包含 Suspect** ⇒ 仍是 `true`。

### 📌 版本边界（重要）

| 版本 | `IsConnected` 可信吗 | 建议 |
| --- | --- | --- |
| **2.2.19 及更早** | ❌ **不可信**（断网后永远 `true`） | **必须用质量码** ✓ |
| **2.2.20 及以后** | ✅ 已修复（断网 5 秒内变 `false`） | 两者都可用；质量码更精细 ✓ |

> **修复内容**：主仓已在 `DeviceRoot` 的计划重建出口补上判定 ——
> **计划被隔离清空且存在隔离点 ⇒ 标记断开**。
> 实测：断网 **5 秒内** `IsConnected=false` / 状态「已断开」；恢复后自动回到「已连接」且隔离清零 ✓
>
> ⚠️ 但**质量码仍然是更精细的指标** ✓ —— 它反映**每个点位**的可信度，
> 而 `IsConnected` 只反映**设备级**通断 ✓。做"单点坏值告警"仍应看质量码 ✓。

---

## 字符串写入：编码必须显式指定

```csharp
// 跨 TFM 确定：用 UTF-8（S7 STRING 按字节写；中文 12 字节，容量 20 足够）
var enc = Encoding.UTF8;
// 只用驱动时：驱动本身实现 IPlcDevice ⇒ IPlcDevice dev = plc;
// 用引擎门面时：device.Raw 就是底层 IPlcDevice。
IPlcDevice dev = device.Raw;
await dev.WriteStringAsync("DB1.DBB10", "中文", StringKind.S7String, 20, enc);

// 若 PLC 侧固定 GB2312：宿主先注册代码页，再 GetEncoding(936)
// Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
// var enc936 = Encoding.GetEncoding(936);
```

| 坑 | 说明 |
| --- | --- |
| **`Encoding.Default` 随「运行时 + 系统区域」变化** | 它不是常量 ✗：<br>· **.NET 8/10** ⇒ **始终 UTF-8**（65001）✓【本机实测 ✓】<br>· **.NET Framework（真 Windows）** ⇒ **系统 ANSI 代码页**（中文 Windows = **936**；英文 = **1252**）⚠️【本机无真 Framework，**未实测** ✗，按 .NET 文档说明 ✓】<br>· **mono（本机实测）** ⇒ **UTF-8**（65001）✗ —— 与真 Framework **不同** ✓<br>⇒ **同一份源码在不同客户环境写出不同字节** ✗ ⇒ 必须**显式传编码** ✓ |
| **`Encoding.GetEncoding(936)` 在 .NET 8 默认不可用** | .NET 8 不再内置代码页；宿主需 `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`（中文现场按需）✓ |
| **`maxLength` 不能传 -1** | S7 会去读 PLC 头字段的真实容量；容量不足会明确报错（**这是正确保护**）✓ |
| **`ReadString` 返回值含 S7 的 2 字节头** | 回读校验时必须跳过前 2 字节（`Byte0=最大长度, Byte1=实际长度`）✓ |

---

## 5 分钟跑通

### ① 先看核心价值（**不需要 PLC / 仿真器**）

```bash
cd samples/BatchRead
dotnet run -f net8.0
```

你会看到：

```
【2】采集计划（核心）
      点位总数    : 300
      合并后块数  : 6
      请求数减少  : 98.00%
      ⇒ 原来要 300 次请求，现在约 6 次
```

### ② 再跑最小闭环（需要仿真器）

```bash
dotnet tool install -g PlcSimulator.Cli     # 一次性
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start
```

另开一个窗口：

```bash
cd samples/QuickStart
dotnet run -f net8.0
```

> ⚠️ **多目标示例必须带 `-f`**（本仓示例是 `net8.0;net48`）✓
> 不写会报 `Your project targets multiple frameworks` ✗
> （Windows 上想看 WinForm 同款运行时：`dotnet run -f net48`）

---

## Linux / 容器：license 指纹报错怎么办

在部分 Linux 容器 / GitHub Actions runner 上运行示例会报：

```
ZL.License.LicenseException: Linux 机器指纹采集失败，无法继续授权流程。
 ---> System.UnauthorizedAccessException: Access to the path '/sys/class/dmi/id/product_uuid' is denied.
```

原因：`ZL.License` 的 Linux 分支发现 `/sys/class/dmi/id/product_uuid` 存在就去读，但该文件在容器里通常是 root-only。
这不是授权绕过，只是容器环境的文件权限问题。二选一：

```bash
# ① 放开读权限（推荐；能读到真实 product_uuid）
sudo chmod a+r /sys/class/dmi/id/product_uuid

# ② sysfs 不允许 chmod 时：用空文件覆盖，让指纹回退到 /etc/machine-id
sudo mount --bind /dev/null /sys/class/dmi/id/product_uuid
```

> 公开仓 CI 就是这么处理的（见 `.github/workflows/build.yml` 的 `Prepare Linux license fingerprint`）。
> 真实生产环境若使用容器，建议在镜像/宿主机层面保证 `/etc/machine-id` 可读，并评估指纹来源是否符合授权策略。

---

## 换个端口 / 换个设备

设备 IP / 端口 / 点表都在示例目录的 XML（或 JSON）里，**改文件后重跑即可**：

```bash
# 例如 QuickStart
# 用编辑器打开 samples/QuickStart/quickstart.xml，改 DeviceIp / Port / <TagItem>
cd samples/QuickStart && dotnet run -f net8.0
```

想用另一份配置：

```bash
dotnet run -f net8.0 -- --config ./我的设备.xml
```

---

## 免费额度与授权

- **免费版：≤ 10 台设备、协议全开**，可直接用于生产验证
- **超过 10 台**：需正式设备授权（一次性设备授权码）
- **授权咨询：微信 `qwdingyu`**

---

## 3.1.0 同步记录（2026-12-11）

- 示例统一升级到 **3.1.0**（`IotEngineVersion` / `IotServerVersion` 单一真源；无内联版本号）。
- nuget.org 实证：发布清单 13 个包中 **12 个 3.1.0 在线**；**`ZL.PFLite 3.1.0` 仍缺失**（索引最新 2.4.0），本示例仓不引用 PFLite，不受影响。
- 产物同源：`ZL.License` / `ZL.IotEngine` / `ZL.IotHub.Testing` 的 **SHA256 与 NuGet 3.1.0 完全一致**，ProductVersion=`3.1.0+644ee491`；`ZL.License` nuspec **System.Management=0**。
- 全解决方案构建 **0 warning / 0 error**；GettingStarted 三 TFM 各 10 场景 **rc=0**。
- **WinForm UI 线程死锁已实测消除**：最小 WinForm 直接同步 `IotDevice.Open`（不包 Task.Run），net8.0-windows **118ms**、net48 **258ms**，均 `IsConnected=True/readOk=True`（15 秒看门狗未触发）。
- L-5 修复进包：连接失败三段式、只读写 `ArgumentError/Config/Config.TagReadOnly`、转换失败中文、Modbus 非法地址 `AddressError/Config/Modbus.AddressUnresolved` + 可用区说明。
- 实跑通过：QuickStart（写 12345 读回一致）、DriverOnly S7/Modbus/Omron/Melsec 四协议、OpcUaClient（仿真器写 42.5 读回）、OpcUaServer（health 3.1.0、REST 写 66.5 verify、OPC UA 读回 66.5）。
- 仍未验证：Linux/macOS 指纹真机（本机无 Docker/WSL/macOS，见主仓 `docs/842` L-1）。
- 高 DPI：net8.0-windows `SetHighDpiMode(PerMonitorV2)` + net48 `app.manifest`；
  目标窗口实测两者 `GetWindowDpiAwarenessContext=2`（DPI-Aware）、DPI=120（125%）。

---

## 3.0.0 同步记录（2026-12-11）

- 全部示例引用升级到 **3.0.0**（`PackageReference`；`IotEngineVersion` / `IotServerVersion` 单一真源）。
- `net8.0` + `net48` 全解决方案构建（`--no-incremental`）：**0 warning / 0 error**，12 个示例全绿。
- 3.0 破坏性变更（已按新 API 改写 6 个示例）：
  | 已删除 | 3.0 替代 | 改动示例 |
  |---|---|---|
  | `DeviceBase.Read<T>` / `DevicePro.Read<T>` | `ReadResult<T>`（可判别）/ `ReadOrDefault<T>`（显式允许缺省） | QuickStart、Modbus、BadPointIsolation |
  | `readPlan` 字段 | `GetReadPlanSnapshot()`（只读 DTO 快照，同口径） | BatchRead |
  | `MultiDeviceOrchestrator` | `IotFleet.Open(...)` + `StartAsync/StopAsync/Health/AddDeviceAsync` | MultiDevice、Advanced |
  | `DeviceManager.*`（静态按 ID 寻址） | 舰队实例 `fleet.ReadAsync/WriteAsync/GetDeviceRoot<T>` | MultiDevice、Advanced |
  | `TryGetValueResult<T>` | `TryGetCached<T>`（带质量码+时间戳） | Advanced |
  | OPC UA 类型留在 `ZL.IotEngine` | 新增 `ZL.IotEngine.OpcUa`（P2-14，3.0 拆包） | OpcUaClient、OpcUaServer 无需改代码 |
- 实测通过（真起 PLC 仿真器，非仅编译）：
  QuickStart（写 12345 读回一致）、Modbus（线圈/寄存器双向）、BadPointIsolation（好点照常采，质量码 Good）、
  BatchRead（300 点 → 6 块，连接后重规划 6→3，3 点写入读回一致）、
  MultiDevice（4 台：3 成功 + 1 台故意配错端口，不拖垮其余，退出码 0）、
  Advanced（业务壳 / 可判别读 / 缓存质量码 / 诊断 / 运行时增删 ADV-02 / TryStart 拒绝 / 优雅停止，全流程跑通）。
- 未改代码即通过的示例：StringIO、ArrayIO、Events、DriverOnly、OpcUaClient、OpcUaServer。

---

## 2.4.1 同步记录（2026-12-05）

- 全部示例引用升级到 **2.4.1**（`PackageReference`；`IotEngineVersion` / `IotServerVersion` 单一真源）。
- `net8.0` + `net48` 全解决方案构建：**0 warning / 0 error**。
- 实测通过：QuickStart、StringIO、ArrayIO、BatchRead、Events、Modbus、DriverOnly（S7/Modbus/Omron/Melsec）、
  OpcUaClient、OpcUaServer（health + REST `batch-write?verify=true` + OPC UA 读回 `Setpoint=66.5`）。
- 2.4.0 的 `ZL.IotHub.Server` 包因混淆清空参数名，Minimal API 启动即崩；
  **2.4.1 已将 Server 退出混淆**（与 2.3.0 实际产物形态一致），根因见主仓 `docs/802`。

---

## 环境

| 项 | 说明 |
| --- | --- |
| .NET | 8.0 及以上（产品本身支持 `netstandard2.0` / `net48` / `net8.0` / `net10.0`）|
| 端口 | macOS/Linux 上 < 1024 的端口需要 root，示例统一用 31002 这类大端口 |
| 产品包 | [`ZL.IotEngine`](https://www.nuget.org/packages/ZL.IotEngine) / [`ZL.IotDriver`](https://www.nuget.org/packages/ZL.IotDriver) / [`ZL.IotHub.Server`](https://www.nuget.org/packages/ZL.IotHub.Server) **3.1.0** |
| 许可 | 见 [LICENSE](./LICENSE) |
