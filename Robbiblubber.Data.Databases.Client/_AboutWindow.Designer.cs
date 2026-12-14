namespace Robbiblubber.Data.Databases.Client;

partial class _AboutWindow
{
	/// <summary>
	/// Required designer variable.
	/// </summary>
	private System.ComponentModel.IContainer components = null;

	/// <summary>
	/// Clean up any resources being used.
	/// </summary>
	/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (components != null))
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	#region Windows Form Designer generated code

	/// <summary>
	/// Required method for Designer support - do not modify
	/// the contents of this method with the code editor.
	/// </summary>
	private void InitializeComponent()
	{
		components = new System.ComponentModel.Container();
		_LabelIcon = new Label();
		_LabelName = new Label();
		_LabelRobbiblubber = new Label();
		_LabelVersion = new Label();
		_ButtonClose = new Button();
		_Layout = new Robbiblubber.Spellbook.Controls.WindowLayoutProvider(components);
		SuspendLayout();
		//
		// _LabelIcon
		//
		_LabelIcon.Image = Properties.Resources._Icon;
		_LabelIcon.Location = new Point(34, 43);
		_LabelIcon.Name = "_LabelIcon";
		_LabelIcon.Size = new Size(249, 257);
		_LabelIcon.TabIndex = 0;
		//
		// _LabelName
		//
		_LabelName.Image = Properties.Resources._Name;
		_LabelName.Location = new Point(295, 129);
		_LabelName.Name = "_LabelName";
		_LabelName.Size = new Size(377, 125);
		_LabelName.TabIndex = 1;
		//
		// _LabelRobbiblubber
		//
		_LabelRobbiblubber.Image = Properties.Resources._Robbiblubber;
		_LabelRobbiblubber.Location = new Point(453, 30);
		_LabelRobbiblubber.Name = "_LabelRobbiblubber";
		_LabelRobbiblubber.Size = new Size(213, 30);
		_LabelRobbiblubber.TabIndex = 2;
		//
		// _LabelVersion
		//
		_LabelVersion.AutoSize = true;
		_LabelVersion.Font = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Point,  0);
		_LabelVersion.ForeColor = Color.FromArgb(64, 64, 64);
		_LabelVersion.Location = new Point(319, 258);
		_LabelVersion.Name = "_LabelVersion";
		_LabelVersion.Size = new Size(97, 21);
		_LabelVersion.TabIndex = 3;
		_LabelVersion.Text = "Version 0.0.0";
		//
		// _ButtonClose
		//
		_ButtonClose.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		_ButtonClose.DialogResult = DialogResult.Cancel;
		_ButtonClose.Location = new Point(-200, -200);
		_ButtonClose.Name = "_ButtonClose";
		_ButtonClose.Size = new Size(100, 27);
		_ButtonClose.TabIndex = 4;
		_ButtonClose.Text = "Close";
		_ButtonClose.UseVisualStyleBackColor = true;
		//
		// _Layout
		//
		_Layout.ContainerControl = this;
		_Layout.LayoutName = "about";
		//
		// _AboutWindow
		//
		AcceptButton = _ButtonClose;
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		BackColor = Color.FromArgb(246, 246, 250);
		CancelButton = _ButtonClose;
		ClientSize = new Size(700, 343);
		Controls.Add(_ButtonClose);
		Controls.Add(_LabelVersion);
		Controls.Add(_LabelRobbiblubber);
		Controls.Add(_LabelName);
		Controls.Add(_LabelIcon);
		FormBorderStyle = FormBorderStyle.FixedSingle;
		MaximizeBox = false;
		MinimizeBox = false;
		Name = "_AboutWindow";
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Text = "rqoon";
		ResumeLayout(false);
		PerformLayout();
	}

	#endregion

	private System.Windows.Forms.Label _LabelIcon;
	private System.Windows.Forms.Label _LabelName;
	private System.Windows.Forms.Label _LabelRobbiblubber;
	private System.Windows.Forms.Label _LabelVersion;
	private System.Windows.Forms.Button _ButtonClose;
	private Robbiblubber.Spellbook.Controls.WindowLayoutProvider _Layout;
}
