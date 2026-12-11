# GettingStarted —— 从这里开始

> 一句话：**不需要 PLC、不需要仿真器**，点开就有一个窗口，左边选场景、右边看结果。

---

## 跑

```bash
cd samples/GettingStarted
dotnet run -f net8.0-windows        # Windows：图形引导页
```

Linux / CI / 无界面环境：

```bash
dotnet run -f net8.0                # 自动以 headless 跑全部场景
dotnet run -f net8.0 -- --headless 01   # 只跑标题含 "01" 的场景
dotnet run -f net8.0 -- --help          # 列出全部场景
```

---

## 你会看到

```
01 Hello：连接 / 写 / 读回
已打开设备，点表 1 个点位
写入 12345 → 读回 12345
✅ 一致：地址 / 类型 / 端序都对

02 批量合并：300 点 → 几个块
点位总数    : 300
合并后块数  : 3
请求数减少  : 99.00%

03 坏点隔离：一个坏点不拖垮整块
隔离点数：1
  🔴 BAD_1 已被隔离，不再拖慢采集
  ✅ GOOD_1   值=0   质量=Good
  ✅ GOOD_2   值=0   质量=Good
✅ 坏点被隔离，好点照常采
```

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
| 换成真实 Siemens / Modbus / 三菱… | `Scenarios/HelloScenario.cs` 顶部注释，改两行配置 |
| 多点位采集、批量合并调优 | `Scenarios/BatchReadScenario.cs` |
| 坏点隔离 / 质量码 / 诊断 | `Scenarios/BadPointScenario.cs` |
| 多台设备统一启停、健康表 | `samples/MultiDevice` |
| 业务壳、运行时增删设备、诊断报告 | `samples/Advanced` |
| 只装驱动不装引擎 | `samples/DriverOnly` |
| OPC UA 客户端 / 服务端 | `samples/OpcUaClient` / `samples/OpcUaServer` |

---

## 加一个新场景（不需要新建工程）

1. 在 `Scenarios/` 下实现 `IScenario`（`Title` / `Description` / `RequiresRealDevice` / `RunAsync`）；
2. 在 `Program.cs` 的 `ScenarioCatalog.All` 里加一行。

图形界面会自动多出一个按钮，`--headless` 也会自动带上它——两处都不用改。
