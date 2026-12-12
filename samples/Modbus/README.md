# Modbus · 多协议接入

**一句话：换成 Modbus TCP，只改三样东西。**

和 [GettingStarted 场景 01](../GettingStarted/Scenarios/HelloScenario.cs)（S7）完全同一套用法，只是换协议、换地址写法、多两个参数。

## 跑

```bash
dotnet tool install -g PlcSimulator.Cli --version 2.2.15     # 一次性
plcsim --protocols modbus-tcp --ports modbus=31502 --headless --stay-alive --auto-start   # 另开一个窗口
cd samples/Modbus && dotnet run -f net8.0
```

## 你会看到

```
【2】写入 → 读回
      线圈 COIL_1  写 True  → 读 True   ✅
      寄存器 REG_1 写 1234  → 读 1234  ✅

【3】同地址 1 的线圈与寄存器互不干扰（区域由数据类型决定）
```

## 和 S7 的三处差异

| | S7 | Modbus |
| --- | --- | --- |
| `Protocol` | `siemens-s7` | `modbus-tcp` |
| 地址写法 | `DB1.DBD4` / `DB1.DBW2` / `DB1.DBX0.0` | **纯数字偏移量**：`0` / `1` / `2` |
| 额外参数 | `Rack` / `Slot` | `Station`（站号）/ `ModbusAddressing`（`modicon` 或 `raw`）/ `DefaultArea` |

> 🔴 设备/点表都在 [`modbus.xml`](./modbus.xml) 里（`DeviceIp` / `Port` / `Station` / `<TagItem>`），
> 由 `TagKit` 解析；改配置不用重新编译。想用另一份点表：`dotnet run -f net8.0 -- --config 我的.xml`。

## ⚠️ 地址写法（3.1.0 实测口径）

1. **推荐纯数字零基偏移**（`0` / `1` / `2`），最直观，也是示例配置的写法。
   传统一基编号 `40001` 在 3.1.0 的读、写两侧都会归一为区内偏移 `0`，不会再出现"读写落到不同物理点"的分裂。
2. **品牌前缀（如 `C0`）不是通用语法**：只在对应品牌 mapper（MegMeet/XinJe 等）下有效；
   标准 native 模式遇到无法解析的地址会返回 `AddressError/Config/Modbus.AddressUnresolved`，不会静默写错区。
   `HR0` 这类前缀在默认 native 配置下可作为别名使用，但跨模式不要依赖前缀习惯。
3. **默认区域由数据类型决定**：`bool` ⇒ 线圈；`short` / `int` / `float` ⇒ 保持寄存器。
   所以示例里 `COIL_1` 与 `REG_1` 用的是同一个数字地址 `1`，但读到的值互不干扰。

> `AddressStartWithZero` 是旧键，native 构造**不透传**；3.1.0 请用 `ModbusAddressing="modicon"`（默认）
> 或 `"raw"`，未知取值会直接报错，不静默回退。

## 下一步

按推荐顺序，下一步看 **[GettingStarted 场景 09](../GettingStarted/Scenarios/ArrayScenario.cs)**：
连续地址怎么一次搬一批，以及类型化数组/区域分片在 net48/net8 的用法。
