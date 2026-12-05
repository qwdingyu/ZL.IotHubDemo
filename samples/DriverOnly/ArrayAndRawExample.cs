// ═══════════════════════════════════════════════════════════════════════
//  数组读写 + 原始字节块「自己解析」+ 格式化字符串写 —— DriverOnly 进阶
//
//  ⭐ 本示例的**重点**：全部用 `IPlcDevice`（**接口静态类型**）调用，
//     而不是具体驱动类型。因为下游"只装 ZL.IotDriver"时，最自然的写法就是
//     `IPlcDevice dev = new XxxDriver(cfg);` —— 而**契约上没有的能力，这种写法根本编译不过**。
//
//  ⚠️ 需要 **契约收归后的版本**（`WriteBytes` / `WriteString` 是 2026-11-22 才收进 `IPlcDevice` 契约的；
//     本文按 2.4.1 表述，版本号以实际发布为准）：
//     · 2.3.0 及以前：`WriteString` 是**扩展方法**（要额外 `using`，且靠接口分派 + 兜底）
//     · `WriteBytes`（同步）在契约里**不存在** ⇒ 只能写 `Write(addr, byte[])`
//     现在两者都是**契约成员** ⇒ 接口变量直接可用，且**所有驱动都必须实现**。
//
//  运行（先起三菱 MC 仿真器）：
//      dotnet run --project samples/DriverOnly -f net8.0 -- --protocol arrays
//      dotnet run --project samples/DriverOnly -f net8.0 -- --protocol arrays --ip 127.0.0.1 --port 32000
// ═══════════════════════════════════════════════════════════════════════

using System.Text;
using ZL.IotAbstraction.Abstractions;   // IPlcDevice（契约）
using ZL.IotAbstraction.Orchestration;  // ReadArray / WriteArray 等**泛型扩展**（最容易漏的 using）
using ZL.IotAbstraction.Tag;            // StringKind
using ZL.IotDriver.Mitsubishi;

internal static class ArrayAndRawExample
{
    public static int Run(string host, int port)
    {
        Console.WriteLine($"[数组/字节块] 连接 {host}:{port}（三菱 MC，Qna-3E 二进制）");

        // ── 关键：用 **IPlcDevice**（接口）调用，不暴露具体驱动类型 ─────────────
        //   [!] 注意：`IPlcDevice` **不实现 `IDisposable`**（契约的释放路径是 `ConnectClose()`）
        //       ⇒ 不能在接口变量上用 `using`。这里用具体类型持有释放责任、再用接口别名演示契约面。
        using var driver = new MitsubishiMcDriver(MitsubishiVersion.Qna_3E, host, port);
        IPlcDevice plc = driver;

        var conn = plc.ConnectServer();
        if (!conn.IsSuccess)
        {
            Console.WriteLine($"  ❌ 连接失败：{conn.Message}");
            Console.WriteLine($"     先起仿真器：plcsim --protocols melsec-mc --ports melsec-mc={port} --headless --auto-start");
            return 1;
        }
        Console.WriteLine("  ✅ 已连接（变量类型是 IPlcDevice，不是具体驱动）");
        Console.WriteLine();

        // ═══════════════════════════════════════════════════════════════
        //  ① 写数组 → 读数组（库按端序帮你拆装，不需要自己移位）
        // ═══════════════════════════════════════════════════════════════
        var intsToWrite = new[] { 11, 22, 33, 44, 55, 66, 77, 88 };

        // `WriteArray<T>` / `ReadArray<T>` 在 `ZL.IotAbstraction.Orchestration` 里（泛型扩展）
        var wArr = plc.WriteArray("D100", intsToWrite);
        Console.WriteLine($"[① 写数组] WriteArray<int>(\"D100\", 8 个) ⇒ {Ok(wArr)}");

        var rArr = plc.ReadArray<int>("D100", intsToWrite.Length);
        if (!rArr.IsSuccess)
        {
            Console.WriteLine($"  ❌ 读数组失败：{rArr.Message}");
            return 1;
        }
        Console.WriteLine($"[① 读数组] {string.Join(",", rArr.Content)}");

        var arrOk = rArr.Content.Length == intsToWrite.Length;
        for (var i = 0; arrOk && i < intsToWrite.Length; i++)
            arrOk = rArr.Content[i] == intsToWrite[i];

        // 浮点数组也支持（端序由驱动自己的 EndianConverter 决定，调用方不用管）
        var fArr = plc.WriteArray("D120", new[] { 1.5f, 2.5f, 3.5f });
        var rfArr = plc.ReadArray<float>("D120", 3);
        Console.WriteLine($"[① 写/读 float 数组] 写入={Ok(fArr)} 回读={(rfArr.IsSuccess ? string.Join(",", rfArr.Content) : rfArr.Message)}");

        // ═══════════════════════════════════════════════════════════════
        //  ② 读**一大块原始字节** → 按自己的协议**自己解析**
        //     这是"自定义结构体 / 厂商私有报文"的标准做法：
        //     库只负责把字节搬回来，语义由你解释。
        // ═══════════════════════════════════════════════════════════════
        // 造一段"自定义结构"：int32 计数 + int32 总量 + 16 字节 ASCII 文本
        var custom = new byte[24];
        WriteInt32BigEndian(custom, 0, 1234);          // 计数
        WriteInt32BigEndian(custom, 4, 987654);        // 总量
        Encoding.ASCII.GetBytes("ZL-PLCBASE").CopyTo(custom, 8);   // 文本（不足补 0）

        var wRaw = plc.WriteBytes("D200", custom);      // ⭐ 契约成员（契约收归后）
        Console.WriteLine($"[② 写原始字节块] WriteBytes(\"D200\", 24 字节) ⇒ {Ok(wRaw)}");

        var raw = plc.ReadBytes("D200", 24);            // 契约成员 `length` **恒为字节**
        if (!raw.IsSuccess)
        {
            Console.WriteLine($"  ❌ 读字节块失败：{raw.Message}");
            return 1;
        }

        // ↓↓↓ 完全由调用方决定怎么解释这 24 字节 ↓↓↓
        var count = ReadInt32BigEndian(raw.Content, 0);
        var total = ReadInt32BigEndian(raw.Content, 4);
        var text = Encoding.ASCII.GetString(raw.Content, 8, 16).TrimEnd('\0', ' ');
        Console.WriteLine($"[② 自己解析] COUNT={count} TOTAL={total} TEXT='{text}'");

        var rawOk = count == 1234 && total == 987654 && text == "ZL-PLCBASE";

        // ═══════════════════════════════════════════════════════════════
        //  ③ 格式化字符串写（`StringKind`）—— 契约成员，**不需要额外 using**
        //     Raw      = 直接字节，无前导符（Mitsubishi/Modbus 等裸字驱动用这个）
        //     S7String = 西门子 STRING（本驱动会**明确拒绝**，见下）
        // ═══════════════════════════════════════════════════════════════
        var wStr = plc.WriteString("D300", "HELLO", StringKind.Raw, 8, Encoding.ASCII);
        Console.WriteLine($"[③ 写字符串 Raw] ⇒ {Ok(wStr)}");

        var rStr = plc.ReadString("D300", 8, Encoding.ASCII);
        Console.WriteLine($"[③ 回读字符串] TEXT='{(rStr.IsSuccess ? rStr.Content : rStr.Message)}'");

        // ⭐ 能力差异是**显式**的：三菱没有 S7 的 STRING 前导头布局 ⇒ 明确 Fail 并说明原因，
        //   不会"静默按 Raw 写出去"（那会让你在 PLC 里看到错误数据，且毫无提示）
        var wS7 = plc.WriteString("D310", "X", StringKind.S7String, 8, Encoding.ASCII);
        Console.WriteLine(wS7.IsSuccess
            ? "[③ 不支持的格式] ✗ 竟然成功了 —— 说明发生了**静默降级**（不该）"
            : $"[③ 不支持的格式] 明确失败 ✓ —— 原因：{wS7.Message}");

        var strOk = rStr.IsSuccess && rStr.Content == "HELLO" && !wS7.IsSuccess;

        // ═══════════════════════════════════════════════════════════════
        Console.WriteLine();
        Console.WriteLine(arrOk && rawOk && strOk
            ? "  ✅ 数组 / 原始字节块 / 字符串 全部符合预期"
            : $"  ❌ 有不符合项：数组={arrOk} 字节块={rawOk} 字符串={strOk}");
        return arrOk && rawOk && strOk ? 0 : 1;
    }

    private static string Ok(DeviceResult r) => r.IsSuccess ? "成功" : $"失败（{r.Message}）";

    // ── 大端 int32 手写工具：故意**不**用 BitConverter，演示"自己解析"的完整形态 ──
    private static void WriteInt32BigEndian(byte[] buf, int offset, int value)
    {
        buf[offset] = (byte)(value >> 24);
        buf[offset + 1] = (byte)(value >> 16);
        buf[offset + 2] = (byte)(value >> 8);
        buf[offset + 3] = (byte)value;
    }

    private static int ReadInt32BigEndian(byte[] buf, int offset)
        => (buf[offset] << 24) | (buf[offset + 1] << 16) | (buf[offset + 2] << 8) | buf[offset + 3];
}
