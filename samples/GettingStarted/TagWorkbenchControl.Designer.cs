using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace ZL.IotHub.Sample.GettingStarted
{
    partial class TagWorkbenchControl
    {
        private IContainer components = null;

        private TableLayoutPanel _headerLayout;
        private Label _deviceLabel;
        private Button _sandboxButton;
        private Button _openButton;
        private DataGridView _grid;
        private DataGridViewTextBoxColumn _colId;
        private DataGridViewTextBoxColumn _colAddress;
        private DataGridViewTextBoxColumn _colType;
        private DataGridViewTextBoxColumn _colAccess;
        private DataGridViewTextBoxColumn _colValue;
        private DataGridViewTextBoxColumn _colQuality;
        private DataGridViewTextBoxColumn _colTime;
        private TableLayoutPanel _bottomLayout;
        private Label _selectedLabel;
        private TextBox _valueBox;
        private Button _readButton;
        private Button _writeButton;
        private CheckBox _autoRefresh;
        private Label _statusLabel;
        private ToolTip _statusTip;
        private System.Windows.Forms.Timer _timer;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new Container();
            this._headerLayout = new TableLayoutPanel();
            this._deviceLabel = new Label();
            this._sandboxButton = new Button();
            this._openButton = new Button();
            this._grid = new DataGridView();
            this._colId = new DataGridViewTextBoxColumn();
            this._colAddress = new DataGridViewTextBoxColumn();
            this._colType = new DataGridViewTextBoxColumn();
            this._colAccess = new DataGridViewTextBoxColumn();
            this._colValue = new DataGridViewTextBoxColumn();
            this._colQuality = new DataGridViewTextBoxColumn();
            this._colTime = new DataGridViewTextBoxColumn();
            this._bottomLayout = new TableLayoutPanel();
            this._selectedLabel = new Label();
            this._valueBox = new TextBox();
            this._readButton = new Button();
            this._writeButton = new Button();
            this._autoRefresh = new CheckBox();
            this._statusLabel = new Label();
            this._statusTip = new ToolTip(this.components);
            this._timer = new System.Windows.Forms.Timer(this.components);
            this._headerLayout.SuspendLayout();
            ((ISupportInitialize)(this._grid)).BeginInit();
            this._bottomLayout.SuspendLayout();
            this.SuspendLayout();
            //
            // _headerLayout
            //
            this._headerLayout.ColumnCount = 3;
            this._headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            this._headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100F));
            this._headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104F));
            this._headerLayout.Controls.Add(this._deviceLabel, 0, 0);
            this._headerLayout.Controls.Add(this._sandboxButton, 1, 0);
            this._headerLayout.Controls.Add(this._openButton, 2, 0);
            this._headerLayout.Dock = DockStyle.Top;
            this._headerLayout.Height = 32;
            this._headerLayout.Padding = new Padding(4, 2, 4, 2);
            this._headerLayout.RowCount = 1;
            this._headerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            //
            // _deviceLabel
            //
            this._deviceLabel.AutoEllipsis = true;
            this._deviceLabel.Dock = DockStyle.Fill;
            this._deviceLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            this._deviceLabel.Text = "交互区 · 未绑定设备";
            this._deviceLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            // _sandboxButton
            //
            this._sandboxButton.Dock = DockStyle.Fill;
            this._sandboxButton.Margin = new Padding(2);
            this._sandboxButton.Text = "用演示设备";
            this._sandboxButton.Click += this.OnUseSandboxClick;
            //
            // _openButton
            //
            this._openButton.Dock = DockStyle.Fill;
            this._openButton.Margin = new Padding(2);
            this._openButton.Text = "打开配置…";
            this._openButton.Click += this.OnOpenConfigClick;
            //
            // _grid
            //
            this._grid.AllowUserToAddRows = false;
            this._grid.AllowUserToDeleteRows = false;
            this._grid.AllowUserToResizeRows = false;
            this._grid.AutoGenerateColumns = false;
            this._grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            this._grid.BackgroundColor = Color.White;
            this._grid.BorderStyle = BorderStyle.None;
            this._grid.ColumnHeadersHeight = 26;
            this._grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this._grid.Columns.AddRange(new DataGridViewColumn[] {
                this._colId,
                this._colAddress,
                this._colType,
                this._colAccess,
                this._colValue,
                this._colQuality,
                this._colTime});
            this._grid.Dock = DockStyle.Fill;
            this._grid.MultiSelect = false;
            this._grid.ReadOnly = true;
            this._grid.RowHeadersVisible = false;
            this._grid.RowTemplate.Height = 24;
            this._grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this._grid.SelectionChanged += this.OnSelectionChanged;
            this._grid.CurrentCellChanged += this.OnSelectionChanged;
            this._grid.CellFormatting += this.OnCellFormatting;
            //
            // _colId
            //
            this._colId.DataPropertyName = "Id";
            this._colId.FillWeight = 16F;
            this._colId.HeaderText = "点位";
            this._colId.ReadOnly = true;
            this._colId.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colAddress
            //
            this._colAddress.DataPropertyName = "Address";
            this._colAddress.FillWeight = 14F;
            this._colAddress.HeaderText = "地址";
            this._colAddress.ReadOnly = true;
            this._colAddress.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colType
            //
            this._colType.DataPropertyName = "Type";
            this._colType.FillWeight = 10F;
            this._colType.HeaderText = "类型";
            this._colType.ReadOnly = true;
            this._colType.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colAccess
            //
            this._colAccess.DataPropertyName = "Access";
            this._colAccess.FillWeight = 8F;
            this._colAccess.HeaderText = "权限";
            this._colAccess.ReadOnly = true;
            this._colAccess.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colValue
            //
            this._colValue.DataPropertyName = "Value";
            this._colValue.FillWeight = 22F;
            this._colValue.HeaderText = "当前值";
            this._colValue.ReadOnly = true;
            this._colValue.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colQuality
            //
            this._colQuality.DataPropertyName = "Quality";
            this._colQuality.FillWeight = 10F;
            this._colQuality.HeaderText = "质量";
            this._colQuality.ReadOnly = true;
            this._colQuality.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _colTime
            //
            this._colTime.DataPropertyName = "Time";
            this._colTime.FillWeight = 12F;
            this._colTime.HeaderText = "时间";
            this._colTime.ReadOnly = true;
            this._colTime.SortMode = DataGridViewColumnSortMode.NotSortable;
            //
            // _bottomLayout
            //
            this._bottomLayout.ColumnCount = 5;
            this._bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210F));
            this._bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            this._bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
            this._bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104F));
            this._bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84F));
            this._bottomLayout.Controls.Add(this._selectedLabel, 0, 0);
            this._bottomLayout.Controls.Add(this._valueBox, 1, 0);
            this._bottomLayout.Controls.Add(this._readButton, 2, 0);
            this._bottomLayout.Controls.Add(this._writeButton, 3, 0);
            this._bottomLayout.Controls.Add(this._autoRefresh, 4, 0);
            this._bottomLayout.Controls.Add(this._statusLabel, 0, 1);
            this._bottomLayout.Dock = DockStyle.Bottom;
            this._bottomLayout.Height = 64;
            this._bottomLayout.Padding = new Padding(4, 2, 4, 2);
            this._bottomLayout.RowCount = 2;
            this._bottomLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            this._bottomLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            this._bottomLayout.SetColumnSpan(this._statusLabel, 5);
            //
            // _selectedLabel
            //
            this._selectedLabel.AutoEllipsis = true;
            this._selectedLabel.Dock = DockStyle.Fill;
            this._selectedLabel.Margin = new Padding(2, 0, 2, 0);
            this._selectedLabel.Text = "（未选中点位）";
            this._selectedLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            // _valueBox
            //
            this._valueBox.Dock = DockStyle.Fill;
            this._valueBox.Margin = new Padding(2, 4, 2, 4);
            //
            // _readButton
            //
            this._readButton.Dock = DockStyle.Fill;
            this._readButton.Margin = new Padding(2);
            this._readButton.Text = "穿透读";
            this._readButton.Click += this.OnReadClick;
            //
            // _writeButton
            //
            this._writeButton.Dock = DockStyle.Fill;
            this._writeButton.Margin = new Padding(2);
            this._writeButton.Text = "写入并读回";
            this._writeButton.Click += this.OnWriteClick;
            //
            // _autoRefresh
            //
            this._autoRefresh.Checked = true;
            this._autoRefresh.Dock = DockStyle.Fill;
            this._autoRefresh.Margin = new Padding(2, 0, 2, 0);
            this._autoRefresh.Text = "1s 刷新";
            this._autoRefresh.TextAlign = ContentAlignment.MiddleLeft;
            this._autoRefresh.CheckedChanged += this.OnAutoRefreshChanged;
            //
            // _statusLabel
            //
            this._statusLabel.AutoEllipsis = true;
            this._statusLabel.Dock = DockStyle.Fill;
            this._statusLabel.ForeColor = Color.DimGray;
            this._statusLabel.Margin = new Padding(2, 0, 2, 0);
            this._statusLabel.Text = "选中一行，填值后点「写入并读回」；只读点位会禁用写入。";
            this._statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            // _statusTip
            //
            this._statusTip.AutoPopDelay = 20000;
            this._statusTip.InitialDelay = 400;
            this._statusTip.ReshowDelay = 100;
            //
            // _timer
            //
            this._timer.Interval = 1000;
            this._timer.Tick += this.OnRefreshTick;
            //
            // TagWorkbenchControl
            //
            // 显式统一字体，理由同 MainForm：两个 TFM 的默认字体不同（6x12 vs 7x17）。
            this.AutoScaleDimensions = new SizeF(7F, 15F);
            this.AutoScaleMode = AutoScaleMode.Font;
            this.Font = new Font("Segoe UI", 9F);
            this.Controls.Add(this._grid);
            this.Controls.Add(this._bottomLayout);
            this.Controls.Add(this._headerLayout);
            this.MinimumSize = new Size(0, 210);
            this.Size = new Size(740, 272);
            this._headerLayout.ResumeLayout(false);
            ((ISupportInitialize)(this._grid)).EndInit();
            this._bottomLayout.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}
