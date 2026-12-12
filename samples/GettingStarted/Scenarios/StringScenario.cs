using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景八：字符串读写与编码（"读出来是乱码"的根因在这里）。
///
/// <para>
/// 字符串在所有协议里都是最容易出问题的一类：编码、长度、是否带头。
/// 本场景用三个对照说明现场最常见的三个坑：
/// <list type="number">
///   <item><c>Encoding.Default</c> 跨 TFM 不一致（net48 是系统 ANSI、.NET 8 是 UTF-8）
///         ⇒ <b>永远显式指定编码</b>；</item>
///   <item>中文字符串的"字符数"≠"字节数"，容量按**字节**算；</item>
///   <item>部分协议（S7 STRING）的值**带 2 字节头**，回读校验必须跳过。</item>
/// </list>
/// </para>
/// <para>
/// ⚠️ 本场景用 <c>Raw</c>（原始字节）布局，因为虚拟 PLC 不模拟任何协议的头格式；
/// 真实 S7 请配 <c>StringKind = StringKind.S7String</c>，让引擎替你处理那 2 字节头。
/// </para>
/// </summary>
public sealed class StringScenario : IScenario
{
    public string Title => "08 字符串与编码";

    public string Description => "显式编码 / 字符数≠字节数 / 部分协议带 2 字节头。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Engine;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var config = new DeviceConfig();
        config.SetParam("DeviceId", "STRING-DEMO");
        config.SetParam("Protocol", "virtual");
        config.SetParam("ReadInterval", 100);
        config.SetParam("Tags", new List<TagItem>
        {
            // 容量是**字节**：这里声明 32 字节，够放 10 个汉字（UTF-8 每字 3 字节）
            new() { Id = "TEXT", Address = "D0", DataTypeCode = "string", Length = 32,
                    StringKind = StringKind.Raw, StringEncoding = "UTF-8",
                    AccessMode = AccessMode.ReadWrite, Enable = true, ScanRate = 100 },
        });

        using var device = IotDevice.Open(config);

        // Open 成功 ≠ 已连接：连接失败不抛异常，原因在 LastError。
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return;
        }

        const string text = "温度正常";
        var utf8Bytes = Encoding.UTF8.GetByteCount(text);

        log($"文本「{text}」：{text.Length} 个字符");
        log($"  UTF-8 = {utf8Bytes} 字节");

        // ── 坑 1：GBK(936) 在 .NET 8 上**默认不可用** ─────────────────────
        // 不是本库的限制：.NET Core 起把代码页编码拆成了独立包。
        // 现场表现：net48 上好好的 Encoding.GetEncoding(936)，迁到 .NET 8 直接抛
        //   NotSupportedException: No data is available for encoding 936
        // ⇒ 两个办法（本示例用第二个，因为它不增加依赖）：
        //   ① 引 System.Text.Encoding.CodePages 并 RegisterProvider；
        //   ② **直接用 UTF-8**（现代 PLC/上位机都支持，推荐）。
        log(string.Empty);
        log("坑 1：GBK(936) 在 .NET 8 上默认不可用");
        try
        {
            var gbk = Encoding.GetEncoding(936);
            log($"  本运行时支持 936：GBK = {gbk.GetByteCount(text)} 字节");
        }
        catch (NotSupportedException)
        {
            log("  本运行时**不支持 936**（net48 支持、.NET 8 默认不支持）");
            log("  ⇒ 要 GBK：引 System.Text.Encoding.CodePages + RegisterProvider；");
            log("  ⇒ 推荐直接用 UTF-8（本示例就是），从根上避开这个分支。");
        }

        log(string.Empty);
        log($"  容量按**字节**算：声明 Length=32 时，UTF-8 最多放 {32 / 3} 个汉字（不是 32 个）");

        log(string.Empty);
        log($"本运行时的 Encoding.Default = {Encoding.Default.WebName}" +
            $"（CodePage={Encoding.Default.CodePage}）");
        log("  坑 2：它跨 TFM 不一致（net48 = 系统 ANSI、.NET 8 = UTF-8）");
        log("  ⇒ **永远显式指定编码**，不要依赖 Encoding.Default");

        // ── 写 → 读回 ────────────────────────────────────────────────────
        // A 层按 TagId 的字符串写走泛型 Write<string>（编码/布局由点表决定）；
        // 读回用 ReadString（不看 DataTypeCode，按点表的 StringKind 解析）。
        // 需要"按地址、临时指定布局"时用 WriteStringAt / ReadStringAt。
        log(string.Empty);
        var write = device.Write("TEXT", text);
        log($"写入：成功={write.IsSuccess} {write.Message}");
        if (!write.IsSuccess) return;

        var read = device.ReadString("TEXT");
        if (!read.IsSuccess)
        {
            log($"❌ 读回失败：{read.Kind} / {read.Message}");
            return;
        }

        var got = (read.Content ?? string.Empty).TrimEnd('\0');
        log($"读回：「{got}」");
        log(got == text
            ? "✅ 编码一致时，写入与读回逐字符相同"
            : $"❌ 读回不一致：期望「{text}」，实际「{got}」");

        log(string.Empty);
        log("真实 S7 STRING 还有一个坑：值**前 2 字节是头**（最大长度 + 当前长度）。");
        log("  配 StringKind = S7String 让引擎处理；自己解析就必须跳过前 2 字节。");
        await Task.CompletedTask;
    }
}
