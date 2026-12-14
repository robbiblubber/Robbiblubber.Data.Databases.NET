namespace Robbiblubber.Data.Databases.Controls;

partial class ConnectionDialog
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
		this.components = new System.ComponentModel.Container();
		this._LabelType = new System.Windows.Forms.Label();
		this._ComboType = new System.Windows.Forms.ComboBox();
		this._PanelEditor = new System.Windows.Forms.Panel();
		this._LabelStatus = new System.Windows.Forms.Label();
		this._ButtonTest = new System.Windows.Forms.Button();
		this._ButtonOK = new System.Windows.Forms.Button();
		this._ButtonCancel = new System.Windows.Forms.Button();
		this._ToolTip = new System.Windows.Forms.ToolTip(this.components);
		this.SuspendLayout();
		// 
		// _LabelType
		// 
		this._LabelType.AutoSize = true;
		this._LabelType.Location = new System.Drawing.Point(12, 15);
		this._LabelType.Name = "_LabelType";
		this._LabelType.Size = new System.Drawing.Size(34, 15);
		this._LabelType.TabIndex = 0;
		this._LabelType.Text = "Type:";
		// 
		// _ComboType
		// 
		this._ComboType.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
		| System.Windows.Forms.AnchorStyles.Right)));
		this._ComboType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this._ComboType.FormattingEnabled = true;
		this._ComboType.Location = new System.Drawing.Point(100, 12);
		this._ComboType.Name = "_ComboType";
		this._ComboType.Size = new System.Drawing.Size(448, 23);
		this._ComboType.TabIndex = 1;
		this._ComboType.SelectedIndexChanged += new System.EventHandler(this._ComboType_SelectedIndexChanged);
		// 
		// _PanelEditor
		// 
		this._PanelEditor.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
		| System.Windows.Forms.AnchorStyles.Left) 
		| System.Windows.Forms.AnchorStyles.Right)));
		this._PanelEditor.Location = new System.Drawing.Point(12, 47);
		this._PanelEditor.Name = "_PanelEditor";
		this._PanelEditor.Size = new System.Drawing.Size(536, 496);
		this._PanelEditor.TabIndex = 2;
		// 
		// _LabelStatus
		// 
		this._LabelStatus.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
		| System.Windows.Forms.AnchorStyles.Right)));
		this._LabelStatus.AutoEllipsis = true;
		this._LabelStatus.Location = new System.Drawing.Point(12, 556);
		this._LabelStatus.Name = "_LabelStatus";
		this._LabelStatus.Size = new System.Drawing.Size(260, 27);
		this._LabelStatus.TabIndex = 3;
		this._LabelStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		// 
		// _ButtonTest
		// 
		this._ButtonTest.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonTest.Location = new System.Drawing.Point(278, 556);
		this._ButtonTest.Name = "_ButtonTest";
		this._ButtonTest.Size = new System.Drawing.Size(84, 27);
		this._ButtonTest.TabIndex = 4;
		this._ButtonTest.Text = "Test";
		this._ButtonTest.UseVisualStyleBackColor = true;
		this._ButtonTest.Click += new System.EventHandler(this._ButtonTest_Click);
		// 
		// _ButtonOK
		// 
		this._ButtonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonOK.Location = new System.Drawing.Point(371, 556);
		this._ButtonOK.Name = "_ButtonOK";
		this._ButtonOK.Size = new System.Drawing.Size(84, 27);
		this._ButtonOK.TabIndex = 5;
		this._ButtonOK.Text = "OK";
		this._ButtonOK.UseVisualStyleBackColor = true;
		this._ButtonOK.Click += new System.EventHandler(this._ButtonOK_Click);
		// 
		// _ButtonCancel
		// 
		this._ButtonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonCancel.Location = new System.Drawing.Point(464, 556);
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(84, 27);
		this._ButtonCancel.TabIndex = 6;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		this._ButtonCancel.Click += new System.EventHandler(this._ButtonCancel_Click);
		// 
		// ConnectionDialog
		// 
		this.AcceptButton = this._ButtonOK;
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(560, 595);
		this.Controls.Add(this._ButtonCancel);
		this.Controls.Add(this._ButtonOK);
		this.Controls.Add(this._ButtonTest);
		this.Controls.Add(this._LabelStatus);
		this.Controls.Add(this._PanelEditor);
		this.Controls.Add(this._ComboType);
		this.Controls.Add(this._LabelType);
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.MinimumSize = new System.Drawing.Size(460, 360);
		this.Name = "ConnectionDialog";
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "Connection";
		this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this._Dialog_FormClosing);
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.Label _LabelType;
	private System.Windows.Forms.ComboBox _ComboType;
	private System.Windows.Forms.Panel _PanelEditor;
	private System.Windows.Forms.Label _LabelStatus;
	private System.Windows.Forms.Button _ButtonTest;
	private System.Windows.Forms.Button _ButtonOK;
	private System.Windows.Forms.Button _ButtonCancel;
	private System.Windows.Forms.ToolTip _ToolTip;
}
