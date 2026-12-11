using System;
using System.Collections.Generic;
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

    public MainForm()
    {
        // 设计器约定：构造函数第一件事就是 InitializeComponent()（布局全在 Designer.cs）
        InitializeComponent();

        // 关窗时先取消正在跑的场景；Disposed 再兜底（幂等）。
        FormClosing += (_, __) => CancelRunningScenario();
        Disposed += (_, __) => { CancelRunningScenario(); DisposeSandbox(); };
    }

    /// <summary>
    /// 场景按钮是"内容"（由 ScenarioCatalog 决定），在 OnLoad 里创建：
    /// 容器/布局在 Designer 中声明；设计器打开时不会出现一批不可序列化的运行时按钮。
    /// </summary>
    private void BuildScenarioButtons()
    {
        if (_buttonPanel.Controls.Count > 0) return;   // OnLoad 只跑一次，这里防御式幂等
        foreach (var scenario in ScenarioCatalog.All)
        {
            var btn = new Button
            {
                Text = scenario.Title + (scenario.RequiresRealDevice ? "  (需真机)" : string.Empty),
                Width = _buttonPanel.Width - 28,
                Height = 46,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                Tag = scenario,
            };
            // ToolTip 里放"这个场景回答什么问题"——按钮本身保持简短。
            _toolTip.SetToolTip(btn, scenario.Description);
            btn.Click += async (_, __) => await RunScenarioAsync(scenario).ConfigureAwait(true);
            _buttonPanel.Controls.Add(btn);
        }
    }

    private void OnClearClick(object sender, EventArgs e) => _output.Clear();

    private void OnTopBarResize(object sender, EventArgs e)
        => _clearButton.Left = _topBar.Width - _clearButton.Width - 8;

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        BuildScenarioButtons();

        // ⚠️ **必须在后台线程打开设备**（3.0.0 的一个已知产品缺陷）：
        //   ZL.License 首次取机器指纹走 WMI 的 sync-over-async，在 WinForm UI 线程上会死锁
        //   （dotnet-stack 实测栈：MachineFingerprint.GetCurrent → TaskAwaiter.GetResult）。
        //   线程池上没有 SynchronizationContext ⇒ 不死锁（首次约 1–3 秒）。
        //   3.0.1 已把 WMI 换成注册表/固件表（同步、毫秒级），届时此约束自然消失。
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
        // 同一时间只允许一个场景在跑：避免两次点击的输出交错。
        //
        // ⚠️ 取消/释放的顺序有讲究（实测确认过，但这里仍然写"安全序"）：
        //   · 先 Cancel：让正在 await 的场景尽快抛 OperationCanceledException；
        //   · **不立即 Dispose**：旧场景可能仍在 `Task.Delay(ct)` 里持有该 token。
        //     实测 .NET 的 CTS 在 Cancel→Dispose 紧邻时仍返回 canceled（300/300 轮），
        //     但"依赖实现细节"不是好设计 ⇒ 延后到本方法末尾再释放上一轮的 CTS。
        var previous = _cts;
        previous?.Cancel();

        _cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = _cts.Token;

        AppendLine(string.Empty);
        AppendLine(new string('═', 68));
        AppendLine(scenario.Title);
        AppendLine(new string('═', 68));

        try
        {
            // ⚠️ 场景整体放线程池执行，原因有两条：
            //   ① 3.0.0 的 ZL.License 首次取指纹是 WMI 的 sync-over-async，UI 线程上会死锁；
            //   ② 场景里有同步 PLC 读写（真实设备可能秒级超时），放 UI 线程会卡住窗口。
            //   日志回调用 AppendLine 编排回 UI 线程；场景本身不碰任何控件。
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
        finally
        {
            // 此时旧场景（若有）已因 Cancel 而退出，可以安全释放上一轮的 CTS。
            // 本轮 CTS 保留在字段上，供下一次点击 Cancel。
            previous?.Dispose();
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
