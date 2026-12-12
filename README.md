# ZL.IotEngine 示例

**ZL.IotEngine 是面向 .NET 的工业 PLC 数据采集运行时。**
一句话：**它让"把几百个点位采回来"这件事变得又快又稳。**

本仓库是官方示例，全部使用 **NuGet 3.1.0**（`PackageReference`，无 `ProjectReference`）；
版本单一真源是根目录 [`Directory.Build.props`](./Directory.Build.props)，clone 后 `dotnet restore` 即可。

---

## 第一次来：先跑 GettingStarted

```bash
dotnet run --project samples/GettingStarted -f net8.0-windows
```

老工控机（无 .NET 8 桌面运行时）把 `-f net8.0-windows` 换成 `-f net48`；
Linux / CI 先构建再运行：

```bash
dotnet build samples/GettingStarted/GettingStarted.csproj -f net8.0 -p:EnableWindowsTargeting=true
dotnet run --project samples/GettingStarted -f net8.0 --no-build -- --headless
```

- **左侧 11 个场景按钮**，右侧**上交互、下日志**；
- **01–10 零外部依赖**（进程内 VirtualPlc，不用 PLC/仿真器），11 演示从虚拟切真机；
- 上方**点表工作台**可看值/质量/时间、写入并自动读回比对，也可打开真实 XML/JSON 配置；
- 已适配高 DPI；`MainForm` / `TagWorkbenchControl` 均为标准 `Designer.cs`，设计器可直接打开。

> 只想先看"它凭什么快"？跑 `GettingStarted --headless 02`：300 点 → 3 块，请求数减少 99%。

---

## 八个工程，各司其职

| 工程 | 适合谁 | 核心价值 |
|---|---|---|
| **[GettingStarted](./samples/GettingStarted)** ⭐ | 第一次接触类库的客户 | 一个窗口跑完 hello / 批量 / 坏点 / 配置 / 舰队 / 诊断 / 事件 / 字符串 / 数组 / 进场前自检 / 真机；附可复用点表工作台 |
| **[StringIO](./samples/StringIO)** | 被中文/编码/S7 STRING 折磨过的现场 | 真实 S7 STRING 写读、容量、2 字节头、GBK/UTF-8 跨 TFM 差异 |
| **[BatchRead](./samples/BatchRead)** | 做性能调优/验收的集成商 | `--live` 连接后重规划、`--record-bytes`、`--max-block-size`，附 5000×30 字节实测表 |
| **[Modbus](./samples/Modbus)** | Modbus 现场 | 线圈/寄存器同址不同区、站号、寻址模式、地址写法 |
| **[Advanced](./samples/Advanced)** | 交付/运维阶段 | 业务壳 `GetDeviceRoot<T>`、`TryRead`、`DataCollected`、`Overrun`、`TryStart`（分级写队列等进阶 API 见样本 README） |
| **[DriverOnly](./samples/DriverOnly)** | 已有自己的调度/存储/重连框架 | 只装 `ZL.IotDriver`，直接 `new` 驱动读写 S7/Modbus/Omron/三菱；含数组/字节块/5000 工位白皮书示例 |
| **[OpcUaClient](./samples/OpcUaClient)** | PLC 本身就是 OPC UA Server | 按 NodeId 采集/写入；与 S7/Modbus 同一个 `IotDevice` 门面 |
| **[OpcUaServer](./samples/OpcUaServer)** | 需要给 SCADA/MES 统一出口 | 普通协议采集 → OPC UA / REST / SignalR 三出口，含初值播种与写审计 |

---

## 核心功能 → 去哪看

| 你想做什么 | 看哪里 |
|---|---|
| 连上 → 读 → 写 → 读回 | GettingStarted `01 Hello` |
| 看地址合并/块规划 | GettingStarted `02`；调优看 [BatchRead](./samples/BatchRead) |
| 坏点隔离、好点照常 | GettingStarted `03` |
| 改配置不改代码 | GettingStarted `04`；工作台"打开配置…" |
| 多设备统一启停/健康/故障隔离 | GettingStarted `05`（内存舰队 + JSON 文件舰队） |
| 质量码、诊断快照、运行时增删 | GettingStarted `06` |
| 进场前自检/验收报告 | GettingStarted `10`（`IotProbe`：离线校验 + 活体探测，默认只读） |
| 变化上报，替代全量轮询 | GettingStarted `07`（`Watch` + 全局 `PlcNotificationHub`） |
| 字符串/编码 | GettingStarted `08`（Raw/编码）；S7 STRING 看 [StringIO](./samples/StringIO) |
| 类型化数组/连续区域 | GettingStarted `09`（真实 `short[]` 与分片区域往返） |
| 接自己的真实 PLC | GettingStarted `11` + README「从虚拟切到真机」 |
| Modbus 地址/站号/双区 | [Modbus](./samples/Modbus) |
| 业务壳/Overrun/启动门禁 | [Advanced](./samples/Advanced) |
| 只装驱动，不装引擎 | [DriverOnly](./samples/DriverOnly) |
| OPC UA 两个方向 | [OpcUaClient](./samples/OpcUaClient) / [OpcUaServer](./samples/OpcUaServer) |

### 旧示例已并入 GettingStarted

| 旧工程 | 现在看这里 |
|---|---|
| QuickStart | `01 Hello` / `04 配置文件` / `11 真实设备` |
| BadPointIsolation | `03 坏点隔离`（确定性注入，比旧示例更可靠） |
| Events | `07 变化上报`（Watch 去重 + 全局 hub） |
| ArrayIO | `09 数组读写`（类型化数组 + 区域分片） |
| MultiDevice | `05 多设备舰队`（内存 + JSON 文件舰队/相对点表/日志回调） |

---

## 三件必须知道的事

1. **`Open` 成功 ≠ 已连接。** 配置错会抛异常；连不上设备不抛，实例会保留并后台重连。
   先看 `IsConnected` / `LastError`，再读写。
2. **写入必须显式授权。** 点表默认 `AccessMode=ReadOnly`；要写就配 `AccessMode="ReadWrite"`。
3. **失败必须可判别。** `Read<T>` 返回 `DeviceResult<T>`：先看 `IsSuccess`，再取 `Content`。
   不要用 `ReadOrDefault<T>` 的 `false/0` 做在线判断；HMI 展示用缓存时看**质量码 + 时间戳**。

```csharp
using var dev = IotDevice.Open(config);
var r = dev.Read<short>("COUNT");
if (r.IsSuccess) Console.WriteLine(r.Content);
else            Console.WriteLine($"{r.Kind}: {r.Message}");
```

---

## CI 离线点表校验

本仓提供可复用的 GitHub Actions workflow，调用已发布的 `ZL.IotHub.Tools.Probe 3.1.0` 做离线校验：

- 不连接 PLC、不写设备、不需要 secret；
- 校验失败默认让调用方 CI 失败；
- 可选上传 Markdown/JSON 报告；
- 仅接受仓库内相对路径，拒绝绝对路径、`..` 和反斜杠；
- 通过 `passed` 输出返回离线校验结果；需要收集失败结果时可设 `fail-on-error: false`，再由调用方断言。

在调用仓的 `.github/workflows/` 中放入：

```yaml
name: Validate device configuration

on:
  pull_request:
  workflow_dispatch:

jobs:
  probe:
    uses: qwdingyu/ZL.IotHubDemo/.github/workflows/probe-offline.yml@main
    with:
      config: configs/device.xml
      upload-report: true
      artifact-name: probe-report
```

完整示例见 [`samples/ProbeOffline/caller.yml`](./samples/ProbeOffline/caller.yml)。
本仓的 [`probe-offline-selfcheck.yml`](./.github/workflows/probe-offline-selfcheck.yml) 同时运行合法与非法配置：
合法配置必须返回 `passed=true`，非法配置必须以 `fail-on-error: false` 调用并返回 `passed=false`，任一项不符即让自检失败。
自检还会断言 `ran=true`：若探测步骤根本没执行（路径守卫退出 2、checkout 或 setup 失败），
`passed` 同样会是 `false`，仅凭它无法区分"配置有问题"与"工作流自己坏了"。

样例输入与输出可直接对比，不必先安装工具：

- [`samples/ProbeOffline/device.xml`](./samples/ProbeOffline/device.xml)：合法 S7 配置
- [`samples/ProbeOffline/invalid-device.xml`](./samples/ProbeOffline/invalid-device.xml)：未知 `DataTypeCode` 的非法配置
- [`samples/ProbeOffline/sample-report/`](./samples/ProbeOffline/sample-report/)：上述合法配置生成的 `report.md` 与 `report.json`

> 读样例 JSON 时注意：`--no-live`（纯离线）下顶层 `IsSuccess` 恒为 `false`，
> 因为该字段要求设备已连接。离线是否通过请看 `Offline.IsSuccess`，CLI 退出码也以它为准。
> 这不是缺陷，是刻意区分"离线点表可解析"与"设备连得上"。

报告默认脱敏，但 `--redact` 不处理 TagId、Address、DeviceId；对外 artifact 前仍需确认点表可以分享。

---

## 版本与目标框架

- 产品包当前 **3.1.0**；支持 `netstandard2.0` / `net48` / `net8.0` / `net10.0`。
- 本仓示例默认多目标 `net8.0;net48`；`OpcUaServer` 单目标 `net8.0`。
- `GettingStarted` 额外提供 `net8.0-windows`（WinForm）；`net8.0` 是无 GUI 的 headless 入口。
- `net48` 只能在 Windows 运行；Linux/macOS 用 `net8.0`。
- 多目标示例运行请显式带 `-f`，否则会报 `Your project targets multiple frameworks`。

---

## 授权

- 评估、开发与测试按许可使用；生产或商业用途需获得有效授权，具体以 [`LICENSE`](./LICENSE) 为准。
- 授权咨询：微信 `qwdingyu`。
- 每个工程自己的 README 都保留"跑 / 你会看到 / 关键代码 / 坑 / 下一步"，
  深挖的性能数据与协议语义放在对应样本，不再堆到根 README。
