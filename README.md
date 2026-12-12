# ZL.IotEngine 示例

**ZL.IotEngine 是面向 .NET 的工业 PLC 数据采集运行时。**
一句话：**它让"把几百个点位采回来"这件事变得又快又稳。**

本仓库是官方示例，全部使用 **NuGet 3.1.0**（`PackageReference`，无 `ProjectReference`）；
版本单一真源是根目录 [`Directory.Build.props`](./Directory.Build.props)，clone 后 `dotnet restore` 即可。

> 📚 **API 参考**：<https://qwdingyu.github.io/ZL.IotHubDemo/api/>（由产品 XML 注释生成）。

---

## 第一次来：先跑 GettingStarted

```bash
dotnet run --project samples/GettingStarted -f net8.0-windows
```

老工控机（无 .NET 8 桌面运行时）把 `-f net8.0-windows` 换成 `-f net48`；
Linux / CI 用 `dotnet run --project samples/GettingStarted -f net8.0 -- --headless`。

- **左侧 4 个选项卡、14 个场景**，右侧**上交互、下日志**；
- **01–10 零外部依赖**（进程内 VirtualPlc，不用 PLC/仿真器），11 演示从虚拟切真机，12–14 需外部仿真器；
- 上方**点表工作台**可看值/质量/时间、写入并自动读回比对，也可打开真实 XML/JSON 配置；
- 已适配高 DPI（net48 / net8 在 125% 下窗口几何一致）；`MainForm` / `TagWorkbenchControl` 均为标准 `Designer.cs`，设计器可直接打开。

> 只想先看"它凭什么快"？跑 `GettingStarted --headless 02`：300 点 → 3 块，请求数减少 99%。

---

## 七个工程，各司其职

| 工程 | 适合谁 | 核心价值 |
|---|---|---|
| **[GettingStarted](./samples/GettingStarted)** ⭐ | 第一次接触类库的客户 | 一个窗口跑完 hello / 批量 / 坏点 / 配置 / 舰队 / 诊断 / 事件 / 字符串 / 数组 / 进场前自检 / 真机 / 电表计量 / BACnet 楼控 / Modbus 实战；附可复用点表工作台 |
| **[StringIO](./samples/StringIO)** | 被中文/编码/S7 STRING 折磨过的现场 | 真实 S7 STRING 写读、容量、2 字节头、GBK/UTF-8 跨 TFM 差异 |
| **[BatchRead](./samples/BatchRead)** | 做性能调优/验收的集成商 | `--live` 连接后重规划、`--record-bytes`、`--max-block-size`，附 5000×30 字节实测表 |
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
| 电表计量（DL/T645：BCD / DI / 小数位） | GettingStarted `12`（需 TCP 2010 仿真器，只读） |
| 楼控 BACnet/IP（对象属性读写） | GettingStarted `13`（需 UDP 47808 仿真器） |
| Modbus 地址/站号/字序/异常码 | GettingStarted `14`（需 TCP 31502 仿真器） |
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
| Modbus | `14 Modbus 实战`（地址写法/40001/字序/异常码/站号，改走 `IotDevice.Open`） |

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

## 版本与目标框架

- 产品包当前 **3.1.0**；支持 `netstandard2.0` / `net48` / `net8.0` / `net10.0`。
- 本仓示例默认多目标 `net8.0;net48`；`OpcUaServer` 单目标 `net8.0`。
- `GettingStarted` 额外提供 `net8.0-windows`（WinForm）；`net8.0` 是无 GUI 的 headless 入口。
- `net48` 只能在 Windows 运行；Linux/macOS 用 `net8.0`。
- 多目标示例运行请显式带 `-f`，否则会报 `Your project targets multiple frameworks`。

---

## Linux / 容器的指纹权限

部分 Linux 容器 / GitHub runner 的 `/sys/class/dmi/id/product_uuid` 是 root-only，
`ZL.License` 读取时会抛 `UnauthorizedAccessException`。二选一：

```bash
sudo chmod a+r /sys/class/dmi/id/product_uuid
# 或：让该路径不可读，指纹回退到 /etc/machine-id
sudo mount --bind /dev/null /sys/class/dmi/id/product_uuid
```

公开仓 CI 已带该处理；这不是授权绕过，只是让容器能读到稳定机器标识。

---

## 授权与深入文档

- **免费版：≤10 台设备、协议全开**，可直接用于生产验证；超过 10 台需正式设备授权。
- 授权咨询：微信 `qwdingyu`。
- 门面选型：主仓 `docs/840`；815 规划与验收：`docs/815`；已知遗留：`docs/842`。
- 每个工程自己的 README 都保留"跑 / 你会看到 / 关键代码 / 坑 / 下一步"，
  深挖的性能数据与协议语义放在对应样本，不再堆到根 README。
