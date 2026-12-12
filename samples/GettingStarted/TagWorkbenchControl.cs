using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ZL.IotAbstraction.Abstractions;
using ZL.IotAbstraction.Tag;
using ZL.IotEngine.Orchestration;

namespace ZL.IotHub.Sample.GettingStarted;

/// <summary>
/// 点表工作台：绑定一台 <see cref="IotDevice"/>，像 HMI 一样看值 / 写值 / 读回。
///
/// <para>
/// ── 为什么是这个形态（而不是一堆输入框）──────────────────────────────
/// 用户真正想体会的是"上位机操作 PLC 的便利"：一眼看到整张点表（值/质量/时间），
/// 选中一行、填一个值、点一下，就能写完并看到读回结果。
/// ⇒ 一个 DataGridView + 一个值输入框 + 三个按钮，就是最小可用形态。
/// </para>
/// <para>
/// ── 复用到你自己的项目（一行）─────────────────────────────────────────
/// <code>
/// var dev = IotDevice.Open("你的设备.xml");
/// workbench.Bind(dev, "产线 A");   // 点表、类型、只读/读写全部自动识别
/// </code>
/// 控件**不假设**协议：virtual / S7 / Modbus / OPC UA 都用同一套标签语义。
/// </para>
/// <para>
/// ── 生命周期（刻意的所有权规则）──────────────────────────────────────
/// · <see cref="UseSandbox"/> 绑的设备由**宿主**创建与释放（控件只借用）；
/// · 通过"打开配置…"由控件自己打开的设备，控件在切换/销毁时**自己释放**；
/// · 任何时刻表格只指向一台设备，切换时"先绑新的、再释放旧的"，不会出现指向已释放设备。
/// </para>
/// <para>
/// ── 布局文件 ─────────────────────────────────────────────────────────
/// 所有控件、列、尺寸都在 <c>TagWorkbenchControl.Designer.cs</c>（Visual Studio 设计器可打开）；
/// 本文件只放行为逻辑（无 UI 构造代码）。
/// </para>
/// </summary>
public partial class TagWorkbenchControl : UserControl
{
    private readonly BindingList<TagRow> _rows = new();

    private IotDevice _device;          // 当前绑定的设备（可能与 _sandbox 相同）
    private IotDevice _sandbox;         // 宿主提供的演示设备（控件不释放）
    private string _sandboxCaption;
    private bool _ownsDevice;           // true = 该设备由本控件打开，需要本控件释放
    private TagRow _selected;
    private bool _busy;
    private bool _disposed;
    private string _lastDir;
    private string _currentConfigPath;   // 当前由"打开配置"打开的路径（用于同文件重载）
    // 输入框"最近一次由程序同步进去的值"：只有它没被用户改过时才允许后续自动同步，
    // 否则会覆盖用户正在输入的内容。
    private string _syncedValue = string.Empty;
    // 非 Application.Run 宿主里为本控件补建的 WinForms 同步上下文（见 EnsureUiContext）。
    private SynchronizationContext _uiContext;

    /// <summary>状态行语义（只影响颜色，不影响逻辑）。</summary>
    public enum WorkbenchStatus
    {
        /// <summary>普通提示。</summary>
        Info,
        /// <summary>操作成功。</summary>
        Success,
        /// <summary>操作失败 / 输入非法。</summary>
        Error,
    }

    public TagWorkbenchControl()
    {
        // 设计器约定：构造函数第一件事就是 InitializeComponent()（布局全在 Designer.cs）
        InitializeComponent();
        _grid.DataSource = _rows;
        // 本控件"自己打开"的设备必须在这里释放；宿主借出的沙箱不碰（归宿主）。
        Disposed += (_, __) => ReleaseOwnedDevice();
    }

    /// <summary>把工作台绑到宿主提供的演示设备上（控件只借用，不释放）。</summary>
    public void UseSandbox(IotDevice sandbox, string caption)
    {
        if (sandbox == null) throw new ArgumentNullException(nameof(sandbox));
        _sandbox = sandbox;
        _sandboxCaption = caption ?? "演示设备";
        Bind(sandbox, _sandboxCaption, takeOwnership: false);
    }

    /// <summary>
    /// 绑定一台设备（点表从 <see cref="IotDevice.Tags"/> 自动读取）。
    /// <paramref name="takeOwnership"/> = true 时，切换/销毁本控件会释放该设备。
    /// </summary>
    public void Bind(IotDevice device, string caption, bool takeOwnership = false)
    {
        if (device == null) throw new ArgumentNullException(nameof(device));
        // 已销毁还调用 Bind 属于宿主编程错误：显式抛，避免 takeOwnership=true 的设备被静默泄漏
        if (_disposed) throw new ObjectDisposedException(nameof(TagWorkbenchControl));
        if (_busy) { ShowStatus("正在读写，稍后再切换设备", WorkbenchStatus.Error); return; }
        BindCore(device, caption, takeOwnership);
    }

    private void BindCore(IotDevice device, string caption, bool takeOwnership)
    {
        var old = _device;
        var oldOwned = _ownsDevice;

        // 先停刷新，再换表格数据：避免一次 tick 落到旧设备上
        _timer.Stop();
        _selected = null;

        // 大点表（几千点）逐条 Add 会触发同样多次 ListChanged ⇒ 绑定期静默，最后 Reset 一次
        _rows.RaiseListChangedEvents = false;
        try
        {
            _rows.Clear();
            foreach (var tag in device.Tags.OrderBy(t => t.Id, StringComparer.OrdinalIgnoreCase))
                _rows.Add(new TagRow(tag));
        }
        finally
        {
            _rows.RaiseListChangedEvents = true;
            _rows.ResetBindings();
        }

        _device = device;
        _ownsDevice = takeOwnership;
        if (!takeOwnership) _currentConfigPath = null;   // 借用的设备不参与"同文件重载"判断
        _deviceLabel.Text = "交互区 · " + (caption ?? "设备") + $"（{_rows.Count} 点" +
                            (device.IsConnected ? "）" : " · 未连接）");
        // 窄窗口下标题会以省略号收尾（AutoEllipsis）：悬停看全，避免"被省略就不知道绑的是谁"。
        _statusTip.SetToolTip(_deviceLabel, _deviceLabel.Text);

        _timer.Enabled = _autoRefresh.Checked;
        // 绑定时全量填一次（5000 点实测 ~190ms，一次性）；之后 1s tick 只刷可见行，避免大表卡 UI
        RefreshFromCache(allRows: true);

        if (_grid.Rows.Count > 0)
        {
            _grid.Rows[0].Selected = true;
            _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }
        else
        {
            _selectedLabel.Text = "（点表为空：检查配置里的 TagItem）";
        }

        // 新的已就位，才释放旧的自有设备（顺序反过来会出现"表格指向已释放设备"）
        if (oldOwned && !ReferenceEquals(old, device))
        {
            try { old?.Dispose(); } catch { /* 旧设备释放失败不影响新绑定 */ }
        }
    }

    /// <summary>解绑并停止刷新；若当前设备是控件打开的，一并释放（宿主借出的不释放）。</summary>
    public void Unbind()
    {
        if (_disposed) { ReleaseOwnedDevice(); return; }

        _timer.Stop();
        var old = _device;
        var owned = _ownsDevice;
        _device = null;
        _ownsDevice = false;
        _selected = null;
        _rows.Clear();
        _deviceLabel.Text = "交互区 · 未绑定设备";
        _statusTip.SetToolTip(_deviceLabel, _deviceLabel.Text);
        _selectedLabel.Text = "（未选中点位）";
        _valueBox.Clear();
        _syncedValue = string.Empty;
        if (owned)
        {
            try { old?.Dispose(); } catch { /* 忽略 */ }
        }
    }

    /// <summary>
    /// 打开一份单设备配置（XML/JSON）并绑定；失败时保留当前设备。
    /// <para>
    /// ⚠️ 内部用线程池打开：3.0.0 的 ZL.License 首次取指纹是 WMI sync-over-async，
    /// 在 UI 线程上会死锁（3.0.1 换成注册表后不再需要，但线程池对真实设备也更好）。
    /// </para>
    /// </summary>
    public async Task OpenConfigAsync(string path)
    {
        EnsureUiContext();
        if (_busy) { ShowStatus("正在读写，稍后再切换设备", WorkbenchStatus.Error); return; }
        if (string.IsNullOrWhiteSpace(path)) { ShowStatus("❌ 配置文件路径为空", WorkbenchStatus.Error); return; }

        string fullPath;
        try { fullPath = Path.GetFullPath(path); }
        catch (Exception ex) { ShowStatus("❌ 配置路径非法：" + ex.Message, WorkbenchStatus.Error); return; }
        if (!File.Exists(fullPath))
        {
            ShowStatus("❌ 配置文件不存在：" + fullPath, WorkbenchStatus.Error);
            return;
        }

        // 用户改完 XML 想重新加载同一份文件：此时旧实例还占着 DeviceId，
        // IotDevice.Open 会拒绝（"已被另一个 IotDevice.Open 持有"）⇒ 先释放自有的旧实例。
        // 沙箱是宿主借出的（_ownsDevice=false），不会被这里释放。
        if (_ownsDevice && string.Equals(fullPath, _currentConfigPath, StringComparison.OrdinalIgnoreCase))
            Unbind();

        SetBusy(true);
        ShowStatus("正在打开 " + Path.GetFileName(fullPath) + " …");
        try
        {
            IotDevice device;
            try
            {
                // 配置非法（协议拼错/点表缺失）会抛；连接失败不抛（IsConnected=false + LastError）
                device = await Task.Run(() => IotDevice.Open(fullPath)).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                ShowStatus($"❌ 打开失败（{Path.GetFileName(fullPath)}）：{ex.Message}", WorkbenchStatus.Error);
                return;   // 当前设备与表格保持不变
            }

            // 打开是异步的：期间用户可能已关窗 ⇒ 不能把新设备绑定到已销毁的控件上
            if (_disposed)
            {
                try { device.Dispose(); } catch { /* 忽略 */ }
                return;
            }

            var caption = Path.GetFileName(fullPath);
            try
            {
                BindCore(device, caption, takeOwnership: true);
            }
            catch (Exception ex)
            {
                // 绑定失败：新设备要释放，否则泄漏授权名额/连接
                try { device.Dispose(); } catch { /* 忽略 */ }
                ShowStatus($"❌ 绑定失败（{caption}）：{ex.Message}", WorkbenchStatus.Error);
                return;
            }

            _currentConfigPath = fullPath;
            ShowStatus(device.IsConnected
                    ? $"✅ 已加载 {caption}（{device.Tags.Count} 点）"
                    : $"⚠️ 已加载 {caption}，但未连接：{device.LastError}",
                device.IsConnected ? WorkbenchStatus.Success : WorkbenchStatus.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>供宿主反馈状态（例如沙箱设备创建失败）。</summary>
    public void ShowStatus(string text, WorkbenchStatus status = WorkbenchStatus.Info)
    {
        if (_disposed) return;
        _statusLabel.Text = text ?? string.Empty;
        // 单行状态栏会省略长错误；悬停显示全文，避免"看不到下一步"。
        _statusTip.SetToolTip(_statusLabel, text ?? string.Empty);
        _statusLabel.ForeColor = status switch
        {
            WorkbenchStatus.Success => Color.SeaGreen,
            WorkbenchStatus.Error => Color.Firebrick,
            _ => SystemColors.ControlText,
        };
    }

    /// <summary>
    /// 保证本控件异步入口在 <c>await</c> 之后回到 UI 线程。
    /// <para>
    /// 标准宿主（<c>Application.Run</c>）里本方法是空操作：WinForms 已在 UI 线程装好同步上下文。
    /// 但用 <c>Application.DoEvents</c> 驱动的程序里，首个 <c>DoEvents</c> 返回后该上下文会被卸载
    /// ⇒ <c>ConfigureAwait(true)</c> 让续体落在线程池 ⇒ 跨线程改 Label / ToolTip；
    /// 关窗时 UI 线程与该线程池线程在 ToolTip 上互相等待（2026-12-12 线程栈实测死锁）。
    /// </para>
    /// </summary>
    private void EnsureUiContext()
    {
        if (InvokeRequired || SynchronizationContext.Current is WindowsFormsSynchronizationContext) return;
        _uiContext ??= new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(_uiContext);
    }

    private void OnUseSandboxClick(object sender, EventArgs e)
    {
        if (_sandbox == null)
        {
            ShowStatus("宿主没有提供演示设备", WorkbenchStatus.Error);
            return;
        }
        Bind(_sandbox, _sandboxCaption, takeOwnership: false);
        ShowStatus("✅ 已切回演示设备（virtual）", WorkbenchStatus.Success);
    }

    private async void OnOpenConfigClick(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "打开设备配置（单设备 XML / JSON）",
            Filter = "设备配置 (*.xml;*.json)|*.xml;*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(_lastDir) ? _lastDir : Environment.CurrentDirectory,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _lastDir = Path.GetDirectoryName(dialog.FileName);
        try
        {
            await OpenConfigAsync(dialog.FileName);
        }
        catch (Exception ex)
        {
            // async void 不能把异常抛给消息循环（会弹应用级异常框）
            ShowStatus($"❌ 打开配置异常：{ex.GetType().Name}: {ex.Message}", WorkbenchStatus.Error);
        }
    }

    private void OnAutoRefreshChanged(object sender, EventArgs e)
        => _timer.Enabled = _autoRefresh.Checked && _device != null;

    private void OnRefreshTick(object sender, EventArgs e) => RefreshFromCache();

    private void OnSelectionChanged(object sender, EventArgs e)
    {
        if (_grid.CurrentRow?.DataBoundItem is not TagRow row)
        {
            _selected = null;
            _selectedLabel.Text = "（未选中点位）";
            SetEditingEnabled(false);
            return;
        }

        _selected = row;
        _selectedLabel.Text = $"{row.Id}（{row.Type}，{row.Access}）";
        SetValueBox(row.Value, force: true);
        SetEditingEnabled(!_busy);

        if (!row.IsWritable)
            ShowStatus($"ℹ️ {row.Id} 是只读点位（AccessMode=ReadOnly）；改点表为 ReadWrite 后可写");
    }

    private void OnCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var property = _grid.Columns[e.ColumnIndex].DataPropertyName;
        var text = Convert.ToString(e.Value, CultureInfo.InvariantCulture);

        if (property == nameof(TagRow.Quality))
        {
            // 质量码是"值可不可信"的唯一判据：非 Good 必须一眼可见
            if (!string.IsNullOrEmpty(text) && text != "Good" && text != TagRow.Placeholder)
            {
                e.CellStyle.ForeColor = Color.Firebrick;
                e.CellStyle.SelectionForeColor = Color.White;
            }
        }
        else if (property == nameof(TagRow.Value) && text == TagRow.Placeholder)
        {
            e.CellStyle.ForeColor = Color.Gray;
        }
    }

    private async void OnReadClick(object sender, EventArgs e)
    {
        EnsureUiContext();
        var device = _device;
        var row = _selected;
        if (_busy || device == null || row == null) return;

        SetBusy(true);
        try
        {
            // 同步读会阻塞（真实设备可能有秒级超时）⇒ 放到线程池，再回 UI 线程更新
            var result = await Task.Run(() => device.Read<object>(row.Id)).ConfigureAwait(true);
            ShowStatus(result.IsSuccess
                    ? $"✅ 穿透读 {row.Id} = {FormatValue(result.Content)}（实时值，已产生一次 PLC IO）"
                    : $"❌ 穿透读失败〔{result.Kind}〕：{result.Message}",
                result.IsSuccess ? WorkbenchStatus.Success : WorkbenchStatus.Error);
        }
        catch (ObjectDisposedException)
        {
            ShowStatus("设备已释放，操作取消", WorkbenchStatus.Error);
        }
        catch (Exception ex)
        {
            ShowStatus($"❌ 操作异常：{ex.GetType().Name}: {ex.Message}", WorkbenchStatus.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnWriteClick(object sender, EventArgs e)
    {
        EnsureUiContext();
        var device = _device;
        var row = _selected;
        if (_busy || device == null || row == null) return;
        if (!row.IsWritable)
        {
            ShowStatus($"❌ {row.Id} 是只读点位，不能写（AccessMode=ReadOnly）", WorkbenchStatus.Error);
            return;
        }

        var text = _valueBox.Text.Trim();
        if (text.Length == 0)
        {
            ShowStatus("请输入要写入的值", WorkbenchStatus.Error);
            return;
        }

        Type clrType;
        try
        {
            if (string.IsNullOrWhiteSpace(row.Tag.DataTypeCode))
            {
                ShowStatus("该点位没有配置 DataTypeCode，无法确定写入类型", WorkbenchStatus.Error);
                return;
            }
            clrType = PlcKit.GetTypeFromDataTypeCode(row.Tag.DataTypeCode);
        }
        catch (ArgumentException)
        {
            ShowStatus($"❌ 不支持的数据类型：{row.Tag.DataTypeCode}", WorkbenchStatus.Error);
            return;
        }

        // ── 两个实测过的输入陷阱，在控件层就挡住（不改产品）────────────────
        // ① bool 的 1/0：PlcKit 只认 true/false，现场用户习惯敲 1/0 ⇒ 归一
        if (clrType == typeof(bool))
        {
            switch (text.ToLowerInvariant())
            {
                case "1": case "true": case "on": case "yes": case "是": text = "true"; break;
                case "0": case "false": case "off": case "no": case "否": text = "false"; break;
                default:
                    ShowStatus("布尔值请输入 true/false（或 1/0）", WorkbenchStatus.Error);
                    return;
            }
        }
        // ② float "4,5"：逗号会被当千分位 ⇒ 静默变成 45（错值比报错更危险）
        else if ((clrType == typeof(float) || clrType == typeof(double)) && text.Contains(','))
        {
            ShowStatus("小数请用英文点号（如 4.5）：逗号会被当成千分位 ⇒ \"4,5\" 实际是 45",
                WorkbenchStatus.Error);
            return;
        }

        // 先按点表类型预转换：非法输入在本地就给出明确错误，不发给设备
        if (!PlcKit.TryConvert(clrType, text, out var converted, out var error))
        {
            ShowStatus($"❌ 输入不是合法的 {row.Type}：{error}", WorkbenchStatus.Error);
            return;
        }

        SetBusy(true);
        try
        {
            // T=object：写入值已是点表的真实类型；读回比对由门面内置（Matched）。
            // ⚠️ 放线程池执行：3.0.0 的授权门首次初始化是 WMI sync-over-async（UI 线程会死锁），
            //    且真实设备写入可能阻塞数秒。
            var result = await Task.Run(() => device.WriteAndVerifyAsync<object>(row.Id, converted))
                .ConfigureAwait(true);

            if (!result.WriteResult.IsSuccess)
            {
                ShowStatus($"❌ 写入失败〔{result.WriteResult.Kind}〕：{result.WriteResult.Message}",
                    WorkbenchStatus.Error);
            }
            else if (result.ReadResult == null || !result.ReadResult.IsSuccess)
            {
                ShowStatus("⚠️ 写入成功，但读回失败：" + (result.ReadResult?.Message ?? "读回结果为空"),
                    WorkbenchStatus.Error);
            }
            else if (result.Matched)
            {
                ShowStatus($"✅ 写入 {FormatValue(converted)} → 读回 {FormatValue(result.ReadBack)}（一致）",
                    WorkbenchStatus.Success);
                // 写入期间用户可能已切到别的行：只回填"仍是写入目标"的那一行
                if (ReferenceEquals(row, _selected))
                    SetValueBox(FormatValue(result.ReadBack), force: true);
            }
            else
            {
                // 写进去但读回不同：地址/类型/端序/双写覆盖，必须让用户看到
                ShowStatus($"⚠️ 写入 {FormatValue(converted)}，但读回 {FormatValue(result.ReadBack)}（不一致）",
                    WorkbenchStatus.Error);
            }

            RefreshFromCache();
        }
        catch (ObjectDisposedException)
        {
            ShowStatus("设备已释放，操作取消", WorkbenchStatus.Error);
        }
        catch (Exception ex)
        {
            ShowStatus($"❌ 操作异常：{ex.GetType().Name}: {ex.Message}", WorkbenchStatus.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>
    /// 从采集缓存刷新表格。
    /// <paramref name="allRows"/> = true：全量（绑定/首次填充，5000 点约 190ms，一次性）；
    /// false：只刷**可见行 + 选中行**（1s tick 用，大点表也只更新几十行，UI 始终顺滑）。
    /// 屏幕外的行在下一次滚动可见后的 tick 内更新（HMI 常见做法）。
    /// </summary>
    private void RefreshFromCache(bool allRows = false)
    {
        var device = _device;
        if (_disposed || device == null) return;

        try
        {
            if (allRows)
            {
                foreach (var row in _rows)
                    RefreshRow(row, device);
            }
            else
            {
                foreach (DataGridViewRow gridRow in _grid.Rows)
                {
                    if (!gridRow.Displayed && !ReferenceEquals(gridRow.DataBoundItem, _selected)) continue;
                    if (gridRow.DataBoundItem is TagRow row)
                        RefreshRow(row, device);
                }
            }
        }
        catch (ObjectDisposedException)
        {
            _timer.Stop();
        }
        catch (Exception ex)
        {
            _timer.Stop();
            ShowStatus("读取缓存失败（已停止刷新）：" + ex.Message, WorkbenchStatus.Error);
        }
    }

    private void RefreshRow(TagRow row, IotDevice device)
    {
        if (device.TryGetCached(row.Id, out var value, out var quality, out var timestamp))
        {
            row.Value = FormatValue(value);
            row.Quality = quality.ToString();
            row.Time = timestamp.ToString("HH:mm:ss");

            // 首轮缓存到达时把选中行的值补进输入框（只在不覆盖用户输入的前提下）
            if (ReferenceEquals(row, _selected))
                SetValueBox(row.Value, force: false);
        }
        else
        {
            row.Value = TagRow.Placeholder;
            row.Quality = TagRow.Placeholder;
            row.Time = TagRow.Placeholder;
        }
    }

    /// <summary>
    /// 把值同步进输入框。
    /// <para>
    /// <paramref name="force"/> = true：切换选中行/写入成功时**必须**刷新；
    /// false：定时刷新时只在"输入框仍是上次程序写入的值"时才更新 —— 否则会覆盖用户正在输入的内容。
    /// </para>
    /// </summary>
    private void SetValueBox(string value, bool force)
    {
        if (_disposed) return;   // 窗口已关，异步操作的最后一步不能再碰控件
        var text = value == TagRow.Placeholder ? string.Empty : value;
        if (!force && _valueBox.Text != _syncedValue) return;
        _valueBox.Text = text;
        _syncedValue = text;
    }

    private void SetEditingEnabled(bool enabled)
    {
        if (_disposed) return;
        var writable = enabled && _selected?.IsWritable == true;
        _valueBox.Enabled = writable;
        _writeButton.Enabled = writable;
        _readButton.Enabled = enabled && _selected != null;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        if (_disposed) return;   // Dispose 之后不再碰任何控件
        _openButton.Enabled = !busy;
        _sandboxButton.Enabled = !busy;
        SetEditingEnabled(!busy);
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private static string FormatValue(object value)
    {
        if (value == null) return TagRow.Placeholder;
        if (value is bool b) return b ? "True" : "False";
        if (value is byte[] bytes) return $"byte[{bytes.Length}]";
        // float/double 用默认格式（最短可回读），避免 2.36E-38 被 "0.###" 显示成 0
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? TagRow.Placeholder;
    }

    /// <summary>释放"自己打开的"设备；宿主借出的沙箱由宿主释放。可重复调用。</summary>
    private void ReleaseOwnedDevice()
    {
        _disposed = true;
        var old = _device;
        var owned = _ownsDevice;
        _device = null;
        _ownsDevice = false;
        if (owned)
        {
            try { old?.Dispose(); } catch { /* 忽略 */ }
        }
    }

    /// <summary>表格行模型（只读列 + 三个会刷新的值列）。</summary>
    private sealed class TagRow : INotifyPropertyChanged
    {
        public const string Placeholder = "—";

        private string _value = Placeholder;
        private string _quality = Placeholder;
        private string _time = Placeholder;

        public TagRow(TagItem tag)
        {
            Tag = tag;
            Id = tag.Id;
            Address = tag.Address ?? string.Empty;
            Type = string.IsNullOrWhiteSpace(tag.DataTypeCode)
                ? "?"
                : PlcDataTypeMap.Normalize(tag.DataTypeCode);
            Access = tag.AccessMode == AccessMode.ReadWrite ? "读写" : "只读";
            IsWritable = tag.AccessMode == AccessMode.ReadWrite;
        }

        public TagItem Tag { get; }
        public string Id { get; }
        public string Address { get; }
        public string Type { get; }
        public string Access { get; }
        public bool IsWritable { get; }

        public string Value
        {
            get => _value;
            set { if (_value == value) return; _value = value; Raise(nameof(Value)); }
        }

        public string Quality
        {
            get => _quality;
            set { if (_quality == value) return; _quality = value; Raise(nameof(Quality)); }
        }

        public string Time
        {
            get => _time;
            set { if (_time == value) return; _time = value; Raise(nameof(Time)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
