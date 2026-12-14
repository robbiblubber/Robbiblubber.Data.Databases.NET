namespace Robbiblubber.Data.Databases.Controls;

partial class SshSecretDialog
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
		this._LabelSecret = new System.Windows.Forms.Label();
		this._TextSecret = new System.Windows.Forms.TextBox();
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
		this._LabelText.Text = "Sign in to the SSH server.";
		//
		// _LabelSecret
		//
		this._LabelSecret.AutoSize = true;
		this._LabelSecret.Location = new System.Drawing.Point(12, 59);
		this._LabelSecret.Name = "_LabelSecret";
		this._LabelSecret.Size = new System.Drawing.Size(60, 15);
		this._LabelSecret.TabIndex = 1;
		this._LabelSecret.Text = "Password:";
		//
		// _TextSecret
		//
		this._TextSecret.Location = new System.Drawing.Point(110, 56);
		this._TextSecret.Name = "_TextSecret";
		this._TextSecret.Size = new System.Drawing.Size(258, 23);
		this._TextSecret.TabIndex = 2;
		this._TextSecret.UseSystemPasswordChar = true;
		//
		// _LabelError
		//
		this._LabelError.Location = new System.Drawing.Point(12, 89);
		this._LabelError.Name = "_LabelError";
		this._LabelError.Size = new System.Drawing.Size(356, 36);
		this._LabelError.TabIndex = 3;
		//
		// _ButtonOK
		//
		this._ButtonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonOK.DialogResult = System.Windows.Forms.DialogResult.OK;
		this._ButtonOK.Location = new System.Drawing.Point(192, 133);
		this._ButtonOK.Name = "_ButtonOK";
		this._ButtonOK.Size = new System.Drawing.Size(84, 27);
		this._ButtonOK.TabIndex = 4;
		this._ButtonOK.Text = "OK";
		this._ButtonOK.UseVisualStyleBackColor = true;
		//
		// _ButtonCancel
		//
		this._ButtonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
		this._ButtonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
		this._ButtonCancel.Location = new System.Drawing.Point(284, 133);
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(84, 27);
		this._ButtonCancel.TabIndex = 5;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		//
		// SshSecretDialog
		//
		this.AcceptButton = this._ButtonOK;
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(380, 172);
		this.Controls.Add(this._ButtonCancel);
		this.Controls.Add(this._ButtonOK);
		this.Controls.Add(this._LabelError);
		this.Controls.Add(this._TextSecret);
		this.Controls.Add(this._LabelSecret);
		this.Controls.Add(this._LabelText);
		this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.Name = "SshSecretDialog";
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "SSH Sign-In";
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.Label _LabelText;
	private System.Windows.Forms.Label _LabelSecret;
	private System.Windows.Forms.TextBox _TextSecret;
	private System.Windows.Forms.Label _LabelError;
	private System.Windows.Forms.Button _ButtonOK;
	private System.Windows.Forms.Button _ButtonCancel;
}
