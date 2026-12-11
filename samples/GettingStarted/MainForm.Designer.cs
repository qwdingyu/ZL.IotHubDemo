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
        private FlowLayoutPanel _buttonPanel;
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
            this._buttonPanel = new FlowLayoutPanel();
            this._rightPanel = new Panel();
            this._workbench = new TagWorkbenchControl();
            this._output = new TextBox();
            this._toolTip = new ToolTip(this.components);
            this._topBar.SuspendLayout();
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
            this._titleLabel.Text = "选左边场景 → 下方看输出；上方交互区可读写演示点位，也可打开真实配置。01–10 零依赖，11 需真机。";
            //
            // _clearButton
            //
            this._clearButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this._clearButton.Location = new Point(8, 5);
            this._clearButton.Size = new Size(72, 24);
            this._clearButton.Text = "清空";
            this._clearButton.Click += this.OnClearClick;
            //
            // _buttonPanel
            //
            this._buttonPanel.AutoScroll = true;
            this._buttonPanel.Dock = DockStyle.Left;
            this._buttonPanel.FlowDirection = FlowDirection.TopDown;
            this._buttonPanel.Padding = new Padding(8);
            this._buttonPanel.WrapContents = false;
            this._buttonPanel.Width = 260;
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
            this.Controls.Add(this._buttonPanel);
            this.Controls.Add(this._topBar);
            this.MinimumSize = new Size(760, 480);
            this.Size = new Size(1000, 640);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Text = "ZL.IotEngine 引导示例";
            this._topBar.ResumeLayout(false);
            this._topBar.PerformLayout();
            this._rightPanel.ResumeLayout(false);
            this._rightPanel.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
