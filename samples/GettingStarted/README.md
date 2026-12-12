# GettingStarted —— 从这里开始

> 一句话：**不需要 PLC、不需要仿真器**，点开就有一个窗口：左边选场景、上边动手读写、下边看输出。

---

## 跑

```bash
dotnet run --project samples/GettingStarted -f net8.0-windows
```

老工控机（无 .NET 8 桌面运行时）把 `-f net8.0-windows` 换成 `-f net48`；
Linux / CI 先构建再运行：

```bash
dotnet build samples/GettingStarted/GettingStarted.csproj -f net8.0 -p:EnableWindowsTargeting=true
dotnet run --project samples/GettingStarted -f net8.0 --no-build -- --headless
```

> **第一次来：先点左侧 `01 Hello`，再到右上交互区选 `COUNT`、改个值、点「写入并读回」。**

---

## 交互区（上方）：像 HMI 一样读写

窗口右侧**上交互、下日志**。交互区默认绑一台**独立的 virtual 演示设备**（5 个点：bool/short/int/float + 1 个只读），
和场景里的设备互不影响——**随便写，不用担心弄坏场景**。

三步就能体会"上位机操作 PLC"是什么感觉：

1. 在表里**选中一行**（例：`COUNT`）；
2. 在输入框里**改个值**（例：`777`）；
3. 点 **「写入并读回」** —— 状态行直接给结果：`✅ 写入 777 → 读回 777（一致）`。

| 元素 | 说明 |
|---|---|
| 当前值 / 质量 / 时间 | 读的是**后台采集缓存**，1 秒自动刷新（不产生 PLC IO） |
| 「穿透读」 | 对选中点做一次**实时读**（会产生一次 PLC IO），结果显示在状态行 |
| 只读点位 | 选中后输入框与写入按钮**自动禁用**（点表 `AccessMode` 决定） |
| 「打开配置…」 | 可加载**任意单设备 XML/JSON**（含真实 PLC）；连不上只显示原因，不崩 |
| 「用演示设备」 | 从真实配置一键切回 virtual 沙箱 |

> **换到你自己的项目只要一行**：
> ```csharp
> var dev = IotDevice.Open("你的设备.xml");
> workbench.Bind(dev, "产线 A");   // 点表/类型/只读全部自动识别
> ```
> 控件是 `TagWorkbenchControl.cs` + `TagWorkbenchControl.Designer.cs`（逻辑与布局分离，
> 纯 WinForms、无第三方依赖，Visual Studio 设计器可直接打开），不假设协议：
> virtual / S7 / Modbus / OPC UA 都用同一套标签语义。

---

## 你会看到

```
01 Hello：连接 / 写 / 读回
已打开设备，点表 1 个点位
写入 12345 → 读回 12345
✅ 一致：地址 / 类型 / 端序都对

02 批量合并：300 点 → 3 块
点位总数    : 300
合并后块数  : 3
请求数减少  : 99.00%

03 坏点隔离：好点照常
隔离点数：1
  🔴 BAD_1 已被隔离，不再拖慢采集
  ✅ GOOD_1   值=0   质量=Good
  ✅ GOOD_2   值=0   质量=Good
✅ 坏点被隔离，好点照常采

04 配置文件：改配置不改代码
装载结果：点表 2 个点位 —— COUNT、TEMP
✅ 从文件装载的设备可正常读写

05 多设备舰队：故障隔离
  ✅ PLC-01 连接成功 / 🔴 PLC-04 连接失败
✅ 3 台正常 + 1 台故障，故障未扩散

06 诊断与运维
  ReadAsync(不存在) = 成功=False 分类=ArgumentError
  TryGetCached(SETPOINT) = 值=42 质量=Good
✅ 可判别读 / 质量码 / 诊断快照 / 运行时增删 全部走通

07 变化上报：值变才通知
  两次相同值只通知 1 次（COUNTER=100），改值再通知 1 次（COUNTER=200）
✅ 写相同值不重复通知、写不同值才通知

08 字符串与编码
  坑 1：GBK(936) 在 .NET 8 上默认不可用
  坑 2：Encoding.Default 跨 TFM 不一致
✅ 编码一致时，写入与读回逐字符相同

09 数组与区域读写
✅ 8 个元素全部一致

10 进场前自检
✅ 进场前自检通过：离线校验 + 活体探测 2/2（全程未写设备）

11 接真实设备（未配置环境变量时）
未设置 ZL_DEMO_PROTOCOL ⇒ 本场景只做引导，不连接设备。
```

### 十一个场景各回答什么问题（01–10 零依赖，11 需真机）

| # | 场景 | 回答 |
|---|---|---|
| 01 | Hello | 最短的完整链路怎么写 |
| 02 | 批量合并 | 为什么快（300 点 → 3 块，99% 减少） |
| 03 | 坏点隔离 | 一个点位坏了怎么办 |
| 04 | 配置文件装载 | 怎么做到改配置不改代码 |
| 05 | 多设备舰队 | 几十台设备怎么统一管、一台坏了怎么办 |
| 06 | 诊断与运维 | 失败怎么定位、上线怎么取证 |
| 07 | 变化上报 | 怎么避免上位机全量轮询 |
| 08 | 字符串与编码 | 为什么读出来是乱码 |
| 09 | 数组读写 | 一段连续值怎么一次拿回 |
| 10 | 进场前自检 | 进场前怎么离线校验 + 活体探测（默认只读） |
| 11 | 接真实设备 | 从虚拟切到真机要改什么（环境变量配置，不改代码） |

---

## 最少要写多少代码

一个能跑通的完整程序（读 + 写 + 读回）**10 行**，没有一行是样板：

```csharp
using System;
using ZL.IotEngine.Orchestration;
using ZL.IotAbstraction.Tag;

var cfg = new DeviceConfig();
cfg.SetParam("DeviceId", "DEMO");
cfg.SetParam("Protocol", "virtual");                    // 换真实设备只改这一行 + IP/Port
cfg.SetParam("Tags", new[] { new TagItem {
    Id = "COUNT", Address = "D0", DataTypeCode = "short",
    AccessMode = AccessMode.ReadWrite } });             // 要写才配；不配即默认只读

using var dev = IotDevice.Open(cfg);
dev.Write("COUNT", (short)12345);
Console.WriteLine(dev.Read<short>("COUNT").Content);    // 12345
```

`TagItem` 的 `Enable` / `ScanRate` / `Length` 都有合理默认值，**不用写**。

### 三件必须知道的事（省掉半天调试）

1. **`Open` 成功 ≠ 已连接。**
   配置错（协议拼错、点表文件缺失）会**抛异常**；但"连不上设备"**不抛**——
   实例会保留并后台重连，原因在 `LastError`。所以：

   ```csharp
   using var dev = IotDevice.Open(cfg);
   if (!dev.IsConnected)
   {
       Console.WriteLine(dev.LastError);   // 会告诉你端点/协议/该查什么
       return;
   }
   ```

2. **要写的点位必须显式配 `AccessMode = ReadWrite`。**
   3.0 起默认只读（fail-safe）。不配就写会拿到 `ArgumentError`，
   错误信息会写明"点位是只读"。

3. **读失败要判 `IsSuccess`，别用 `ReadOrDefault` 做控制判断。**
   `ReadOrDefault` 失败时返回 `default`（`bool` 就是 `false`）——
   与"设备真的停机"无法区分。

---

## 关键代码

`01 Hello` 的全部核心逻辑（`Scenarios/HelloScenario.cs` 精简后）：

```csharp
var config = new DeviceConfig();
config.SetParam("DeviceId", "DEMO-01");
config.SetParam("Protocol", "virtual");          // 进程内虚拟 PLC，零外部依赖
config.SetParam("Tags", new List<TagItem> {
    new() { Id = "COUNT", Address = "D0", DataTypeCode = "short",
            AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
});

using var device = IotDevice.Open(config);
device.Write("COUNT", (short)12345);
var read = device.Read<short>("COUNT");          // DeviceResult<short>，失败带 Kind/Message
```

**换成真实设备只改两处**：`Protocol` 换成 `siemens-s7` / `modbus-tcp` 等，再补 `DeviceIp` / `Port` 与真实点表地址。

---

## 三个坑

1. **要写的点必须显式配 `AccessMode = ReadWrite`**
   默认是只读（fail-safe）。不配就写，会拿到 `ArgumentError`，不是"驱动坏了"。

2. **`Read<T>` 返回的是 `DeviceResult<T>`，不是裸值**
   必须看 `IsSuccess`。想"失败就取默认值"请显式用 `ReadOrDefault<T>`——
   名字写明了它会吞失败，别拿它做报警判断。

3. **`Protocol = "virtual"` 不能演示块合并**
   虚拟 PLC 的内存按地址字符串精确匹配，不支持"读一段连续字节"，
   所以它的协议描述符是 `isSingleValue: true` ⇒ 引擎**刻意不合并**。
   想学块合并看场景 `02`（它用 s7 的规划能力，不连网络）。

---

## 下一步

| 想做什么 | 看哪里 |
|---|---|
| 换成真实 Siemens / Modbus / 三菱… | `Scenarios/RealDeviceScenario.cs` + 下节「从虚拟切到真机」 |
| 多点位采集、批量合并调优 | `Scenarios/BatchReadScenario.cs` |
| 坏点隔离 / 质量码 | `Scenarios/BadPointScenario.cs` |
| 变化上报（替代全量轮询） | `Scenarios/EventsScenario.cs` |
| 字符串乱码排查 | `Scenarios/StringScenario.cs` |
| 数组/连续段读写 | `Scenarios/ArrayScenario.cs` |
| **进场前自检 / 验收报告** | `Scenarios/ProbeScenario.cs`（离线校验 + 活体探测，默认只读） |
| **接自己的真实 PLC** | 见下节「从虚拟切到真机」 |
| 诊断快照、运行时增删设备 | `Scenarios/DiagnosticsScenario.cs` |
| 多台设备统一启停、健康表 | `Scenarios/FleetScenario.cs`（含 JSON 文件舰队 / 相对 TagFilePath / LogCallback） |
| 业务壳、运行时增删设备、诊断报告 | `samples/Advanced` |
| 只装驱动不装引擎 | `samples/DriverOnly` |
| OPC UA 客户端 / 服务端 | `samples/OpcUaClient` / `samples/OpcUaServer` |

> 旧 `QuickStart` / `BadPointIsolation` / `Events` / `ArrayIO` / `MultiDevice` 已并入本工程；
> 映射关系见[根 README](../../README.md#旧示例已并入-gettingstarted)。

---

## 从虚拟切到真机

前面十个场景都用进程内虚拟 PLC。要连真机，**不用改代码**——场景 11 从环境变量读配置：

```bash
# Windows PowerShell
$env:ZL_DEMO_PROTOCOL="siemens-s7"     # 或 modbus-tcp / melsec-mc / omron-fins-tcp …
$env:ZL_DEMO_IP="192.0.2.10"
$env:ZL_DEMO_PORT="102"                # S7=102, Modbus TCP=502, 三菱 MC=5000
$env:ZL_DEMO_ADDRESS="DB1.DBW2"        # S7 例；Modbus 用 0（原生偏移）；三菱用 D100
$env:ZL_DEMO_TYPE="short"              # short / int / float / bool / string
$env:ZL_DEMO_WRITE="1"                 # 可选：做写读回自检
# 字符串额外：ZL_DEMO_LENGTH（字节，默认 32）/ ZL_DEMO_ENCODING（默认 UTF-8）
#              ZL_DEMO_STRING_KIND（默认 Raw；S7 用 S7String）

dotnet run --project samples/GettingStarted -f net8.0-windows -- --headless 11
```

连不上时 **不要猜**——看 `LastError`，它会给出端点、协议和该查的三件事。
想先验证代码路径，把 `Protocol` 改回 `virtual` 即可（场景 01）。

---

## 维护者说明（读代码前再看）

- **高 DPI**：net8.0-windows 用 `SetHighDpiMode(PerMonitorV2)`，net48 用标准 `app.manifest`；
  两个 TFM 在 125% 下实测均为 DPI-Aware，避免位图拉伸发虚。
- **线程**：本示例把设备打开/场景/写入放到线程池（`Task.Run`），日志用 `BeginInvoke` 回 UI。
  既避免首次初始化阻塞界面，也避免真实设备秒级超时卡界面。
- **设计器**：`MainForm` / `TagWorkbenchControl` 都是标准 `X.cs + X.Designer.cs`；
  非 WinForm 目标由 csproj 排除 UI 文件，Designer 不需要 `#if`。
- **代码量**：入门片段只有 10 行；场景文件额外包含日志/断言/CI 失败检测，
  不是要求客户照抄。GettingStarted 当前约 2.9k 行（含 Designer/注释），其中工作台约 940 行，
  公共入口只有 `Bind` / `UseSandbox` / `Unbind` / `OpenConfigAsync` / `ShowStatus` 几个方法。

---

## 加一个新场景（不需要新建工程）

1. 在 `Scenarios/` 下实现 `IScenario`（`Title` / `Description` / `RequiresRealDevice` / `RunAsync`）；
2. 在 `Program.cs` 的 `ScenarioCatalog.All` 里加一行。

图形界面会自动多出一个按钮，`--headless` 也会自动带上它——两处都不用改。
