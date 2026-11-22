// ═══════════════════════════════════════════════════════════════════════
//  「整块读 + 站位映射」大场景示例 —— 5000 个工位 × 30 字节 = 150 KB
//
//  【这个场景的真实约束（先看这里，别被"一次读回来"误导）】
//   ① 契约 `ReadBytes(address, **ushort** length)` ⇒ **单次最多 65535 字节**
//      ⇒ 150 KB **一次读回来在契约层就是不可能的**（必须分块）
//   ② 各协议还有更小的硬限：**Modbus TCP 125 寄存器 = 250 字节**（`count > 125` 直接拒）
//      ⇒ 150 KB 在 Modbus 上最少 **600 次**请求
//   ③ 所以正确姿势是：**把 150 KB 切成 N 个"块标签"，逐块读，再在 for 循环里按 30 字节切站位**
//
//  【为什么不把这件事做进 Engine】
//   · Engine 的抽象是**标签**，不是"裸区间"；再开一条"整段读"就是第二套读取路径
//   · "30 字节 → 业务类"是**业务 schema**（字段含义/字节序/缩放/位域，每个项目都不同）
//     ⇒ 一旦进 Engine，必然演进出"配置化结构定义语言" ⇒ 过度设计（AGENTS 核心原则 #4：不要瑞士军刀组）
//   · 真正的规模风险不在字节数，而在**标签数**：5000 个"站位标签" ⇒ 5000 份变更检测/事件/质量码；
//     换成 **N 个"块标签"**（本示例默认 240 B/块 ⇒ 63 块覆盖 ~1890 B…见下方实测量化）**直接降一个量级**
//
//  【本示例演示什么】
//   · 按块大小分块 **写** → 分块 **读** → `for` 循环把每 30 字节映射成 `StationRecord`
//   · 打印**实测量化**：块数 / 请求数 / 耗时 / 吞吐 ⇒ 你在自己项目里可以用同一套公式估容量
//   · 站位结构里故意放了**位域 + 缩放 + 字符串**，覆盖真实工位数据的典型形态
//
//  运行（先起三菱 MC 仿真器）：
//      plcsim --protocols melsec-mc --ports melsec-mc=32000 --headless --auto-start
//      dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk
//      # 只跑 500 个站位（15 KB，快）：-- --protocol bulk --stations 500
//      # 改块大小：-- --protocol bulk --stations 5000 --block-bytes 480
// ═══════════════════════════════════════════════════════════════════════

using System.Diagnostics;
using System.Text;
using ZL.IotAbstraction.Abstractions;
using ZL.IotDriver.Mitsubishi;

internal static class BulkStationMapExample
{
    /// <summary>每个工位的字节数（题目给定）。</summary>
    private const int StationBytes = 30;

    /// <summary>站位起始基址（MC 的 D 区；字节偏移落在偶数 ⇒ 与字边界对齐）。</summary>
    private const int BaseWord = 1000;

    /// <summary>站位记录：由 30 字节按固定布局映射而来（<b>这就是"业务 schema"，各项目不同</b>）。</summary>
    private readonly record struct StationRecord(
        int StationNo,          // Byte 0-1   工位号        UInt16（大端）
        bool Running,           // Byte 2 bit0 运行标志    位域
        bool Alarm,             // Byte 2 bit1 报警标志    位域
        ushort SpeedTenth,      // Byte 4-5   速度          UInt16，实际 = /10
        float Temperature,      // Byte 6-9   温度          IEEE754 大端
        uint Counter,           // Byte 10-13 累计计数      UInt32（大端）
        string Barcode);        // Byte 14-29 条码          ASCII 16 字节，去尾零/空格

    /// <summary>**本仓仿真器**的 D 区上界（实测 ≈ D32767 = 64 KB）。
    /// <para>[!] **这不是"真机"的值**：真机 MC 的 D 区**通常小得多**（FX5/Q 等常见 D0..D8191 量级 ≈ 16 KB，**须查该型号手册**）
    /// ⇒ 真机上本预检**过于宽松**，请按手册把上界改小；大工位量场景建议改用 S7（多 DB，见 `--protocol bulk-s7`）。</para></summary>
    private const int DefaultMaxWord = 32767;

    public static int Run(string host, int port, int stations, int blockBytes, int baseWord, bool force)
    {
        if (stations <= 0) stations = 2000;      // 默认取"单区装得下"的规模（见下方预检）
        if (blockBytes <= 0) blockBytes = 240;
        if (baseWord <= 0) baseWord = BaseWord;

        var totalBytes = stations * StationBytes;
        var neededWords = (totalBytes + 1) / 2;
        var lastWord = baseWord + neededWords - 1;

        // ── 预检：**设备地址空间**通常是比"协议读上限"更硬的约束 ─────────────
        //   实测（本仓仿真器 melsec-mc）：D 区 ≈ D0..D32767 ⇒ 单区最多 ~2184 个工位（32768*2/30）
        //   ⇒ **5000 工位 × 30 B = 150 KB 需要 75,000 字，单区根本装不下**（与引擎无关，是设备事实）
        Console.WriteLine($"[预检] 需要 {neededWords:N0} 字（字地址 {baseWord}..{lastWord:N0}）");
        if (lastWord > DefaultMaxWord)
        {
            Console.WriteLine($"  [!] 超出多数 PLC 的 D 区上界 D{DefaultMaxWord}（本仓仿真器实测如此）");
            Console.WriteLine($"      真机解法：① 换更大 D 区的型号（Q 系列可扩到 D65535 ⇒ 仍只够 {65535 * 2 / StationBytes} 工位）");
            Console.WriteLine("                ② **拆到多个设备区/多台 PLC**（推荐：按产线/工段分段）");
            Console.WriteLine("                ③ 减小每工位字节数或减少点位");
            if (!force)
            {
                Console.WriteLine($"  [X] 已停止（本次要 D{lastWord}）。要继续看原始报错请加 --force");
                Console.WriteLine($"      建议先跑单区能装下的规模：-- --protocol bulk --stations 2000");
                return 2;
            }
            Console.WriteLine("  [!] --force：继续尝试（预计中段开始报 4031/C056）");
        }
        Console.WriteLine($"[整块读 + 站位映射] {stations} 个工位 × {StationBytes} 字节 = **{totalBytes:N0} 字节**（约 {totalBytes / 1024.0:F1} KB）");
        Console.WriteLine($"[整块读 + 站位映射] 块大小 {blockBytes} 字节 ⇒ 需要 **{(totalBytes + blockBytes - 1) / blockBytes} 次**请求");

        // 契约的单次上限是 ushort ⇒ 块大小必须先自检，否则就是"看起来能跑"的自欺
        if (blockBytes > ushort.MaxValue)
        {
            Console.WriteLine($"  ❌ blockBytes={blockBytes} 超过契约上限 {ushort.MaxValue}（`ReadBytes(address, ushort length)`）");
            return 1;
        }

        // 块起点必须落在**字边界**（偶数字节）：30 字节/站位 ⇒ 天然偶数对齐
        if (blockBytes % 2 != 0)
        {
            Console.WriteLine("  ❌ blockBytes 必须是偶数（PLC 按字/寄存器寻址，奇数会跨字）");
            return 1;
        }

        Console.WriteLine($"[整块读 + 站位映射] 连接 {host}:{port}（三菱 MC，Qna-3E）");
        using var driver = new MitsubishiMcDriver(MitsubishiVersion.Qna_3E, host, port);
        IPlcDevice plc = driver;

        var conn = plc.ConnectServer();
        if (!conn.IsSuccess)
        {
            Console.WriteLine($"  ❌ 连接失败：{conn.Message}");
            Console.WriteLine($"     先起仿真器：plcsim --protocols melsec-mc --ports melsec-mc={port} --headless --auto-start");
            return 1;
        }
        Console.WriteLine("  ✅ 已连接（变量类型是 IPlcDevice）");
        Console.WriteLine();

        // ── ① 造 150 KB 数据：每个站位按 StationRecord 布局写入 ──────────────
        var sw = Stopwatch.StartNew();
        var writeFailures = 0;
        var blocks = (totalBytes + blockBytes - 1) / blockBytes;
        for (var b = 0; b < blocks; b++)
        {
            var offset = b * blockBytes;
            var len = Math.Min(blockBytes, totalBytes - offset);
            var buf = new byte[len];

            // 只为本块覆盖到的站位造数据（块边界通常切开站位 ⇒ 用"按站位回填"的方式保证连续）
            var firstStation = offset / StationBytes;
            var lastStation = Math.Min(stations - 1, (offset + len - 1) / StationBytes);
            for (var s = firstStation; s <= lastStation; s++)
            {
                var rec = MakeStation(s);
                var recBytes = EncodeStation(rec);
                var recStart = s * StationBytes;
                var copyFrom = Math.Max(recStart, offset);
                var copyTo = Math.Min(recStart + StationBytes, offset + len);
                Array.Copy(recBytes, copyFrom - recStart, buf, copyFrom - offset, copyTo - copyFrom);
            }

            var w = plc.WriteBytes(AddressOfWord(baseWord + offset / 2), buf);
            if (!w.IsSuccess)
            {
                if (writeFailures++ < 3) Console.WriteLine($"  ❌ 写第 {b} 块失败：{w.Message}");
            }
        }
        sw.Stop();
        Console.WriteLine($"[写] {blocks} 块 / 失败 {writeFailures} / 耗时 {sw.ElapsedMilliseconds} ms"
                          + $"（吞吐 ≈ {totalBytes / 1024.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds):F0} KB/s）");
        if (writeFailures > 0) return 1;

        // ── ② 分块读 + for 循环映射 ────────────────────────────────────────
        var mapped = new StationRecord[stations];
        sw.Restart();
        var readFailures = 0;
        var bytesRead = 0L;
        for (var b = 0; b < blocks; b++)
        {
            var offset = b * blockBytes;
            var len = Math.Min(blockBytes, totalBytes - offset);

            var r = plc.ReadBytes(AddressOfWord(baseWord + offset / 2), (ushort)len);
            if (!r.IsSuccess)
            {
                if (readFailures++ < 3) Console.WriteLine($"  ❌ 读第 {b} 块失败：{r.Message}");
                continue;
            }
            bytesRead += r.Content.Length;

            // ★ 这里就是题目说的"for 循环映射到不同站位的类上" —— 用户自己的业务代码
            for (var i = 0; i < r.Content.Length; i += StationBytes)
            {
                var abs = offset + i;
                var station = abs / StationBytes;
                if (station >= stations) break;
                if (abs + StationBytes > offset + r.Content.Length) break;   // 块尾切开的不完整站位，交给下一块
                mapped[station] = DecodeStation(r.Content, i);
            }
        }
        sw.Stop();
        Console.WriteLine($"[读+映射] {blocks} 块 / 失败 {readFailures} / 读到 {bytesRead:N0} 字节 / 耗时 {sw.ElapsedMilliseconds} ms"
                          + $"（吞吐 ≈ {bytesRead / 1024.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds):F0} KB/s）");
        if (readFailures > 0) return 1;

        // ── ③ 校验：逐站位比对（证明"分块读 + 映射"没有切错位）─────────────
        var mismatches = 0;
        for (var s = 0; s < stations; s++)
        {
            var expect = MakeStation(s);
            if (mapped[s] != expect)
            {
                if (mismatches++ < 3)
                    Console.WriteLine($"  ❌ 站位 {s} 不匹配：期望 {expect} / 实际 {mapped[s]}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"[抽样] 站位 0：{mapped[0]}");
        Console.WriteLine($"[抽样] 站位 {stations - 1}：{mapped[stations - 1]}");
        Console.WriteLine();
        Console.WriteLine(mismatches == 0
            ? $"  ✅ {stations} 个站位全部映射正确（分块 {blocks} 次读，共 {totalBytes:N0} 字节 / {totalBytes / 1024.0:F1} KB）"
            : $"  ❌ {mismatches} 个站位映射错误");
        return mismatches == 0 ? 0 : 1;
    }

    /// <summary>工位地址：`D{word}`（MC 的 D 区按**字**寻址，1 字 = 2 字节）。</summary>
    private static string AddressOfWord(int word) => $"D{word}";

    /// <summary>造一个站位的确定性数据（同一站位每次都一样，便于校验）。</summary>
    private static StationRecord MakeStation(int s) => new(
        StationNo: (ushort)(s + 1),
        Running: (s & 1) == 0,
        Alarm: (s % 97) == 0,
        SpeedTenth: (ushort)(100 + (s % 50)),
        Temperature: 20.0f + (s % 100) / 10.0f,
        Counter: (uint)(s * 137 + 7),
        Barcode: $"ZP{s:D6}");     // 6 位工位号 → 8 字符，余下补 0

    /// <summary>把站位记录编码成 **30 字节**（布局见 `StationRecord` 注释；大端）。</summary>
    private static byte[] EncodeStation(StationRecord r)
    {
        var b = new byte[StationBytes];
        b[0] = (byte)(r.StationNo >> 8); b[1] = (byte)r.StationNo;              // 0-1 工位号
        b[2] = (byte)((r.Running ? 1 : 0) | (r.Alarm ? 2 : 0));                 // 2  位域
        b[4] = (byte)(r.SpeedTenth >> 8); b[5] = (byte)r.SpeedTenth;            // 4-5 速度
        var f = BitConverter.GetBytes(r.Temperature);                           // 6-9 温度（大端）
        b[6] = f[3]; b[7] = f[2]; b[8] = f[1]; b[9] = f[0];
        b[10] = (byte)(r.Counter >> 24); b[11] = (byte)(r.Counter >> 16);       // 10-13 计数
        b[12] = (byte)(r.Counter >> 8); b[13] = (byte)r.Counter;
        var bar = Encoding.ASCII.GetBytes(r.Barcode);                           // 14-29 条码（16 字节）
        Array.Copy(bar, 0, b, 14, Math.Min(bar.Length, 16));
        return b;
    }

    /// <summary>把 **30 字节**解码成站位记录（与 `EncodeStation` 严格对称）。</summary>
    private static StationRecord DecodeStation(byte[] buf, int off)
    {
        var stationNo = (ushort)((buf[off] << 8) | buf[off + 1]);
        var flags = buf[off + 2];
        var speed = (ushort)((buf[off + 4] << 8) | buf[off + 5]);
        var f = new byte[] { buf[off + 9], buf[off + 8], buf[off + 7], buf[off + 6] };
        var temp = BitConverter.ToSingle(f, 0);
        var counter = ((uint)buf[off + 10] << 24) | ((uint)buf[off + 11] << 16)
                    | ((uint)buf[off + 12] << 8) | buf[off + 13];
        var barcode = Encoding.ASCII.GetString(buf, off + 14, 16).TrimEnd('\0', ' ');

        return new StationRecord(stationNo, (flags & 1) != 0, (flags & 2) != 0, speed, temp, counter, barcode);
    }
}
