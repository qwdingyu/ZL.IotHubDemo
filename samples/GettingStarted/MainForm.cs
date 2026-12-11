#if WINDOWS_FORMS
using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ZL.IotHub.Sample.GettingStarted;

/// <summary>
/// 引导页主窗口：左侧是场景按钮，右侧是输出。
///
/// <para>
/// ── 为什么长这样（而不是一个列表 + 一堆文件）────────────────────────────
/// 客户打开就一个窗口：左边点哪个、右边看到什么，不用先理解项目结构。
/// 旧结构下 12 个工程各有一个入口，客户第一反应是"我该跑哪个"。
/// </para>
/// <para>
/// ⚠️ 这里是**唯一的** UI 代码。场景逻辑全在 Scenarios/ 下，
/// 加场景不需要改本文件（只改 ScenarioCatalog 一行）。
/// </para>
/// </summary>
internal sealed class MainForm : Form
{
    private readonly TextBox _output;
    private readonly Button _clearButton;
    private readonly FlowLayoutPanel _buttonPanel;
    private CancellationTokenSource _cts;

    public MainForm()
    {
        Text = "ZL.IotEngine 引导示例";
        Width = 1000;
        Height = 640;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(760, 480);

        // ── 右侧：输出区 ──
        _output = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(30, 30, 30),
            ForeColor = Color.Gainsboro,
            Font = new Font("Consolas", 9.5f),
        };

        // ── 顶部工具条：清空 / 提示 ──
        var topBar = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(6, 5, 6, 0) };
        var title = new Label
        {
            // ⚠️ 文案必须与实际一致：01-09 走进程内虚拟 PLC（零依赖），
            //   只有 10 需要真机 —— 所以不能笼统写"全部都不需要 PLC"（会误导）。
            Text = "选左边一个场景 → 看右边输出。01–09 用进程内虚拟 PLC，开箱即跑；10 需要真实设备。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Location = new Point(8, 9),
        };
        _clearButton = new Button
        {
            Text = "清空",
            Width = 72,
            Height = 24,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        _clearButton.Click += (_, __) => _output.Clear();
        topBar.Controls.Add(title);
        topBar.Controls.Add(_clearButton);
        topBar.Resize += (_, __) => _clearButton.Left = topBar.Width - _clearButton.Width - 8;
        _clearButton.Left = topBar.Width - _clearButton.Width - 8;

        // ── 左侧：场景按钮 ──
        _buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 260,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(8),
        };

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
            var tip = new ToolTip { AutoPopDelay = 15000, InitialDelay = 300 };
            tip.SetToolTip(btn, scenario.Description);
            btn.Click += async (_, __) => await RunScenarioAsync(scenario).ConfigureAwait(true);
            _buttonPanel.Controls.Add(btn);
        }

        Controls.Add(_output);
        Controls.Add(_buttonPanel);
        Controls.Add(topBar);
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
            await scenario.RunAsync(AppendLine, token).ConfigureAwait(true);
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
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendLine), text);
            return;
        }
        _output.AppendText(text + Environment.NewLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // 与 RunScenarioAsync 同一顺序：先 Cancel 通知场景退出，再 Dispose。
            // 关窗时若仍有场景在跑，Cancel 会让它在下一个 await 点抛 OCE 并走 catch，
            // 从而释放它自己持有的设备（各场景都用 `using` 管设备生命周期）。
            var cts = _cts;
            _cts = null;
            if (cts != null)
            {
                try { cts.Cancel(); } catch { /* 已释放则忽略 */ }
                try { cts.Dispose(); } catch { /* 同上 */ }
            }
        }
        base.Dispose(disposing);
    }
}
#endif
