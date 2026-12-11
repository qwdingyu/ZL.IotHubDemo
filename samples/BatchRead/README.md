# BatchRead · 地址合并批量读取

**一句话：300 个点位，我们只发 6 次请求。**

采集周期压不下来，往往是因为**逐个点位读**。ZL.IotHub 会按地址间隙自动把点位
合并成少量读取块——这个示例把合并前后的对比直接打给你看。

> ⚡ **默认不需要 PLC / 仿真器，10 秒就能看到结果**。
> 想验证写入，再起仿真器加 `--live`。

## 跑（默认离线）

```bash
cd samples/BatchRead
dotnet run -f net8.0
```

## 你会看到

```
  设备 127.0.0.1:31002  点位数 300（内置生成）

【2】采集计划（核心）
      点位总数    : 300
      合并后块数  : 6
      请求数减少  : 98.00%
      ⇒ 原来要 300 次请求，现在约 6 次

  ✅ 规划完成：这一步不需要连接 PLC，点表对不对先在这里看。
```

## 实测块大小对块数的影响（2026-11-22 新增两个参数）

`BuildPlan()` 是**纯内存规划**，不需要连接 PLC ⇒ 可以直接拿它**量**引擎会规划出多少块。

```bash
# 复现"5000 工位 × 30 字节、每 DB 30,000 字节"的规模
dotnet run -f net8.0 -- --tags 5000 --record-bytes 30 --max-block-size 424
```

| 参数 | 默认 | 作用 |
|---|---|---|
| `--max-block-size N` | 0（= 沿用 `batchread.xml`/引擎默认 **220**）| 覆盖 `MaxBlockSize`（单位：**字节**，引擎上限 **1000**）|
| `--record-bytes N` | 0（= 原来的 float 标签）| >0 时生成 **N 字节**的 `byte[]` 记录标签（`DB1.DBB{i*N}`）|

**实测结果**（5000 个 30 字节标签，`MaxGap=200`、`MinEfficiency=40` 默认）：

| `--max-block-size` | 合并后块数 | 每块字节 | 驱动内分片（`MaxReadLength=424`）| **总请求** |
|---:|---:|---:|---:|---:|
| 220 | **715** | ≤220 | 1 | 715 |
| **424** | **358** | ≤420 | 1 | **358** ← 最优 |
| 452 | **334** | ≤450 | **2**（450>424）| **668** ✗ 翻倍 |

> ⇒ 块数不是"越少越好"：**452 的块数最少（334），但请求数最多（668）** —— 因为每块超了 `MaxReadLength` 会被驱动**再切一刀**。
> 详见 `ZL.PlcBase` 的 `docs/754` §二。

## 验证写读（可选，需要仿真器）

```bash
# 另开一个窗口
plcsim --protocols siemens-s7 --ports s7=31002 --headless --stay-alive --auto-start

# 本窗口
dotnet run -f net8.0 -- --live
```

追加输出：

```
【3】连接 127.0.0.1:31002
      已连接（NativeUnifiedDriver）

【4】写入 3 个已知值 → 读回验证
      TAG_0000 (DB1.DBD0) 写 1.5 → 实时读回 1.5  ✅
      TAG_0001 (DB1.DBD4) 写 12.5 → 实时读回 12.5  ✅
      TAG_0002 (DB1.DBD8) 写 100.25 → 实时读回 100.25  ✅
```

## 换成你自己的设备/点表（不用重新编译）

设备 IP/端口在 [`batchread.xml`](./batchread.xml)：

```xml
<Device DeviceId="BATCH-DEMO" Protocol="siemens-s7"
        DeviceIp="127.0.0.1" Port="31002" Rack="0" Slot="1">
  <!-- 想用自己的点表，就在这里写 <TagItem> -->
</Device>
```

- 默认不写 `<TagItem>`：示例生成 300 个连续 float（`DB1.DBD0` 起）演示地址合并；
- 写上 `<TagItem>`（由 `TagKit` 解析，与生产点表同一套）后，示例改用你的点表：

```xml
<TagItem Id="TEMP"  Address="DB1.DBD0" DataTypeCode="float" TagType="M" AccessMode="ReadWrite" />
<TagItem Id="COUNT" Address="DB1.DBW4" DataTypeCode="short" TagType="M" />
```

```bash
dotnet run -f net8.0 -- --config ./我的点表.xml
```

点位数也可以调（仅在未提供 `<TagItem>` 时生效）：

```bash
dotnet run -f net8.0 -- --tags 1000
```

## 这个数字对现场意味着什么

- 写入点位必须显式 `AccessMode = AccessMode.ReadWrite`（默认只读，fail-safe）；
- **请求次数**从 300 → 6：同样的采集周期，网络往返次数下降 98%；
- **PLC 负载**同步下降：每次请求的协议开销、连接/队列争用都省掉；
- 点表越"连续"，收益越大；**点表乱跳**时块数会变多，但引擎仍会做**最大 gap/块大小**的折中。

> 想看"坏点隔离"（一个坏点不拖垮整块）→ [GettingStarted 场景 03](../GettingStarted/Scenarios/BadPointScenario.cs)。
> 想看"变化上报/死区"→ [GettingStarted 场景 07](../GettingStarted/Scenarios/EventsScenario.cs)。

## 下一步（按现场问题选）

- 想看**值变化才回调** → [GettingStarted 场景 07](../GettingStarted/Scenarios/EventsScenario.cs)
- 想看**Modbus 地址怎么写** → [`Modbus`](../Modbus)
- 想看**数组批量读写** → [GettingStarted 场景 09](../GettingStarted/Scenarios/ArrayScenario.cs)
- 想看**字符串/中文编码** → [`StringIO`](../StringIO)
- 想看**坏点隔离** → [GettingStarted 场景 03](../GettingStarted/Scenarios/BadPointScenario.cs)

> 以上都跑过之后，进入多设备：[GettingStarted 场景 05](../GettingStarted/Scenarios/FleetScenario.cs) →
> 交付/运维：[`Advanced`](../Advanced)。
