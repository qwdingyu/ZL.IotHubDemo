using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace ZL.IotHub.Sample.GettingStarted
{
    partial class MainForm
    {
        private IContainer components = null;

        private Panel _topBar;
        private Label _titleLabel;
        private Button _clearButton;
        private TabControl _scenarioTabs;
        private TabPage _basicsPage;
        private TabPage _enginePage;
        private TabPage _operationsPage;
        private TabPage _industryPage;
        private FlowLayoutPanel _basicsPanel;
        private FlowLayoutPanel _enginePanel;
        private FlowLayoutPanel _operationsPanel;
        private FlowLayoutPanel _industryPanel;
        private Panel _rightPanel;
        private TagWorkbenchControl _workbench;
        private TextBox _output;
        private ToolTip _toolTip;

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
            this._topBar = new Panel();
            this._titleLabel = new Label();
            this._clearButton = new Button();
            this._scenarioTabs = new TabControl();
            this._basicsPage = new TabPage();
            this._enginePage = new TabPage();
            this._operationsPage = new TabPage();
            this._industryPage = new TabPage();
            this._basicsPanel = new FlowLayoutPanel();
            this._enginePanel = new FlowLayoutPanel();
            this._operationsPanel = new FlowLayoutPanel();
            this._industryPanel = new FlowLayoutPanel();
            this._rightPanel = new Panel();
            this._workbench = new TagWorkbenchControl();
            this._output = new TextBox();
            this._toolTip = new ToolTip(this.components);
            this._topBar.SuspendLayout();
            this._scenarioTabs.SuspendLayout();
            this._basicsPage.SuspendLayout();
            this._enginePage.SuspendLayout();
            this._operationsPage.SuspendLayout();
            this._industryPage.SuspendLayout();
            this._rightPanel.SuspendLayout();
            this.SuspendLayout();
            //
            // _topBar
            //
            this._topBar.Controls.Add(this._titleLabel);
            this._topBar.Controls.Add(this._clearButton);
            this._topBar.Dock = DockStyle.Top;
            this._topBar.Height = 34;
            this._topBar.Padding = new Padding(6, 5, 6, 0);
            this._topBar.Resize += this.OnTopBarResize;
            //
            // _titleLabel
            //
            this._titleLabel.AutoSize = true;
            this._titleLabel.ForeColor = Color.DimGray;
            this._titleLabel.Location = new Point(8, 9);
            this._titleLabel.Text = "选左侧场景 → 下方看输出；上方交互区可读写演示点位，也可打开真实配置。行业协议需先启动仿真器。";
            //
            // _clearButton
            //
            this._clearButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this._clearButton.Location = new Point(8, 5);
            this._clearButton.Size = new Size(72, 24);
            this._clearButton.Text = "清空";
            this._clearButton.Click += this.OnClearClick;
            //
            // _scenarioTabs
            //
            // 四个短标签在 260px 内单行显示；完整组名放在 TabPage.ToolTipText。
            this._scenarioTabs.Controls.Add(this._basicsPage);
            this._scenarioTabs.Controls.Add(this._enginePage);
            this._scenarioTabs.Controls.Add(this._operationsPage);
            this._scenarioTabs.Controls.Add(this._industryPage);
            this._scenarioTabs.Dock = DockStyle.Left;
            this._scenarioTabs.ShowToolTips = true;
            this._scenarioTabs.Width = 260;
            //
            // _basicsPage
            //
            this._basicsPage.Controls.Add(this._basicsPanel);
            this._basicsPage.Location = new Point(4, 24);
            this._basicsPage.Padding = new Padding(3);
            this._basicsPage.Text = "入门";
            this._basicsPage.ToolTipText = "快速上手：Hello / 批量合并 / 坏点隔离 / 配置文件（01–04）";
            this._basicsPage.UseVisualStyleBackColor = true;
            //
            // _enginePage
            //
            this._enginePage.Controls.Add(this._enginePanel);
            this._enginePage.Location = new Point(4, 24);
            this._enginePage.Padding = new Padding(3);
            this._enginePage.Text = "能力";
            this._enginePage.ToolTipText = "引擎能力：舰队 / 诊断 / 事件 / 字符串 / 数组（05–09）";
            this._enginePage.UseVisualStyleBackColor = true;
            //
            // _operationsPage
            //
            this._operationsPage.Controls.Add(this._operationsPanel);
            this._operationsPage.Location = new Point(4, 24);
            this._operationsPage.Padding = new Padding(3);
            this._operationsPage.Text = "运维";
            this._operationsPage.ToolTipText = "运维与真机：进场前自检 / 接真实设备（10–11）";
            this._operationsPage.UseVisualStyleBackColor = true;
            //
            // _industryPage
            //
            this._industryPage.Controls.Add(this._industryPanel);
            this._industryPage.Location = new Point(4, 24);
            this._industryPage.Padding = new Padding(3);
            this._industryPage.Text = "行业";
            this._industryPage.ToolTipText = "行业协议：DL/T645 电表计量 / BACnet 楼控（12–13，需仿真器）";
            this._industryPage.UseVisualStyleBackColor = true;
            //
            // _basicsPanel
            //
            this._basicsPanel.AutoScroll = true;
            this._basicsPanel.Dock = DockStyle.Fill;
            this._basicsPanel.FlowDirection = FlowDirection.TopDown;
            this._basicsPanel.Padding = new Padding(8);
            this._basicsPanel.WrapContents = false;
            //
            // _enginePanel
            //
            this._enginePanel.AutoScroll = true;
            this._enginePanel.Dock = DockStyle.Fill;
            this._enginePanel.FlowDirection = FlowDirection.TopDown;
            this._enginePanel.Padding = new Padding(8);
            this._enginePanel.WrapContents = false;
            //
            // _operationsPanel
            //
            this._operationsPanel.AutoScroll = true;
            this._operationsPanel.Dock = DockStyle.Fill;
            this._operationsPanel.FlowDirection = FlowDirection.TopDown;
            this._operationsPanel.Padding = new Padding(8);
            this._operationsPanel.WrapContents = false;
            //
            // _industryPanel
            //
            this._industryPanel.AutoScroll = true;
            this._industryPanel.Dock = DockStyle.Fill;
            this._industryPanel.FlowDirection = FlowDirection.TopDown;
            this._industryPanel.Padding = new Padding(8);
            this._industryPanel.WrapContents = false;
            //
            // _rightPanel
            //
            this._rightPanel.Controls.Add(this._output);
            this._rightPanel.Controls.Add(this._workbench);
            this._rightPanel.Dock = DockStyle.Fill;
            //
            // _workbench
            //
            this._workbench.Dock = DockStyle.Top;
            this._workbench.Height = 272;
            //
            // _output
            //
            this._output.BackColor = Color.FromArgb(30, 30, 30);
            this._output.Dock = DockStyle.Fill;
            this._output.Font = new Font("Consolas", 9.5F);
            this._output.ForeColor = Color.Gainsboro;
            this._output.Multiline = true;
            this._output.ReadOnly = true;
            this._output.ScrollBars = ScrollBars.Both;
            this._output.WordWrap = false;
            //
            // _toolTip
            //
            this._toolTip.AutoPopDelay = 15000;
            this._toolTip.InitialDelay = 300;
            //
            // MainForm
            //
            // 显式统一字体：net48 默认 MS Sans Serif 8.25(6x12)，net8 默认 Segoe UI 9(7x17)；
            // 不统一会让 AutoScaleDimensions 在一个 TFM 上把窗口放大/缩小。
            this.AutoScaleDimensions = new SizeF(7F, 15F);
            this.AutoScaleMode = AutoScaleMode.Font;
            this.Font = new Font("Segoe UI", 9F);
            this.Controls.Add(this._rightPanel);
            this.Controls.Add(this._scenarioTabs);
            this.Controls.Add(this._topBar);
            this.MinimumSize = new Size(760, 480);
            this.Size = new Size(1000, 640);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Text = "ZL.IotEngine 引导示例";
            this._basicsPage.ResumeLayout(false);
            this._enginePage.ResumeLayout(false);
            this._operationsPage.ResumeLayout(false);
            this._industryPage.ResumeLayout(false);
            this._scenarioTabs.ResumeLayout(false);
            this._topBar.ResumeLayout(false);
            this._topBar.PerformLayout();
            this._rightPanel.ResumeLayout(false);
            this._rightPanel.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
