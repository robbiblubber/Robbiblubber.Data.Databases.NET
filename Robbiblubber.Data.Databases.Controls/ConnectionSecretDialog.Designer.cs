namespace Robbiblubber.Data.Databases.Controls;

partial class ConnectionSecretDialog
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
		this._LabelText = new System.Windows.Forms.Label();
		this._LabelPassword = new System.Windows.Forms.Label();
		this._TextPassword = new System.Windows.Forms.TextBox();
		this._LabelConfirm = new System.Windows.Forms.Label();
		this._TextConfirm = new System.Windows.Forms.TextBox();
		this._Strength = new Robbiblubber.Spellbook.Controls.PasswordStrengthIndicator();
		this._LabelError = new System.Windows.Forms.Label();
		this._ButtonOK = new System.Windows.Forms.Button();
		this._ButtonCancel = new System.Windows.Forms.Button();
		this.SuspendLayout();
		// 
		// _LabelText
		// 
		this._LabelText.Location = new System.Drawing.Point(12, 12);
		this._LabelText.Name = "_LabelText";
		this._LabelText.Size = new System.Drawing.Size(356, 36);
		this._LabelText.TabIndex = 0;
		this._LabelText.Text = "Enter the password.";
		// 
		// _LabelPassword
		// 
		this._LabelPassword.AutoSize = true;
		this._LabelPassword.Location = new System.Drawing.Point(12, 59);
		this._LabelPassword.Name = "_LabelPassword";
		this._LabelPassword.Size = new System.Drawing.Size(60, 15);
		this._LabelPassword.TabIndex = 1;
		this._LabelPassword.Text = "Password:";
		// 
		// _TextPassword
		// 
		this._TextPassword.Location = new System.Drawing.Point(110, 56);
		this._TextPassword.Name = "_TextPassword";
		this._TextPassword.Size = new System.Drawing.Size(258, 23);
		this._TextPassword.TabIndex = 2;
		this._TextPassword.UseSystemPasswordChar = true;
		this._TextPassword.TextChanged += new System.EventHandler(this._Text_TextChanged);
		// 
		// _LabelConfirm
		// 
		this._LabelConfirm.AutoSize = true;
		this._LabelConfirm.Location = new System.Drawing.Point(12, 88);
		this._LabelConfirm.Name = "_LabelConfirm";
		this._LabelConfirm.Size = new System.Drawing.Size(54, 15);
		this._LabelConfirm.TabIndex = 3;
		this._LabelConfirm.Text = "Confirm:";
		// 
		// _TextConfirm
		// 
		this._TextConfirm.Location = new System.Drawing.Point(110, 85);
		this._TextConfirm.Name = "_TextConfirm";
		this._TextConfirm.Size = new System.Drawing.Size(258, 23);
		this._TextConfirm.TabIndex = 4;
		this._TextConfirm.UseSystemPasswordChar = true;
		this._TextConfirm.TextChanged += new System.EventHandler(this._Text_TextChanged);
		// 
		// _Strength
		// 
		this._Strength.Location = new System.Drawing.Point(110, 114);
		this._Strength.Name = "_Strength";
		this._Strength.Size = new System.Drawing.Size(258, 14);
		this._Strength.Source = this._TextPassword;
		this._Strength.TabIndex = 5;
		this._Strength.TabStop = false;
		// 
		// _LabelError
		// 
		this._LabelError.Location = new System.Drawing.Point(12, 136);
		this._LabelError.Name = "_LabelError";
		this._LabelError.Size = new System.Drawing.Size(356, 36);
		this._LabelError.TabIndex = 6;
		// 
		// _ButtonOK
		// 
		this._ButtonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonOK.Location = new System.Drawing.Point(192, 180);
		this._ButtonOK.Name = "_ButtonOK";
		this._ButtonOK.Size = new System.Drawing.Size(84, 27);
		this._ButtonOK.TabIndex = 7;
		this._ButtonOK.Text = "OK";
		this._ButtonOK.UseVisualStyleBackColor = true;
		this._ButtonOK.Click += new System.EventHandler(this._ButtonOK_Click);
		// 
		// _ButtonCancel
		// 
		this._ButtonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
		this._ButtonCancel.Location = new System.Drawing.Point(284, 180);
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(84, 27);
		this._ButtonCancel.TabIndex = 8;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		// 
		// ConnectionSecretDialog
		// 
		this.AcceptButton = this._ButtonOK;
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(380, 219);
		this.Controls.Add(this._ButtonCancel);
		this.Controls.Add(this._ButtonOK);
		this.Controls.Add(this._LabelError);
		this.Controls.Add(this._Strength);
		this.Controls.Add(this._TextConfirm);
		this.Controls.Add(this._LabelConfirm);
		this.Controls.Add(this._TextPassword);
		this.Controls.Add(this._LabelPassword);
		this.Controls.Add(this._LabelText);
		this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.Name = "ConnectionSecretDialog";
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "Password";
		this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this._Dialog_FormClosing);
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.Label _LabelText;
	private System.Windows.Forms.Label _LabelPassword;
	private System.Windows.Forms.TextBox _TextPassword;
	private System.Windows.Forms.Label _LabelConfirm;
	private System.Windows.Forms.TextBox _TextConfirm;
	private Robbiblubber.Spellbook.Controls.PasswordStrengthIndicator _Strength;
	private System.Windows.Forms.Label _LabelError;
	private System.Windows.Forms.Button _ButtonOK;
	private System.Windows.Forms.Button _ButtonCancel;
}
