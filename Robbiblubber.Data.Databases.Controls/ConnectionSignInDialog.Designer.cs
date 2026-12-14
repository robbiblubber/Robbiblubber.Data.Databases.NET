namespace Robbiblubber.Data.Databases.Controls;

partial class ConnectionSignInDialog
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
		this._LabelUser = new System.Windows.Forms.Label();
		this._TextUser = new System.Windows.Forms.TextBox();
		this._LabelPassword = new System.Windows.Forms.Label();
		this._TextPassword = new System.Windows.Forms.TextBox();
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
		this._LabelText.Text = "Sign in.";
		// 
		// _LabelUser
		// 
		this._LabelUser.AutoSize = true;
		this._LabelUser.Location = new System.Drawing.Point(12, 59);
		this._LabelUser.Name = "_LabelUser";
		this._LabelUser.Size = new System.Drawing.Size(33, 15);
		this._LabelUser.TabIndex = 1;
		this._LabelUser.Text = "User:";
		// 
		// _TextUser
		// 
		this._TextUser.Location = new System.Drawing.Point(110, 56);
		this._TextUser.Name = "_TextUser";
		this._TextUser.Size = new System.Drawing.Size(258, 23);
		this._TextUser.TabIndex = 2;
		// 
		// _LabelPassword
		// 
		this._LabelPassword.AutoSize = true;
		this._LabelPassword.Location = new System.Drawing.Point(12, 88);
		this._LabelPassword.Name = "_LabelPassword";
		this._LabelPassword.Size = new System.Drawing.Size(60, 15);
		this._LabelPassword.TabIndex = 3;
		this._LabelPassword.Text = "Password:";
		// 
		// _TextPassword
		// 
		this._TextPassword.Location = new System.Drawing.Point(110, 85);
		this._TextPassword.Name = "_TextPassword";
		this._TextPassword.Size = new System.Drawing.Size(258, 23);
		this._TextPassword.TabIndex = 4;
		this._TextPassword.UseSystemPasswordChar = true;
		// 
		// _LabelError
		// 
		this._LabelError.Location = new System.Drawing.Point(12, 118);
		this._LabelError.Name = "_LabelError";
		this._LabelError.Size = new System.Drawing.Size(356, 64);
		this._LabelError.TabIndex = 5;
		// 
		// _ButtonOK
		// 
		this._ButtonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonOK.Location = new System.Drawing.Point(192, 190);
		this._ButtonOK.Name = "_ButtonOK";
		this._ButtonOK.Size = new System.Drawing.Size(84, 27);
		this._ButtonOK.TabIndex = 6;
		this._ButtonOK.Text = "OK";
		this._ButtonOK.UseVisualStyleBackColor = true;
		this._ButtonOK.Click += new System.EventHandler(this._ButtonOK_Click);
		// 
		// _ButtonCancel
		// 
		this._ButtonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
		this._ButtonCancel.Location = new System.Drawing.Point(284, 190);
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(84, 27);
		this._ButtonCancel.TabIndex = 7;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		// 
		// ConnectionSignInDialog
		// 
		this.AcceptButton = this._ButtonOK;
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(380, 229);
		this.Controls.Add(this._ButtonCancel);
		this.Controls.Add(this._ButtonOK);
		this.Controls.Add(this._LabelError);
		this.Controls.Add(this._TextPassword);
		this.Controls.Add(this._LabelPassword);
		this.Controls.Add(this._TextUser);
		this.Controls.Add(this._LabelUser);
		this.Controls.Add(this._LabelText);
		this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.Name = "ConnectionSignInDialog";
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "Sign In";
		this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this._Dialog_FormClosing);
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.Label _LabelText;
	private System.Windows.Forms.Label _LabelUser;
	private System.Windows.Forms.TextBox _TextUser;
	private System.Windows.Forms.Label _LabelPassword;
	private System.Windows.Forms.TextBox _TextPassword;
	private System.Windows.Forms.Label _LabelError;
	private System.Windows.Forms.Button _ButtonOK;
	private System.Windows.Forms.Button _ButtonCancel;
}
