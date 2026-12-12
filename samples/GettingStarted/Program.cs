using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotHub.Sample.GettingStarted.Scenarios;

namespace ZL.IotHub.Sample.GettingStarted;

/// <summary>
/// 场景登记表：加一个场景只需在 <see cref="All"/> 里加一行。
/// <para>
/// 刻意集中在一处而不是反射扫描：反射能找到类，但**顺序不可控**，
/// 而对客户来说"01 → 02 → 03"的阅读顺序必须稳定。
/// </para>
/// </summary>
internal static class ScenarioCatalog
{
    public static IReadOnlyList<IScenario> All { get; } = new IScenario[]
    {
        new HelloScenario(),
        new BatchReadScenario(),
        new BadPointScenario(),
        new ConfigFileScenario(),
        new FleetScenario(),
        new DiagnosticsScenario(),
        new EventsScenario(),
        new StringScenario(),
        new ArrayScenario(),
        new ProbeScenario(),
        new RealDeviceScenario(),
        new Dlt645Scenario(),
        new BacnetScenario(),
        new ModbusScenario(),
    };
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // ── headless：给 CI / 自动化用，默认跑入门/引导批次（排除需仿真器场景） ──
        if (args.Length > 0 && args[0].Equals("--headless", StringComparison.OrdinalIgnoreCase))
        {
            return RunHeadless(args.Skip(1).ToArray());
        }

        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?"))
        {
            PrintHelp();
            return 0;
        }

#if WINDOWS_FORMS
        // ── 默认：WinForm 引导页 ──
        // net8：在创建任何窗口前声明 PerMonitorV2，避免 125%/150% 缩放下位图拉伸发虚。
        // net48：由 app.manifest 声明（框架没有 SetHighDpiMode）。
#if NET5_0_OR_GREATER
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
#endif
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        System.Windows.Forms.Application.Run(new MainForm());
        return 0;
#else
        // 非 Windows 目标（net8.0，供 Linux CI）：没有 GUI，默认行为改为跑一遍默认批次。
        // ⚠️ 这不只是"方便"：CI 必须验证场景真的能跑，而不是只编译通过。
        Console.WriteLine("当前目标框架不含 WinForm（net8.0），自动以 headless 模式运行默认批次。");
        Console.WriteLine("在 Windows 上请用 net8.0-windows 或 net48 目标启动图形引导页。");
        Console.WriteLine();
        return RunHeadless(Array.Empty<string>());
#endif
    }

    private static void PrintHelp()
    {
        Console.WriteLine("ZL.IotEngine 引导示例（GettingStarted）");
        Console.WriteLine();
        Console.WriteLine("用法：");
        Console.WriteLine("  GettingStarted                         打开图形引导页（左侧选场景）");
        Console.WriteLine("  GettingStarted --headless              依次跑默认批次（含真机引导，不含需仿真器场景）");
        Console.WriteLine("  GettingStarted --headless 12           只跑标题或序号匹配 \"12\" 的场景（含需仿真器场景）");
        Console.WriteLine("  GettingStarted --help                  显示本帮助");
        Console.WriteLine();
        Console.WriteLine("可用场景：");
        foreach (var s in ScenarioCatalog.All)
        {
            var requirement = s.RequiresSimulator ? " [需仿真器]"
                : s.RequiresRealDevice ? " [需真机]" : string.Empty;
            Console.WriteLine($"  {s.Title}{requirement}");
            Console.WriteLine($"      {s.Description}");
        }
    }

    /// <summary>
    /// 控制台模式：跑指定（或默认批次）场景，任一场景抛异常即返回非 0。
    /// <para>
    /// ⚠️ 这是 CI 的验收入口 ⇒ 必须**真的执行**场景逻辑，不能只打印"通过"。
    /// </para>
    /// </summary>
    private static int RunHeadless(string[] args)
    {
        var filter = args.Length > 0 ? args[0] : null;
        // 无过滤器是“开箱即跑”批次：绝不能因为用户没起仿真器就让入门路径变红。
        // 真机场景未配置环境变量时只打印引导；显式指定 12/13 时才运行仿真器场景。
        var scenarios = (filter == null
            ? ScenarioCatalog.All.Where(s => !s.RequiresSimulator)
            : ScenarioCatalog.All
                .Where(s => s.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
            .ToList();

        if (scenarios.Count == 0)
        {
            Console.WriteLine($"没有匹配 \"{filter}\" 的场景。");
            return 2;
        }

        int failed = 0;
        int selfReportedFailures = 0;
        foreach (var scenario in scenarios)
        {
            Console.WriteLine(new string('═', 70));
            Console.WriteLine(scenario.Title);
            Console.WriteLine(new string('═', 70));

            // 🔴【2026-12-11 修真实缺陷】原实现只统计"抛异常"，而场景自身的断言
            //   是通过 `log("❌ ...")` 表达的 ⇒ **场景判自己不达标、退出码仍是 0**
            //   ⇒ CI 拿到 exit 0 直接放行，等于假绿。
            //   修法：拦截输出中的行首 ❌（场景统一用它表示不达标），据此计入失败。
            //   ⚠️ 只认**行首**的 ❌：正文里引用"❌/✅"做对比说明时不会误判。
            bool sawFailureMark = false;
            void Capture(string line)
            {
                Console.WriteLine(line);
                if (!sawFailureMark && line != null && line.TrimStart().StartsWith("❌", StringComparison.Ordinal))
                    sawFailureMark = true;
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            try
            {
                scenario.RunAsync(Capture, cts.Token).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"❌ 场景抛出异常：{ex.GetType().Name}: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
            }

            if (sawFailureMark) selfReportedFailures++;
            Console.WriteLine();
        }

        Console.WriteLine(new string('─', 70));
        int totalFailed = failed + selfReportedFailures;
        if (totalFailed == 0)
        {
            Console.WriteLine($"✅ 全部 {scenarios.Count} 个场景执行完毕，无异常");
            return 0;
        }

        var parts = new List<string>();
        if (failed > 0) parts.Add($"{failed} 个抛异常");
        if (selfReportedFailures > 0) parts.Add($"{selfReportedFailures} 个自报不达标");
        Console.WriteLine($"❌ {totalFailed}/{scenarios.Count} 个场景未通过（{string.Join("、", parts)}）");
        // 退出码必须非 0：CI/脚本据此判定，否则"跑完就算过"。
        return 1;
    }
}
