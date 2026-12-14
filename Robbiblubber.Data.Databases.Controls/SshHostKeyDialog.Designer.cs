namespace Robbiblubber.Data.Databases.Controls;

partial class SshHostKeyDialog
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
		this._Icon = new System.Windows.Forms.PictureBox();
		this._LabelText = new System.Windows.Forms.Label();
		this._LabelAlgorithm = new System.Windows.Forms.Label();
		this._TextAlgorithm = new System.Windows.Forms.TextBox();
		this._LabelFingerprint = new System.Windows.Forms.Label();
		this._TextFingerprint = new System.Windows.Forms.TextBox();
		this._LabelKnown = new System.Windows.Forms.Label();
		this._TextKnown = new System.Windows.Forms.TextBox();
		this._ButtonAlways = new System.Windows.Forms.Button();
		this._ButtonOnce = new System.Windows.Forms.Button();
		this._ButtonCancel = new System.Windows.Forms.Button();
		((System.ComponentModel.ISupportInitialize)(this._Icon)).BeginInit();
		this.SuspendLayout();
		//
		// _Icon
		//
		this._Icon.Location = new System.Drawing.Point(12, 12);
		this._Icon.Name = "_Icon";
		this._Icon.Size = new System.Drawing.Size(32, 32);
		this._Icon.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
		this._Icon.TabIndex = 0;
		this._Icon.TabStop = false;
		//
		// _LabelText
		//
		this._LabelText.Location = new System.Drawing.Point(56, 12);
		this._LabelText.Name = "_LabelText";
		this._LabelText.Size = new System.Drawing.Size(412, 60);
		this._LabelText.TabIndex = 1;
		this._LabelText.Text = "The host key is unknown.";
		//
		// _LabelAlgorithm
		//
		this._LabelAlgorithm.AutoSize = true;
		this._LabelAlgorithm.Location = new System.Drawing.Point(56, 83);
		this._LabelAlgorithm.Name = "_LabelAlgorithm";
		this._LabelAlgorithm.Size = new System.Drawing.Size(64, 15);
		this._LabelAlgorithm.TabIndex = 2;
		this._LabelAlgorithm.Text = "Algorithm:";
		//
		// _TextAlgorithm
		//
		this._TextAlgorithm.Location = new System.Drawing.Point(150, 80);
		this._TextAlgorithm.Name = "_TextAlgorithm";
		this._TextAlgorithm.ReadOnly = true;
		this._TextAlgorithm.Size = new System.Drawing.Size(318, 23);
		this._TextAlgorithm.TabIndex = 3;
		//
		// _LabelFingerprint
		//
		this._LabelFingerprint.AutoSize = true;
		this._LabelFingerprint.Location = new System.Drawing.Point(56, 112);
		this._LabelFingerprint.Name = "_LabelFingerprint";
		this._LabelFingerprint.Size = new System.Drawing.Size(69, 15);
		this._LabelFingerprint.TabIndex = 4;
		this._LabelFingerprint.Text = "Fingerprint:";
		//
		// _TextFingerprint
		//
		this._TextFingerprint.Font = new System.Drawing.Font("Consolas", 9F);
		this._TextFingerprint.Location = new System.Drawing.Point(150, 109);
		this._TextFingerprint.Name = "_TextFingerprint";
		this._TextFingerprint.ReadOnly = true;
		this._TextFingerprint.Size = new System.Drawing.Size(318, 22);
		this._TextFingerprint.TabIndex = 5;
		//
		// _LabelKnown
		//
		this._LabelKnown.AutoSize = true;
		this._LabelKnown.Location = new System.Drawing.Point(56, 141);
		this._LabelKnown.Name = "_LabelKnown";
		this._LabelKnown.Size = new System.Drawing.Size(66, 15);
		this._LabelKnown.TabIndex = 6;
		this._LabelKnown.Text = "Known key:";
		//
		// _TextKnown
		//
		this._TextKnown.Font = new System.Drawing.Font("Consolas", 9F);
		this._TextKnown.Location = new System.Drawing.Point(150, 138);
		this._TextKnown.Name = "_TextKnown";
		this._TextKnown.ReadOnly = true;
		this._TextKnown.Size = new System.Drawing.Size(318, 22);
		this._TextKnown.TabIndex = 7;
		//
		// _ButtonAlways
		//
		this._ButtonAlways.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonAlways.Location = new System.Drawing.Point(130, 176);
		this._ButtonAlways.Name = "_ButtonAlways";
		this._ButtonAlways.Size = new System.Drawing.Size(116, 27);
		this._ButtonAlways.TabIndex = 8;
		this._ButtonAlways.Text = "&Always Trust";
		this._ButtonAlways.UseVisualStyleBackColor = true;
		this._ButtonAlways.Click += new System.EventHandler(this._ButtonAlways_Click);
		//
		// _ButtonOnce
		//
		this._ButtonOnce.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonOnce.Location = new System.Drawing.Point(252, 176);
		this._ButtonOnce.Name = "_ButtonOnce";
		this._ButtonOnce.Size = new System.Drawing.Size(116, 27);
		this._ButtonOnce.TabIndex = 9;
		this._ButtonOnce.Text = "&Only This Time";
		this._ButtonOnce.UseVisualStyleBackColor = true;
		this._ButtonOnce.Click += new System.EventHandler(this._ButtonOnce_Click);
		//
		// _ButtonCancel
		//
		this._ButtonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
		this._ButtonCancel.Location = new System.Drawing.Point(374, 176);
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(94, 27);
		this._ButtonCancel.TabIndex = 10;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		//
		// SshHostKeyDialog
		//
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(480, 215);
		this.Controls.Add(this._ButtonCancel);
		this.Controls.Add(this._ButtonOnce);
		this.Controls.Add(this._ButtonAlways);
		this.Controls.Add(this._TextKnown);
		this.Controls.Add(this._LabelKnown);
		this.Controls.Add(this._TextFingerprint);
		this.Controls.Add(this._LabelFingerprint);
		this.Controls.Add(this._TextAlgorithm);
		this.Controls.Add(this._LabelAlgorithm);
		this.Controls.Add(this._LabelText);
		this.Controls.Add(this._Icon);
		this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.Name = "SshHostKeyDialog";
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "SSH Host Key";
		((System.ComponentModel.ISupportInitialize)(this._Icon)).EndInit();
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.PictureBox _Icon;
	private System.Windows.Forms.Label _LabelText;
	private System.Windows.Forms.Label _LabelAlgorithm;
	private System.Windows.Forms.TextBox _TextAlgorithm;
	private System.Windows.Forms.Label _LabelFingerprint;
	private System.Windows.Forms.TextBox _TextFingerprint;
	private System.Windows.Forms.Label _LabelKnown;
	private System.Windows.Forms.TextBox _TextKnown;
	private System.Windows.Forms.Button _ButtonAlways;
	private System.Windows.Forms.Button _ButtonOnce;
	private System.Windows.Forms.Button _ButtonCancel;
}
