# 样例报告（Sample Probe Report）

这是用本目录的 `../device.xml`（合法 S7 配置、纯离线模式）生成的报告，用于在**不安装工具**的情况下预览输出格式。

生成命令：

```bash
zl-iot-probe --config samples/ProbeOffline/device.xml --no-live --redact \
  --out samples/ProbeOffline/sample-report/report.md \
  --json samples/ProbeOffline/sample-report/report.json
```

- `report.md`：人读版，适合贴工单/评审。
- `report.json`：机读版，适合 CI 断言与历史对比（`--compare`）。

## 两点容易误读的地方

1. **顶层 `IsSuccess` 在 `--no-live` 下恒为 `false`**
   这个字段表示"整台设备自检是否成功"，要求设备已连接。
   纯离线运行时连接状态是 `未连接`，所以它必然是 `false`。
   离线是否通过请改看 `Offline.IsSuccess`，CLI 退出码也以它为准。
2. **点表列在纯离线时是空的**
   `Tags`/表格里的点位结果来自**活体探测**。离线只校验配置结构、地址语法、类型码是否可识别，
   不产生点位读数，所以表格只有表头。

## 两个样例的差异

- `../device.xml` → 退出码 0（`Offline.IsSuccess: true`）
- `../invalid-device.xml` → 退出码 1，`Offline.Errors` 明确写出无法识别的 `DataTypeCode`

这正是 `.github/workflows/probe-offline-selfcheck.yml` 里正负例断言所依据的行为。

> 时序字段（`StartedAt`/`FinishedAt`/`DurationMs`）每次运行都会变，
> 用 `--compare` 做历史对比时这些字段会被刻意忽略。
