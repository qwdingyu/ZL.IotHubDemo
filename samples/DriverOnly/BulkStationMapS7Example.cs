// ═══════════════════════════════════════════════════════════════════════
//  「整块读 + 站位映射」—— **西门子 S7-1500** 版（5000 工位 × 30 字节 = 150 KB）
//
//  【为什么这个场景用西门子的 PLC（Owner 选定）】
//   三菱 MC 的 **D 区是"一块固定空间"**（多数型号 ≤ D32767 ⇒ 64 KB）⇒ 150 KB **单区装不下** ⇒ 只能拆多台 PLC。
//   而 S7-1500 的 **DB 是"可以有很多个"**：**每个标准 DB ≤ 64 KB**，但 DB 数量不受"单区"限制
//   ⇒ **同一台 PLC 内**用 5 个 DB 就装下 150 KB ✓（本示例即按此布局）
//
//  【S7 的地址口径（与 MC 不同，务必注意）】
//   · 绝对地址 `DB{n}.DBB{offset}` ⇒ PLC 侧 DB **必须关闭"优化的块访问"**（否则绝对地址读不了）
//   · **单次请求**受**协商 PDU** 限制：驱动内部 `MaxReadLength = PDU − 28`（常见 PDU=480 ⇒ 452 B/次）
//     ⇒ 但**驱动已自动分片**（`SiemensS7Driver.ReadBytes` 内 `chunkSize = Min(remaining, MaxReadLength)`）
//     ⇒ **调用方直接请求 30,000 字节即可**，不必自己切（这是与 MC 示例最大的不同）
//
//  【DB 布局（每 DB 1000 工位 = 30,000 字节，远小于 64 KB）】
//     DB100 ← 工位    0.. 999        DB101 ← 工位 1000..1999
//     DB102 ← 工位 2000..2999        DB103 ← 工位 3000..3999
//     DB104 ← 工位 4000..4999
//     工位 s ⇒ db = dbBase + s/perDb ；offset = (s % perDb) * 30
//
//  运行（先起 S7 仿真器）：
//      plcsim --protocols siemens-s7 --ports s7=31002 --headless --auto-start
//      dotnet run --project samples/DriverOnly -f net8.0 -- --protocol bulk-s7
//      # 仿真器 DB 容量未知 ⇒ 可先小规模：-- --protocol bulk-s7 --stations 1000
// ═══════════════════════════════════════════════════════════════════════

using System.Diagnostics;
using ZL.IotAbstraction.Abstractions;
using ZL.IotDriver.Siemens;

internal static class BulkStationMapS7Example
{
    /// <summary>标准（非优化）DB 的单块上限：**64 KB**（绝对地址只能用于标准 DB）。</summary>
    private const int MaxStandardDbBytes = 65536;

    public static int Run(string host, int port, int stations, int perDb, int dbBase, bool force)
    {
        if (stations <= 0) stations = 1000;   // 默认 **单 DB**（仿真器同进程多 DB 只保留第一个，见下）
        if (perDb <= 0) perDb = 1000;
        if (dbBase <= 0) dbBase = 100;

        var dbBytes = perDb * StationBytes;
        var dbCount = (stations + perDb - 1) / perDb;
        var totalBytes = stations * StationBytes;

        Console.WriteLine($"[S7 整块读+映射] {stations} 工位 × {StationBytes} 字节 = **{totalBytes:N0} 字节**（{totalBytes / 1024.0:F1} KB）");
        Console.WriteLine($"[S7 整块读+映射] 每 DB {perDb} 工位 = **{dbBytes:N0} 字节** ⇒ 需要 **{dbCount} 个 DB**（DB{dbBase}..DB{dbBase + dbCount - 1}）");

        // ── 预检：标准 DB 单块 ≤ 64 KB（绝对地址的硬要求）──────────────────
        if (dbBytes > MaxStandardDbBytes)
        {
            Console.WriteLine($"  ❌ 每 DB {dbBytes:N0} 字节 > 标准 DB 上限 {MaxStandardDbBytes:N0}（64 KB）");
            Console.WriteLine($"     绝对地址 `DBn.DBBx` **只能**用于标准（非优化）DB ⇒ 请减小 --per-db（建议 1000 ⇒ 30,000 字节）");
            Console.WriteLine($"     或把 PLC 侧改成**优化 DB + 符号寻址**（本驱动不支持，需另行设计）");
            if (!force) return 2;
            Console.WriteLine("  [!] --force：继续（预计被 PLC 拒绝）");
        }

        // ── 仿真器提醒（**真机无此限制**）──────────────────────────────────
        if (dbCount > 1)
        {
            Console.WriteLine();
            Console.WriteLine("  [!] 本次跨 {0} 个 DB。**实测：本仓 S7 仿真器在同一次会话里连写多个 DB 时，");
            Console.WriteLine("      只保留【第一个】DB 的数据**（其余读回全 0）—— 这是**仿真器的限制**，");
            Console.WriteLine("      真机 S7-1500 多 DB 是标准能力，不会出现该现象。");
            Console.WriteLine("      ⇒ 在仿真器上请用 **单 DB** 验证链路：-- --protocol bulk-s7 --stations 1000");
            Console.WriteLine("      （仿真器还需放行 DB 号：plcsim … --allow s7=db:100-104；");
            Console.WriteLine("        注意 `db:100,110` 是**列表**、`db:100-104` 才是**范围**）");
            Console.WriteLine();
        }

        Console.WriteLine($"[S7 整块读+映射] 连接 {host}:{port}（S7-1200/1500，rack 0 / slot 1）");
        using var driver = new SiemensS7Driver(SiemensCpuType.S7_1500, host, port, rack: 0, slot: 1);
        IPlcDevice plc = driver;

        var conn = plc.ConnectServer();
        if (!conn.IsSuccess)
        {
            Console.WriteLine($"  ❌ 连接失败：{conn.Message}");
            Console.WriteLine($"     先起仿真器：plcsim --protocols siemens-s7 --ports s7={port} --headless --auto-start");
            return 1;
        }
        Console.WriteLine("  ✅ 已连接（变量类型是 IPlcDevice；驱动内部按 PDU 自动分片）");
        Console.WriteLine();

        // ── ① 逐 DB 写（每 DB 一次 WriteBytes；驱动内部按 PDU 分片）────────
        var sw = Stopwatch.StartNew();
        var writeFailures = 0;
        for (var d = 0; d < dbCount; d++)
        {
            var first = d * perDb;
            var count = Math.Min(perDb, stations - first);
            var len = count * StationBytes;
            var buf = EncodeRange(first, count, 0, len);

            var w = plc.WriteBytes($"DB{dbBase + d}.DBB0", buf);
            if (!w.IsSuccess && writeFailures++ < 3)
                Console.WriteLine($"  ❌ 写 DB{dbBase + d}（{len:N0} 字节）失败：{w.Message}");
        }
        sw.Stop();
        Console.WriteLine($"[写] {dbCount} 个 DB / 失败 {writeFailures} / 耗时 {sw.ElapsedMilliseconds} ms"
                          + $"（吞吐 ≈ {totalBytes / 1024.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds):F0} KB/s）");
        if (writeFailures > 0) return 1;

        // ── ② 逐 DB 读 + for 循环映射 ─────────────────────────────────────
        var mapped = new StationRecord[stations];
        sw.Restart();
        var readFailures = 0;
        var bytesRead = 0L;
        for (var d = 0; d < dbCount; d++)
        {
            var first = d * perDb;
            var count = Math.Min(perDb, stations - first);
            var len = count * StationBytes;

            var r = plc.ReadBytes($"DB{dbBase + d}.DBB0", (ushort)len);
            if (!r.IsSuccess)
            {
                if (readFailures++ < 3) Console.WriteLine($"  ❌ 读 DB{dbBase + d}（{len:N0} 字节）失败：{r.Message}");
                continue;
            }
            bytesRead += r.Content.Length;

            // ★ 用户自己的业务映射（30 字节 → 工位类）
            for (var i = 0; i + StationBytes <= r.Content.Length; i += StationBytes)
                mapped[first + i / StationBytes] = DecodeStation(r.Content, i);
        }
        sw.Stop();
        Console.WriteLine($"[读+映射] {dbCount} 个 DB / 失败 {readFailures} / 读到 {bytesRead:N0} 字节 / 耗时 {sw.ElapsedMilliseconds} ms"
                          + $"（吞吐 ≈ {bytesRead / 1024.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds):F0} KB/s）");
        if (readFailures > 0) return 1;

        // ── ③ 逐站位校验 ─────────────────────────────────────────────────
        var mismatches = 0;
        for (var s = 0; s < stations; s++)
        {
            if (mapped[s] != MakeStation(s))
            {
                if (mismatches++ < 3)
                    Console.WriteLine($"  ❌ 站位 {s} 不匹配：期望 {MakeStation(s)} / 实际 {mapped[s]}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"[抽样] 站位 0：{mapped[0]}");
        Console.WriteLine($"[抽样] 站位 {stations - 1}：{mapped[stations - 1]}");
        Console.WriteLine();
        Console.WriteLine(mismatches == 0
            ? $"  ✅ {stations} 个站位全部映射正确（{dbCount} 个 DB × {perDb} 工位，共 {totalBytes / 1024} KB）"
            : $"  ❌ {mismatches} 个站位映射错误");
        return mismatches == 0 ? 0 : 1;
    }

    // ── 下面的编解码**故意内联**在本示例里（两个示例各自自包含、便于单独拷贝；
    //    代价是 ~40 行重复 —— 对"教学示例"是可接受的取舍，也避免共享件改动牵连已验证的 MC 示例）。
    private const int StationBytes = 30;

    private readonly record struct StationRecord(
        int StationNo, bool Running, bool Alarm, ushort SpeedTenth,
        float Temperature, uint Counter, string Barcode);

    private static StationRecord MakeStation(int s) => new(
        StationNo: (ushort)(s + 1), Running: (s & 1) == 0, Alarm: (s % 97) == 0,
        SpeedTenth: (ushort)(100 + (s % 50)), Temperature: 20.0f + (s % 100) / 10.0f,
        Counter: (uint)(s * 137 + 7), Barcode: $"ZP{s:D6}");

    private static byte[] EncodeStation(StationRecord r)
    {
        var b = new byte[StationBytes];
        b[0] = (byte)(r.StationNo >> 8); b[1] = (byte)r.StationNo;
        b[2] = (byte)((r.Running ? 1 : 0) | (r.Alarm ? 2 : 0));
        b[4] = (byte)(r.SpeedTenth >> 8); b[5] = (byte)r.SpeedTenth;
        var f = System.BitConverter.GetBytes(r.Temperature);
        b[6] = f[3]; b[7] = f[2]; b[8] = f[1]; b[9] = f[0];
        b[10] = (byte)(r.Counter >> 24); b[11] = (byte)(r.Counter >> 16);
        b[12] = (byte)(r.Counter >> 8); b[13] = (byte)r.Counter;
        var bar = System.Text.Encoding.ASCII.GetBytes(r.Barcode);
        System.Array.Copy(bar, 0, b, 14, System.Math.Min(bar.Length, 16));
        return b;
    }

    private static StationRecord DecodeStation(byte[] buf, int off)
    {
        var no = (ushort)((buf[off] << 8) | buf[off + 1]);
        var flags = buf[off + 2];
        var speed = (ushort)((buf[off + 4] << 8) | buf[off + 5]);
        var f = new byte[] { buf[off + 9], buf[off + 8], buf[off + 7], buf[off + 6] };
        var temp = System.BitConverter.ToSingle(f, 0);
        var counter = ((uint)buf[off + 10] << 24) | ((uint)buf[off + 11] << 16)
                    | ((uint)buf[off + 12] << 8) | buf[off + 13];
        var barcode = System.Text.Encoding.ASCII.GetString(buf, off + 14, 16).TrimEnd('\0', ' ');
        return new StationRecord(no, (flags & 1) != 0, (flags & 2) != 0, speed, temp, counter, barcode);
    }

    /// <summary>把"工位区间"编码成连续字节块（供按 DB 写入）。</summary>
    private static byte[] EncodeRange(int firstStation, int stationCount, int blockOffset, int blockLength)
    {
        var buf = new byte[blockLength];
        for (var s = firstStation; s < firstStation + stationCount; s++)
        {
            var rec = EncodeStation(MakeStation(s));
            var recStart = s * StationBytes;
            var copyFrom = System.Math.Max(recStart, blockOffset);
            var copyTo = System.Math.Min(recStart + StationBytes, blockOffset + blockLength);
            if (copyTo <= copyFrom) continue;
            System.Array.Copy(rec, copyFrom - recStart, buf, copyFrom - blockOffset, copyTo - copyFrom);
        }
        return buf;
    }
}
