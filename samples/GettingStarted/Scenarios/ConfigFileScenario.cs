using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景四：从配置文件装载设备与点表（生产环境的正常做法）。
///
/// <para>
/// 前三个场景都用手写 <c>DeviceConfig</c>；真实项目里设备地址、点表会随现场变化，
/// **不应该改代码重编译**。本场景演示 <c>IotDevice.Open(configPath)</c>：
/// 一个 XML/JSON 文件既是设备配置、也是点表来源。
/// </para>
/// <para>
/// 文件在运行时生成到临时目录（这样示例仓库不必带一堆设备文件），
/// 内容与实际项目里用的格式**逐字一致** —— 可以直接抄。
/// </para>
/// </summary>
public sealed class ConfigFileScenario : IScenario
{
    public string Title => "04 配置文件：改配置不改代码";

    public string Description => "用 XML 文件描述设备 + 点表，代码只写 IotDevice.Open(path)。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Basics;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public Task RunAsync(Action<string> log, CancellationToken ct)
    {
        // ── 1. 写一个设备配置文件（格式与实际项目一致）─────────────────────
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "zl-gettingstarted-device.xml");

        // ⚠️ XML 的字符串引号在 C# 原文里用双引号会冲突 ⇒ 用逐字字符串 + 单引号转义不成立，
        //   这里改用 StringBuilder 拼接，避免 `"` 与 `""` 的视觉噪音。
        var xml = string.Join(Environment.NewLine, new[]
        {
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>",
            "<Device DeviceId=\"CFG-DEMO\" Protocol=\"virtual\" ReadInterval=\"100\">",
            "  <TagItem Id=\"COUNT\" Address=\"D0\" DataTypeCode=\"short\"",
            "           AccessMode=\"ReadWrite\" Enable=\"true\" ScanRate=\"100\" />",
            "  <TagItem Id=\"TEMP\"  Address=\"D2\" DataTypeCode=\"float\"",
            "           Enable=\"true\" ScanRate=\"100\" />",
            "</Device>",
        });
        System.IO.File.WriteAllText(path, xml, System.Text.Encoding.UTF8);
        log($"已写入配置文件：{path}");
        log(string.Empty);
        log("配置文件内容：");
        foreach (var line in xml.Split('\n')) log("  " + line.TrimEnd('\r'));

        // ── 2. 一个方法装载：设备 + 点表都从文件来 ─────────────────────────
        using var device = IotDevice.Open(path);

        // Open 成功 ≠ 已连接：连接失败不抛异常，原因在 LastError。
        if (!device.IsConnected)
        {
            log("❌ 未连接：" + device.LastError);
            return Task.CompletedTask;
        }
        log(string.Empty);
        // IotDevice.Tags 是只读集合（不是字典）——取 Id 要显式投影。
        var ids = new List<string>();
        foreach (var t in device.Tags) ids.Add(t.Id);
        log($"装载结果：点表 {device.Tags.Count} 个点位 —— {string.Join("、", ids)}");

        // ── 3. 装载诊断要看（点表来源路径、加载了几个、失败原因都在这里）────
        // TagLoadDiagnostic 是**单个对象**（Outcome / TagFilePath / LoadedCount / Message），
        // 不是告警列表 —— 这点容易记错，示例按真实类型写。
        var diag = device.LoadDiagnostic;
        if (diag != null)
        {
            log(string.Empty);
            log($"装载诊断：结果={diag.Outcome}  已加载={diag.LoadedCount}");
            log($"          点表来源={diag.TagFilePath}");
            if (!string.IsNullOrWhiteSpace(diag.Message)) log($"          说明={diag.Message}");
            if (diag.IsError)
            {
                log("❌ 点表装载报错 —— 依赖 Tag 语义的调用会全部失败，请先修点表。");
                return Task.CompletedTask;
            }
        }

        // ── 4. 证明它真的能用 ──────────────────────────────────────────────
        var write = device.Write("COUNT", (short)777);
        var read = device.Read<short>("COUNT");
        log(string.Empty);
        log(write.IsSuccess && read.IsSuccess && read.Content == 777
            ? "✅ 从文件装载的设备可正常读写（改 XML 就能换设备/换点位，无需重编译）"
            : $"❌ 读写失败：{write.Message} {read.Message}");

        return Task.CompletedTask;
    }
}
