# DriverOnly · 只装 `ZL.IotDriver` 的最小快速入门

> **一句话：不引入引擎，不学编排，只装一个驱动包，直接连 PLC 读写。**
> 已实测：S7 / Modbus TCP / Omron FINS / 三菱 MC 四种协议，读写回读全部一致。

## 60 秒最短路径（复制粘贴即可）

> 以下命令均在**仓库根目录**执行；项目同时编译 net8.0 / net48 ⇒ **必须带 `-f net8.0`**
> （不带会报 `Your project targets multiple frameworks`）。

```bash
# 0) 装仿真器（只做一次）
dotnet tool install -g PlcSimulator.Cli --version 2.2.14

# 1) 窗口 1：起 S7 仿真器
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start

# 2) 窗口 2：跑示例
git clone https://github.com/qwdingyu/ZL.IotHubDemo.git
cd ZL.IotHubDemo
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol s7
```

看到这一行就成功了：

```text
  ✅ S7 读/写/回读一致
```

适合这些场景：

- 你已经有自己的调度器、线程池、数据库、日志、重连逻辑；
- 你只想“拿一个驱动，`ConnectServer()` 之后读写地址”；
- 你不想引入 `ZL.IotEngine` 的 `DriverFactory` / `DeviceManager` / 生命周期管理。

```bash
# 在你自己的项目目录里执行
dotnet add package ZL.IotDriver --version 2.3.0
```

**不需要** `ZL.IotEngine`。

---

## 〇、前置条件

| 项 | 要求 | 说明 |
|---|---|---|
| .NET SDK | 8.0 或更高 | 示例目标框架 `net8.0`（同时可编译 `net48`） |
| PLC 或仿真器 | 二选一 | 没有真机时用 `PlcSimulator.Cli`，见下 |
| 网络 | 能访问 PLC 的 IP + 端口 | 真机请先把防火墙/端口放通 |

安装仿真器（可选）：

```bash
dotnet tool install -g PlcSimulator.Cli --version 2.2.14
plcsim --help
```

> 若提示 `plcsim: command not found`，把工具目录加进 PATH 后重开终端：
>
> ```bash
> # macOS / Linux（zsh/bash）
> export PATH="$PATH:$HOME/.dotnet/tools"
> # Windows PowerShell
> $env:PATH += ";$env:USERPROFILE\.dotnet\tools"
> ```
>
> 已有真机可以跳过这步，直接看第三节「真机怎么改」。

---

## 一、30 秒跑通（S7 示例）

```bash
# 窗口 1：起仿真器
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start

# 窗口 2：跑示例
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol s7
```

输出：

```text
[S7] 连接 127.0.0.1:31002（S7-1200）
  ✅ 已连接（SiemensS7Driver）

[S7 读] RUN=True COUNT=32767 TOTAL=1212747584 TEMP=NaN TEXT=''
[S7 写] RUN=false:True RUN=true:True COUNT=True TOTAL=True TEMP=True TEXT=True
[S7 回读] RUN(false→False, true→True) COUNT=1234 TOTAL=123456 TEMP=42.5 TEXT='HELLO'
  ✅ S7 读/写/回读一致
```

最小骨架（**只有 4 步**：new → Connect → Read/Write → Close）：

```csharp
using System.Text;
using ZL.IotAbstraction.Tag;
using ZL.IotDriver.Siemens;

using var plc = new SiemensS7Driver(
    SiemensCpuType.S7_1200, "127.0.0.1", 31002, rack: 0, slot: 1);

var c = plc.ConnectServer();
if (!c.IsSuccess) { Console.WriteLine(c.Message); return; }

// 读
var run   = plc.ReadBool("DB1.DBX0.0");
var count = plc.ReadInt16("DB1.DBW2");
var total = plc.ReadInt32("DB1.DBD4");
var temp  = plc.ReadFloat("DB1.DBD8");
var text  = plc.ReadS7String("DB1.DBB20", Encoding.UTF8);

// 写
plc.Write("DB1.DBX0.0", false);   // bool 双向验证：先 false 再 true
var runOff = plc.ReadBool("DB1.DBX0.0");
plc.Write("DB1.DBX0.0", true);
var runOn = plc.ReadBool("DB1.DBX0.0");
plc.Write("DB1.DBW2", (short)1234);
plc.Write("DB1.DBD4", 123456);
plc.Write("DB1.DBD8", 42.5f);
plc.WriteString("DB1.DBB20", "HELLO", StringKind.S7String, 20, Encoding.UTF8);
```

> 所有 API 都返回 `DeviceResult` / `DeviceResult<T>`：
> 先看 `IsSuccess`，再取 `Content` 或 `Message`。**不要**用异常做正常错误处理。

---

## 二、四种协议，一张表

| 协议 | 驱动类 | 仿真器端口 | 真机端口 | 地址示例 | 本示例覆盖类型 |
|---|---|---:|---:|---|---|
| Siemens S7 | `SiemensS7Driver` | 31002 | 102 | `DB1.DBX0.0` / `DB1.DBW2` / `DB1.DBD4` | bool / short / int / float / S7String |
| Modbus TCP | `ModbusTcpDriver` | 31502 | 502 | `HR0` / `HR1` / `HR3` / `HR10` | short / int / float / Raw string |
| Omron FINS/TCP | `OmronFinsDriver` | 9600 | 9600 | `D0.0` / `D1` / `D2` / `D4` / `D10` | bool / short / int / float / Raw string |
| Mitsubishi MC | `MitsubishiMcDriver` | 32000 | 5000（以设备为准） | `M0` / `D0` / `D1` / `D3` / `D10` | bool / short / int / float / Raw string |

运行：

```bash
# S7
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol s7

# Modbus TCP
plcsim --protocols modbus-tcp --ports modbus=31502 --headless --auto-start
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol modbus

# Omron FINS/TCP
plcsim --protocols fins-tcp --ports fins-tcp=9600 --headless --auto-start
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol omron

# Mitsubishi MC（Qna-3E 二进制）
plcsim --protocols melsec-mc --ports melsec-mc=32000 --headless --auto-start
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol melsec
```

> 四个示例的断言相同：**写进去 → 读回来 → 值必须相等**。
> 只要有一个不一致，程序返回非 0 退出码，可直接接进 CI。

---

## 三、真机怎么改

示例里的 IP 和端口全部是命令行参数，**不用改代码**：

```bash
dotnet run --project samples/DriverOnly -f net8.0 -- \
  --protocol s7 --ip 192.168.1.10 --port 102
```

各协议的构造参数：

| 协议 | 构造写法 | 关键参数 |
|---|---|---|
| S7-1200 / S7-1500 | `new SiemensS7Driver(SiemensCpuType.S7_1200, ip, 102, rack: 0, slot: 1)` | CPU 在 TIA 里的机架/槽位；连不上时试 `slot: 0` |
| S7-300 | `new SiemensS7Driver(SiemensCpuType.S7_300, ip, 102)` | 驱动按型号自动用机架 0 / 槽 2；不用显式传 |
| S7-200 SMART | `new SiemensS7Driver(SiemensCpuType.S7_200Smart, ip, 102)` | 字符串布局由驱动自动切换为 SMART 布局 |
| Modbus TCP | `new ModbusTcpDriver(ip, 502, stationNumber: 1, addressing: ModbusAddressingMode.Raw, defaultArea: "HR")` | 站号；Raw / Modicon 二选一 |
| Omron FINS/TCP | `new OmronFinsDriver(ip, 9600)` | 节点号默认自动协商 |
| Mitsubishi MC | `new MitsubishiMcDriver(MitsubishiVersion.Qna_3E, ip, 5000)` | 老设备用 `A_1E`；端口以设备侧设定为准 |

> **S7 连不上**的常见原因：① 没开 PUT/GET 或未允许外部访问；② rack/slot 不对（表现为握手超时）；
> ③ 端口不是 102。驱动不会把「TSAP 配错」翻译成明确错误，只表现为超时 —— 先查这两项。

---

## 四、只装 Driver 时，字符串怎么写？

**契约收归后（本文按 2.4.0 表述，以实际发布为准）**：`WriteString` 是 `IPlcDevice` 的**契约成员**（同步 + 异步）⇒ **任何驱动都提供**，
不再有"这个驱动有没有"的问题，只剩"**这个驱动支持哪些 `StringKind`**"。

| 驱动 | 字符串读 | 字符串写（`WriteString` 支持的格式） |
|---|---|---|
| `SiemensS7Driver` | `ReadS7String(...)` | `S7String` / `S7WString` / `S7SmartString` / `S7SmartWString` / `Raw` |
| `S7PlusDeviceAdapter`（OSS 线） | `ReadString(...)`（**Raw**）<br/>`ReadS7String(...)` / `ReadS7WString(...)`（**带前导头**） | `S7String` / `S7WString` / `Raw`（`maxLength` **必须显式给**） |
| `ModbusTcpDriver` | `ReadString(...)` | **仅 `Raw`**（Modbus 无字符串类型） |
| `OmronFinsDriver` | `ReadString(...)` | **仅 `Raw`**（其余格式 `Fail` 并说明） |
| `MitsubishiMcDriver` | `ReadString(...)` | **仅 `Raw`**（其余格式 `Fail` 并说明） |
| `AbDeviceAdapter`（OSS 线） | `ReadString(...)` | **仅 `Raw`**（AB 的 STRING 是结构体类型，见下） |

> **不支持的格式会明确失败**（消息里点名该格式并给指引），**不会静默按 Raw 写出** ——
> 后者会让你在 PLC 里看到错误数据却毫无提示。这是 2026-11-22 收归契约时一并钉住的（有测试）。
>
> 2.3.0 及以前的历史：`WriteString` 是 `ZL.IotAbstraction` 里的**扩展方法**
> （2.3.0 里它在 **`ZL.IotEngine/Orchestration/`** ⇒ 只装 Driver 时**根本拿不到**，必须额外引 `ZL.IotEngine` 并 `using ZL.IotEngine.Orchestration;`；11-20 的源码才搬到 `ZL.IotAbstraction`。它内部按能力接口分派、未实现时走兜底），
> 且**同步 `WriteBytes` 不在契约里** ⇒ 接口变量上 `plc.WriteBytes(...)` 编译不过。
> 这两点现在都已修正。

Omron / 三菱 字符串写示例：

```csharp
var payload = new byte[8];                       // 字段 8 字节
Encoding.ASCII.GetBytes("HELLO").CopyTo(payload, 0);
plc.WriteBytes("D10", payload);

var text = plc.ReadString("D10", 8, Encoding.ASCII);
```

> 字段宽度必须由调用方保证：`WriteBytes` 只写你给的字节数，不会自动补零到字段末尾。
> 想让剩余字节为 0，就像上面一样先 `new byte[8]`（默认全 0）再拷内容。

> [!] **读 S7 布局必须用专用方法**：契约的 `ReadString(address, size, encoding)` **没有 `kind` 参数**
> ⇒ 它只按 **Raw** 解释、**不认识 S7 的 2/4 字节前导头**。所以 `WriteString(..., S7String, ...)` 写进去后，
> 要用 **`ReadS7String(...)`**（WSTRING 用 `ReadS7WString(...)`）读回；用 `ReadString` 读会拿到带头的垃圾串。
>
> 这与 `SiemensS7Driver` 的行为**一致**（它也有独立的 `ReadS7String`/`ReadS7WString`）。

字符串布局与编码的完整对照见：[`STRING.md`](./STRING.md)
（`Raw` / `S7String` / `S7WString` / SMART 两种布局，以及 net8 与 net48 的编码差异）。

---

> [!][!] **版本要求（2026-11-22 起，很重要）**
>
> 本节及以下涉及 `ReadArray` / `WriteArray` / `WriteBytes` / `WriteString` 的示例，
> **都需要"下一版本"的包**（`ZL.IotDriver` 里的 `ZL.IotAbstraction` 依赖会一并升级）：
>
> | 用到的 API | 在 **已发布的 2.3.0** 里 | 在**下一版本** |
> |---|---|---|
> | `IPlcDevice.WriteBytes` / `WriteString`（同步）| ❌ **不存在**（只能写 `Write(addr, byte[])`）| ✅ 契约成员 |
> | `ReadArray<T>` / `WriteArray<T>` 扩展 | ❌ **在 `ZL.IotEngine.Orchestration`** ⇒ 只装 Driver **拿不到** | ✅ 已搬到 `ZL.IotAbstraction.Orchestration` |
> | `WriteString`（`StringKind` 5 参）| ⚠️ 是 `ZL.IotEngine` 里的**扩展方法**（靠接口分派 + 兜底）| ✅ 契约成员，不支持的格式明确 `Fail` |
>
> ⇒ **所以：在"下一版本"发布前，本示例工程无法编译**（这是**刻意的** —— 它演示的就是新 API）。
> **发布前想跑**：用最后一个可编译提交 ——
> ```bash
> git checkout c70e657      # 该提交只含 2.3.0 可用的示例
> dotnet run --project samples/DriverOnly -f net8.0 -- --protocol s7
> ```
> **发布后**：把 `Directory.Build.props` 的 `IotEngineVersion` 升到新版即可，无需改代码。

---

## 四点五、大场景：5000 工位 × 30 字节 = 150 KB（整块读 + 站位映射）

```bash
# 仿真器 D 区 ≈ D32767（64 KB）⇒ 单区最多 ~2184 工位 ⇒ 用 1000 / 2000 两种规模验证流程
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk --stations 1000   # 30 KB / 137 块
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk --stations 2000   # 60 KB / 250 块（默认）

# 5000 工位（150 KB）会**预检拒绝**并给三条真机解法（D 区装不下，与引擎无关）
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk --stations 5000

# 参数：--block-bytes（默认 240）--base-word（默认 1000）--force（无视预检看原始报错）
```

**三层硬约束（按从紧到松）**

| 层 | 约束 | 150 KB 的含义 |
|---|---|---|
| 契约 | `ReadBytes(address, ushort length)` ⇒ 单次 ≤ **65535 字节** | 至少 **3 次** |
| 协议 | Modbus TCP：**125 寄存器 = 250 字节/次**；S7 受 PDU；MC 受点数 | Modbus 上 **≥ 600 次** |
| **设备地址空间** | 多数 PLC 的 D 区 ≈ **D32767**（64 KB） | **75,000 字 ⇒ 单区装不下** |

**实测边界（仿真器 `melsec-mc`，240 B/块，基址 D1000）**

| 工位 | 字节 | 最高字地址 | 结果 |
|---:|---:|---:|---|
| 1000 | 30 KB | D16,000 | 全过 |
| 2000 | 60 KB | D31,000 | **全过**（250 块，读 27 ms ≈ 2.1 MB/s）|
| 2200 | 66 KB | D34,000 | ❌ 11 块失败 |
| 5000 | 150 KB | D76,000 | ❌ 361 块失败（`4031` / `C056`）|

> **⇒ 对「单区型」PLC（三菱 MC）：正解是「拆到多个设备区 / 多台 PLC」**（按产线、工段分段），
> **但西门子 S7-1500 是「多块型」（DB 数量不受限）⇒ 同一台 PLC 内 5 个 DB 就装下 150 KB**，详见下方「四点六」✅
> 而不是去找"能一次读 150 KB"的 API —— 契约、协议、地址空间**三层都不允许**。

**示例做了什么**（每 30 字节的站位结构故意含位域/浮点/计数/条码，覆盖真机典型形态）：

1. 按 `--block-bytes` 分块 **写** 150 KB（块起点落在**字边界**，偶数校验）
2. 按同样块大小分块 **读**
3. **`for` 循环把每 30 字节映射成 `StationRecord`**（含大端 int16/uint32、IEEE754 float、位域、ASCII 去尾零）
4. **逐站位比对**证明"分块读 + 映射"没有切错位
5. **预检**：若 `基址 + 总字数` 超出设备 D 区上界 ⇒ **明确拒绝并给三条真机解法**（可 `--force` 看原始报错）

---

## 四点六、大场景 · **西门子 S7-1500**（同一场景的另一条线）

> **为什么这个场景选西门子**：三菱 MC 的 **D 区是一块固定空间**（多数型号 ≤ D32767 ⇒ 64 KB）⇒ 150 KB **单区装不下**；
> 而 S7-1500 的 **DB 可以有多个**：**每个标准 DB ≤ 64 KB**，但 **DB 数量不受"单区"限制**
> ⇒ **同一台 PLC 内**用 5 个 DB 就装下 150 KB。

```bash
# 仿真器（注意 --allow 放行 DB 号；`db:100-104` 是【范围】，`db:100,110` 是【列表】）
plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start   # 默认放行任意 DB，无需 --allow

# 单 DB（推荐：仿真器上就用这个规模验证链路）
dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk-s7   # 默认 5000 工位 / 5 个 DB
```

**DB 布局（每 DB 1000 工位 = 30,000 字节，远小于 64 KB）**

| DB | 工位 | 字节 |
|---|---|---:|
| DB100 | 0..999 | 30,000 |
| DB101 | 1000..1999 | 30,000 |
| DB102 | 2000..2999 | 30,000 |
| DB103 | 3000..3999 | 30,000 |
| DB104 | 4000..4999 | 30,000 |

换算：`工位 s ⇒ db = 100 + s/1000 ；offset = (s%1000) * 30`

**与 MC 版最大的实现差异**：S7 驱动 **内部自动按 PDU 分片**
（`SiemensS7Driver.ReadBytes` 里 `chunkSize = Min(remaining, MaxReadLength)`，`MaxReadLength = PDU − 28`）
⇒ **调用方直接请求 30,000 字节即可，不必手工切块** ⇒ 示例比 MC 版短得多。

**实测（仿真器 PDU=480 ⇒ 452 B/片，约 67 片/DB）**

| 项 | 结果 |
|---|---|
| 写 1 个 DB（30,000 字节）| 190 ms（≈154 KB/s）|
| 读 1 个 DB + 30 字节映射 | **11–16 ms**（≈1.8–2.5 MB/s）|
| 1000 个站位校验 | ✅ **全部正确** |

> [!] **已实测：仿真器完全支持多 DB** —— 5000 工位 / **5 个 DB** / 146 KB 一次跑通，
> 写 130 ms、读+映射 **43 ms（≈3.3 MB/s）**、**5000 个站位全部校验正确**。
> （我一度误判为"仿真器只保留第一个 DB"，实际是**本示例自己的 `blockOffset` 用错了**：它要**绝对字节偏移**，
>  传 0 会让第 2 个 DB 起的编码循环一次都不执行 ⇒ 写进去的是全 0。**已修正**。）

> [!] **两条真实存在的坑**（都实测过）：
> 1. **`--allow` 是可选的白名单**（默认放行任意 DB；只有做"负面对照"才需要）：
>    语法 `db:100,110` 是**列表**（{100,110}）、`db:100-104` 才是**范围**；
>    **一旦设了白名单，不在其中的 DB：写会"静默成功"、读回全 0**（第一次就是这样被误导的）
> 2. **绝对地址 `DBn.DBBx` 只能读标准（非优化）DB** ⇒ PLC 侧必须关闭"优化的块访问"

> [!] 另注意：**绝对地址 `DBn.DBBx` 只能读标准（非优化）DB** ⇒ PLC 侧必须**关闭"优化的块访问"**。

---

## 五、只装 Driver vs 加 Engine

| 能力 | 只装 `ZL.IotDriver` | 加 `ZL.IotEngine` |
|---|---|---|
| 直接 `new` 驱动、Connect/Read/Write | ✅ | ✅ |
| 驱动自动选择（`DriverFactory`） | ❌ | ✅ |
| 设备单例 / 按 ID 寻址（`DeviceManager`） | ❌ | ✅ |
| 自动重连 / 心跳 / 后台采集 | ❌ 自己写（S7 驱动仅在检测到未连接时尝试**重连一次**） | ✅ 后台持续重连 |
| 地址合并 / 批量读取 | ❌ | ✅ |
| 缓存 / 质量码 / 隔离区 | ❌ | ✅ |
| OPC UA / REST / SignalR | ❌ | ✅（Server） |

> **只装 Driver 不是“残缺版”**：它是“驱动库”定位，适合已有框架的团队。
> 需要编排/缓存/批量/多设备管理时，再加 `ZL.IotEngine`。
>
> 驱动包只依赖 `ZL.IotAbstraction`，不会把整个引擎拖进来。
> 授权链路是 `ZL.IotDriver → ZL.IotAbstraction → ZL.License`。IO 通道有 L2 检查、写操作有 L3 门禁；
> **Trial 态无时长限制、不限协议、可读写**（产品策略），正常试用不会被拦。
> 正式授权按 `ZL.License` 的 license 文件配置。
>
> **多线程可以共享一个实例**：驱动内部有 IO 锁，并发调用会**串行执行**
> （实测：4 线程 × 200 次读写，800 次操作 0 错误）。
> 但串行意味着吞吐 = 单请求耗时 × 次数 ⇒ 要并发提吞吐请上 `ZL.IotEngine` 的批量/多设备编排。

---

## 六、类型速查

| 类型 | S7 | Modbus | Omron | Mitsubishi |
|---|---|---|---|---|
| `bool` | `ReadBool("DB1.DBX0.0")` | 见下方地址说明 | `ReadBool("D0.0")` | `ReadBool("M0")` |
| `short` | `ReadInt16("DB1.DBW2")` | `ReadInt16("HR0")` | `ReadInt16("D1")` | `ReadInt16("D0")` |
| `int` | `ReadInt32("DB1.DBD4")` | `ReadInt32("HR1")` | `ReadInt32("D2")` | `ReadInt32("D1")` |
| `float` | `ReadFloat("DB1.DBD8")` | `ReadFloat("HR3")` | `ReadFloat("D4")` | `ReadFloat("D3")` |
| `string` | `ReadS7String(...)` | `ReadString(..., Encoding.ASCII)` | `ReadString(..., Encoding.ASCII)` | `ReadString(..., Encoding.ASCII)` |

写入用同名 `Write` 重载：

```csharp
plc.Write(address, bool);
plc.Write(address, short);
plc.Write(address, int);
plc.Write(address, float);
plc.Write(address, byte[]);
```

> **`int` / `float` 占 2 个寄存器或 2 个字**。
> 所以 S7 用 `DBW2`（short）之后，下一个 `int` 要从 `DBD4` 开始；
> Modbus 用 `HR0`（short）之后，下一个 `int` 从 `HR1` 开始（占 HR1+HR2），
> 再下一个 `float` 从 `HR3` 开始。示例里的地址就是这样排的。

---

## 七、地址写法（**这一节请务必看**）

| 协议 | 写法 | 注意 |
|---|---|---|
| S7 | `DB1.DBX0.0`（位）/ `DB1.DBW2`（字）/ `DB1.DBD4`（双字） | 数据类型与地址宽度必须匹配 |
| S7 其它区 | `M0.0` / `I0.0` / `Q0.0` / `V0` | `E0.0`/`A0.0` 是德文兼容写法 |
| Modbus（Raw） | `HR0` / `IR0`；裸数字按 `defaultArea` | **0 基**，数字即 PDU 地址；推荐新人用这个 |
| Modbus（Modicon） | `40001`（保持寄存器）/ `30001`（输入寄存器） | **1 基归一**：`40001` = 保持寄存器偏移 0 |
| Modbus 线圈 | 裸数字 `0` / `1` / `2` | **0 基**，读写实测一致 |
| Omron FINS | `D0.0`（位）/ `D1`（字）/ `D2`（双字） | `D` 区按字；位用 `.0` |
| Mitsubishi MC | `M0`（位）/ `D0`（字）/ `D1`（双字） | 前缀齐全：`D/M/W/X/Y/L/B/F/V/S/R/ZR`… |

> ⚠️ **NuGet 2.3.0 的 Modbus 5 位线圈地址（`00001` / `00002`）不要用于 `ReadBool`。**
> 实测：`Write("00001", true)` 落到**线圈偏移 0**（写路径做了一基归一），
> 而 `ReadBool("00001")` 读**线圈偏移 1**（位读路径未做一基归一）⇒ 写 A 点、读 B 点。
> **源码已修复**（`a5f0a3f`），但 **2.3.0 包仍是旧行为**。
> 在 2.3.0 上请改用**裸数字 `0` / `1`（0 基）**，位读写就一致；
> 下个版本发布后，`00001` 与 `0` 会指向同一线圈。
>
> ⚠️ 另外，2.3.0 的 `ReadBool` 对 **`1xxxx`（离散输入 DI）**也走 FC1：
> `ReadBool("10001")` 实际读的是**线圈 10001**，不是 DI 0。
> 源码已修复（DI 走 FC2），包未发。
> 2.3.0 上读 DI 请用 `ReadBytesInArea`（**实测可用**）：
>
> ```csharp
> var di = plc.ReadBytesInArea("DI", 0, 1);      // 1 字节 = 8 位
> bool di0 = di.IsSuccess && (di.Content[0] & 1) != 0;
> ```
>
> 实测（2.3.0）：线圈 0=true 时，`ReadBytesInArea("C",0,1)` = `01`、
> `ReadBytesInArea("DI",0,1)` = `00` ⇒ 两个区确实分开。
>
> 📌 **读位区请用 `ReadBool` / `ReadBitsAsync`**；`ReadBytes` 是给寄存器/字节块用的。
> NuGet 2.3.0 的 Modbus TCP 对「位区 + `ReadBytes`」有长度换算缺陷（源码已修复、包未发），
> 表现为「返回 N 字节，与请求的 M 字节不符」。
>
> ⚠️ **位区地址不要用 `WriteBytes` / `Write(short/int/float)`。**
> 实测：`WriteBytes("00001", ...)` 返回**成功**，但写的是**保持寄存器 0**，不是线圈 0。
> 位区请用 `Write(address, bool)` 或 `WriteAsync(address, bool[])`。
> （这是已知行为，属于「调用方用错 API」；是否改为明确拒绝待产品裁定。）
>
> ⚠️ **DI 地址（`1xxxx`）是只读的，不要写。**
> 实测：`Write("10001", true)` 返回成功，但实际写的是**线圈 0**（DI 没变）。
> 源码未改（待产品裁定）；请勿对 `1xxxx` 调用任何写 API。

---

## 八、常见错误

| 现象 | 原因 | 处理 |
|---|---|---|
| `Your project targets multiple frameworks` | 项目同时编译 `net8.0` / `net48`，`dotnet run` 没指定框架 | 命令加 `-f net8.0` |
| `plcsim: command not found` | dotnet tool 目录不在 `PATH` | `export PATH="$PATH:$HOME/.dotnet/tools"` 后重开终端 |
| `port already in use`（plcsim 启动时） | 端口被上次残留的仿真器占用 | 换端口（如 `s7=31102`）并同步改示例 `--port 31102`；或用 `lsof -nP -iTCP:31002 -sTCP:LISTEN` 找到并结束占用进程 |
| `连接失败：Connection refused` | 仿真器没起 / 端口不对 | 先确认 `plcsim` 那一行还在跑 |
| `地址解析失败: HR0` | 用了 Raw 前缀，但驱动是默认的 Modicon 模式 | 构造时传 `addressing: ModbusAddressingMode.Raw, defaultArea: "HR"`；或改用 `40001` |
| S7 一直超时 | rack/slot 不对，或 PLC 未允许外部访问 | 试 `slot: 0`；在 TIA 里确认槽位并允许 PUT/GET |
| `S7 WSTRING 容量…` | `Length` 按**字符数**，不是字节数 | WSTRING 的 `Length` 填字符数（见 [STRING.md](./STRING.md)） |
| `授权失效：通信被拒绝` | 授权/免费版策略不允许该协议 | 配好授权文件；或先确认协议在免费白名单内 |
| `XxxDriver 未连接` | 上次操作失败后连接被关闭 | 调 `ConnectServer()` 重连；只装 Driver 时**没有后台持续重连**（S7 驱动只会尝试一次） |
| 读回的 float 是 `NaN` | 该地址从未写过值（PLC 里是随机/初值） | 先写一次再读，或忽略首帧 |
| 中文写成 `?` | 用了 `Encoding.ASCII` | 改 `Encoding.UTF8`；或用 WSTRING |

---

## 九、其它协议怎么办

本示例端到端实测了四种。`ZL.IotDriver` 覆盖 **64 个协议描述符**，常见族包括：

| 类别 | 协议 |
|---|---|
| 西门子 | S7、PPI、Fetch/Write |
| 三菱 | MC（3E/A-1E）、FX Links |
| 欧姆龙 | FINS（TCP/UDP）、HostLink |
| 罗克韦尔 | CIP、PCCC |
| Modbus | TCP / UDP / RTU / ASCII / RTU-over-TCP |
| 楼宇/仪表 | BACnet、KNX、M-Bus、DLMS、DALI、MTConnect、DNP3 |
| 其它 | Keyence、LS、Fuji、Panasonic、Inovance、Xinje、Beckhoff ADS 等 |

驱动类的**命名空间和构造参数各不相同**，但都实现 `IPlcDevice`，用法同构：

```text
new 驱动 → ConnectServer() → ReadXxx() / Write() → ConnectClose()
```

> 本示例只对四种协议做了端到端实测；其它协议的地址格式与构造参数
> 以对应驱动类的 XML 注释为准，不要直接套用本示例的地址。

---

## 十、下一步

- 想直接用完整采集引擎（自动重连/缓存/批量/事件） → [`../QuickStart`](../QuickStart)
- 想看地址合并 300 → 6 → [`../BatchRead`](../BatchRead)
- 想看字符串布局与编码 → [`STRING.md`](./STRING.md)
- 想看 OPC UA 双向 → [`../OpcUaClient`](../OpcUaClient) / [`../OpcUaServer`](../OpcUaServer)
- 回到 [仓库首页](../../README.md) 按推荐顺序看

---

## 十一、口径

- 本文所有“实测”均指 **macOS + PlcSimulator 2.2.14 + ZL.IotDriver 2.3.0**；
- 真机行为可能与仿真器不同，**以真机为准**；
- 示例只做「最小可跑通」，不含生产级重连/限流/熔断；这些由调用方或 `ZL.IotEngine` 提供。
