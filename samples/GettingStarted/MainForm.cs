using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted;

/// <summary>
/// 引导页主窗口：左侧场景按钮，右侧**上交互、下日志**。
///
/// <para>
/// ── 为什么长这样（而不是一个列表 + 一堆文件）────────────────────────────
/// 客户打开就一个窗口：左边点哪个、上边动手试、下边看到发生了什么，
/// 不用先理解项目结构。
/// </para>
/// <para>
/// ⚠️ 场景逻辑全在 Scenarios/ 下；交互区是可复用的 <see cref="TagWorkbenchControl"/>，
/// 加场景不需要改本文件（只改 ScenarioCatalog 一行）。
/// </para>
/// <para>
/// ── 布局文件 ─────────────────────────────────────────────────────────
/// 窗体与控件全部在 <c>MainForm.Designer.cs</c>（Visual Studio 设计器可打开）；
/// 本文件只放行为逻辑（无 UI 构造代码）。
/// </para>
/// </summary>
internal sealed partial class MainForm : Form
{
    private IotDevice _sandbox;
    private CancellationTokenSource _cts;
    private readonly SemaphoreSlim _scenarioGate = new(1, 1);
    private bool _closing;

    public MainForm()
    {
        // 设计器约定：构造函数第一件事就是 InitializeComponent()（布局全在 Designer.cs）
        InitializeComponent();

#if NETFRAMEWORK
        ApplyHighDpiScalingOnNetFramework();
#endif

        // 关窗时先取消正在跑的场景；Disposed 再兜底（幂等）。
        FormClosing += (_, __) => { _closing = true; CancelRunningScenario(); };
        Disposed += (_, __) => { CancelRunningScenario(); DisposeSandbox(); };
    }

    /// <summary>设计基线：与 <c>MainForm.Designer.cs</c> 的 <c>AutoScaleDimensions</c> 保持一致（96 DPI 行高 15）。</summary>
    private static readonly SizeF DesignAutoScaleDimensions = new SizeF(7F, 15F);

    /// <summary>
    /// .NET Framework + DPI 感知（app.manifest）下的高 DPI 缩放；96 DPI 或 .NET 8 上不执行任何操作。
    /// <para>
    /// 实测（125%，2026-12-12）：Framework 在 <c>InitializeComponent</c> 里赋 <c>AutoScaleMode=Font</c> 与
    /// <c>Font</c> 时，会把设计基线 (7,15) 改写成"当前字体度量"(8,20)，且再赋 (7,15) 也会被钳回 (8,20)
    /// ⇒ 自动缩放永远不触发 ⇒ 窗口保持 1000×640 而字体已按 DPI 放大 ⇒ 控件变挤、按钮文字被截。
    /// .NET 8 没有这个行为（会正常缩放到 1140×838）。
    /// </para>
    /// <para>
    /// 做法：按"当前字体度量 / 设计基线"显式缩放一次，得到与 .NET 8 相同的几何（实测 1140×838）。
    /// 只在 .NET Framework 编译，避免影响 .NET 8 已正确的路径。
    /// </para>
    /// </summary>
#if NETFRAMEWORK
    private void ApplyHighDpiScalingOnNetFramework()
    {
        var current = CurrentAutoScaleDimensions;
        if (current.IsEmpty || current == DesignAutoScaleDimensions) return;
        Scale(new SizeF(
            current.Width / DesignAutoScaleDimensions.Width,
            current.Height / DesignAutoScaleDimensions.Height));
    }
#endif

    /// <summary>
    /// 场景按钮是"内容"（由 ScenarioCatalog 决定），在 OnLoad 里创建：
    /// 选项卡/页面/容器在 Designer 中声明；设计器打开时不会出现不可序列化的运行时按钮。
    /// </summary>
    private void BuildScenarioMenu()
    {
        if (_basicsPanel.Controls.Count > 0) return;   // OnLoad 只跑一次，这里防御式幂等
        var panels = new Dictionary<ScenarioCategory, FlowLayoutPanel>
        {
            [ScenarioCategory.Basics] = _basicsPanel,
            [ScenarioCategory.Engine] = _enginePanel,
            [ScenarioCategory.Operations] = _operationsPanel,
            [ScenarioCategory.Industry] = _industryPanel,
        };

        foreach (var panel in panels.Values)
            panel.Resize += (_, __) => ResizeScenarioButtons(panel);

        // 运行时创建的按钮不经过 Designer 的自动缩放 ⇒ 高度/内边距随字体行高缩放：
        // 设计行高 15（96 DPI）；两行文字（如「需仿真器」）在 125% / 150% 下也不会被截断。
        var lineHeight = Math.Max(1, Font.Height);
        int buttonHeight = Math.Max(46, (int)Math.Round(46 * lineHeight / 15f));
        int buttonPadding = Math.Max(8, (int)Math.Round(8 * lineHeight / 15f));

        foreach (var scenario in ScenarioCatalog.All)
        {
            var requirement = scenario.RequiresSimulator ? "\n需仿真器"
                : scenario.RequiresRealDevice ? "\n需真机" : string.Empty;
            var panel = panels[scenario.Category];
            var btn = new Button
            {
                Text = scenario.Title + requirement,
                Width = 100,
                Height = buttonHeight,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(buttonPadding, 0, 0, 0),
                Tag = scenario,
            };
            // ToolTip 里放"这个场景回答什么问题"——按钮本身保持简短。
            _toolTip.SetToolTip(btn, scenario.Description);
            btn.Click += async (_, __) => await RunScenarioAsync(scenario).ConfigureAwait(true);
            panel.Controls.Add(btn);
        }

        foreach (var panel in panels.Values)
            ResizeScenarioButtons(panel);
    }

    /// <summary>TabPage 完成布局后按钮才拿到最终宽度；仅调整尺寸，不改变场景内容。</summary>
    private static void ResizeScenarioButtons(FlowLayoutPanel panel)
    {
        // 用面板的实际内区宽度（已扣除随 DPI 缩放的内边距），任何缩放下都不会出现横向滚动条。
        int width = Math.Max(100, panel.ClientSize.Width - panel.Padding.Horizontal);
        foreach (Control control in panel.Controls)
            if (control is Button button)
                button.Width = width;
    }

    private void OnClearClick(object sender, EventArgs e) => _output.Clear();

    private void OnTopBarResize(object sender, EventArgs e)
        => _clearButton.Left = _topBar.Width - _clearButton.Width - 8;

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        BuildScenarioMenu();

        // ⚠️ **必须在后台线程打开设备**（3.0.0 的一个已知产品缺陷）：
        //   ZL.License 首次取机器指纹走 WMI 的 sync-over-async，在 WinForm UI 线程上会死锁
        //   （dotnet-stack 实测栈：MachineFingerprint.GetCurrent → TaskAwaiter.GetResult）。
        //   线程池上没有 SynchronizationContext ⇒ 不死锁（首次约 1–3 秒）。
        //   3.1.0 已把 WMI 换成注册表/固件表（同步、毫秒级），此约束自然消失；
        //   仍保留 Task.Run，避免真实设备秒级超时卡界面。
        //   沙箱设备只创建一次，生命周期归本窗体；场景里的设备仍由各场景 using 自行释放。
        _workbench.ShowStatus("正在准备演示设备（首次会取机器指纹，约 1–3 秒）…");
        try
        {
            var sandbox = await Task.Run(() => CreateSandboxDevice()).ConfigureAwait(true);
            if (IsDisposed)
            {
                // 用户在"首次取指纹 1–3 秒"内就关窗：新设备还没挂到字段上，必须在这里释放
                try { sandbox.Dispose(); } catch { /* 忽略 */ }
                return;
            }

            _sandbox = sandbox;
            _workbench.UseSandbox(_sandbox, "virtual 演示设备（独立于场景，随便写）");
            // 闭包捕获局部变量：关窗时 DisposeSandbox 会把字段置 null，不能让 Task 读到 null
            var seedTarget = sandbox;
            var seedError = await Task.Run(() => SeedSandbox(seedTarget)).ConfigureAwait(true);
            _workbench.ShowStatus(
                seedError == null
                    ? "✅ 演示设备已就绪：选中一行 → 填值 → 「写入并读回」"
                    : "⚠️ 演示初值写入部分失败：" + seedError,
                seedError == null ? TagWorkbenchControl.WorkbenchStatus.Success
                                  : TagWorkbenchControl.WorkbenchStatus.Error);
        }
        catch (Exception ex)
        {
            // 沙箱打不开不应该让窗口起不来：只在状态行说明（场景仍可运行）
            _workbench.ShowStatus("演示设备打开失败：" + ex.Message,
                TagWorkbenchControl.WorkbenchStatus.Error);
        }
    }

    private static IotDevice CreateSandboxDevice()
    {
        var cfg = new DeviceConfig();
        cfg.SetParam("DeviceId", "WORKBENCH");
        cfg.SetParam("Protocol", "virtual");
        cfg.SetParam("ReadInterval", 100);
        cfg.SetParam("Tags", new List<TagItem>
        {
            // 五种类型 + 一个只读点：把"写入/只读/质量码"都演示到
            new TagItem { Id = "RUN",   Address = "D0",  DataTypeCode = "bool",  AccessMode = AccessMode.ReadWrite, ScanRate = 100 },
            new TagItem { Id = "COUNT", Address = "D2",  DataTypeCode = "short", AccessMode = AccessMode.ReadWrite, ScanRate = 100 },
            new TagItem { Id = "TOTAL", Address = "D4",  DataTypeCode = "int",   AccessMode = AccessMode.ReadWrite, ScanRate = 100 },
            new TagItem { Id = "TEMP",  Address = "D8",  DataTypeCode = "float", AccessMode = AccessMode.ReadWrite, ScanRate = 100 },
            new TagItem { Id = "LIMIT", Address = "D12", DataTypeCode = "short", AccessMode = AccessMode.ReadOnly,  ScanRate = 100 },
        });
        return IotDevice.Open(cfg);
    }

    private static string SeedSandbox(IotDevice device)
    {
        // 虚拟设备初值全 0，表格一打开看不出"在动" ⇒ 先写几个已知值。
        // 失败不阻塞窗口（返回文本由状态行显示），也不掩盖。
        var failures = new List<string>();
        var w1 = device.Write("RUN", true);           if (!w1.IsSuccess) failures.Add("RUN: " + w1.Message);
        var w2 = device.Write("COUNT", (short)12345); if (!w2.IsSuccess) failures.Add("COUNT: " + w2.Message);
        var w3 = device.Write("TOTAL", 100000);       if (!w3.IsSuccess) failures.Add("TOTAL: " + w3.Message);
        var w4 = device.Write("TEMP", 42.5f);         if (!w4.IsSuccess) failures.Add("TEMP: " + w4.Message);
        return failures.Count == 0 ? null : string.Join("；", failures);
    }

    private async Task RunScenarioAsync(IScenario scenario)
    {
        // 先取消旧场景，再等它真正退出；等待发生在 UI 线程的 await 中，窗口仍可响应。
        var previous = _cts;
        previous?.Cancel();

        await _scenarioGate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (_closing || IsDisposed)
                return;

            // 旧场景已退出，可以安全释放它的 CTS；新场景使用独立 token。
            previous?.Dispose();
            _cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var token = _cts.Token;

            AppendLine(string.Empty);
            AppendLine(new string('═', 68));
            AppendLine(scenario.Title);
            AppendLine(new string('═', 68));

            try
            {
                // 场景整体放线程池执行：避免同步 PLC IO/旧版 License 指纹阻塞 UI。
                await Task.Run(() => scenario.RunAsync(AppendLine, token)).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                AppendLine("⚠️ 已取消（可能是又点了别的场景，或超时 2 分钟）。");
            }
            catch (Exception ex)
            {
                // 不吞异常：把类型和消息显示给客户，同时保留堆栈供反馈。
                AppendLine($"❌ 场景抛出异常：{ex.GetType().Name}: {ex.Message}");
                AppendLine(ex.StackTrace ?? string.Empty);
            }
        }
        finally
        {
            _scenarioGate.Release();
        }
    }

    private void AppendLine(string text)
    {
        // 场景跑在线程池上：这里负责把日志编排回 UI 线程。
        // 关窗后可能仍有最后几行日志到达 ⇒ 句柄已销毁时直接丢弃，不能抛。
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            if (!IsHandleCreated) return;
            try { BeginInvoke(new Action<string>(AppendLine), text); }
            catch (InvalidOperationException) { /* 窗口正在关闭 */ }
            return;
        }
        try { _output.AppendText(text + Environment.NewLine); }
        catch (ObjectDisposedException) { /* 窗体正在销毁 */ }
        catch (InvalidOperationException) { /* 句柄已销毁 */ }
    }

    /// <summary>取消正在跑的场景（可重复调用）。</summary>
    private void CancelRunningScenario()
    {
        var cts = _cts;
        _cts = null;
        if (cts == null) return;

        // 与 RunScenarioAsync 同一顺序：先 Cancel 通知场景退出，再 Dispose。
        // Cancel 会让场景在下一个 await 点抛 OCE 并走 catch，从而释放它自己持有的设备。
        try { cts.Cancel(); } catch { /* 已释放则忽略 */ }
        try { cts.Dispose(); } catch { /* 同上 */ }
    }

    /// <summary>释放宿主持有的沙箱设备（可重复调用）；控件自己打开的设备由控件释放。</summary>
    private void DisposeSandbox()
    {
        try { _sandbox?.Dispose(); } catch { /* 忽略 */ }
        _sandbox = null;
    }
}
