namespace Robbiblubber.Data.Databases.Controls;

partial class SshPromptDialog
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
		this._Layout = new System.Windows.Forms.TableLayoutPanel();
		this._LabelText = new System.Windows.Forms.Label();
		this._Table = new System.Windows.Forms.TableLayoutPanel();
		this._Buttons = new System.Windows.Forms.FlowLayoutPanel();
		this._ButtonCancel = new System.Windows.Forms.Button();
		this._ButtonOK = new System.Windows.Forms.Button();
		this._Layout.SuspendLayout();
		this._Buttons.SuspendLayout();
		this.SuspendLayout();
		//
		// _Layout
		//
		this._Layout.AutoSize = true;
		this._Layout.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
		this._Layout.ColumnCount = 1;
		this._Layout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
		this._Layout.Controls.Add(this._LabelText, 0, 0);
		this._Layout.Controls.Add(this._Table, 0, 1);
		this._Layout.Controls.Add(this._Buttons, 0, 2);
		this._Layout.Location = new System.Drawing.Point(12, 12);
		this._Layout.Name = "_Layout";
		this._Layout.RowCount = 3;
		this._Layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
		this._Layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
		this._Layout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
		this._Layout.Size = new System.Drawing.Size(356, 120);
		this._Layout.TabIndex = 0;
		//
		// _LabelText
		//
		this._LabelText.AutoSize = true;
		this._LabelText.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
		this._LabelText.MaximumSize = new System.Drawing.Size(356, 0);
		this._LabelText.MinimumSize = new System.Drawing.Size(356, 0);
		this._LabelText.Name = "_LabelText";
		this._LabelText.Size = new System.Drawing.Size(356, 15);
		this._LabelText.TabIndex = 0;
		this._LabelText.Text = "The SSH server asks:";
		//
		// _Table
		//
		this._Table.AutoSize = true;
		this._Table.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
		this._Table.ColumnCount = 2;
		this._Table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
		this._Table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
		this._Table.Dock = System.Windows.Forms.DockStyle.Fill;
		this._Table.Margin = new System.Windows.Forms.Padding(0);
		this._Table.Name = "_Table";
		this._Table.RowCount = 0;
		this._Table.Size = new System.Drawing.Size(356, 0);
		this._Table.TabIndex = 1;
		//
		// _Buttons
		//
		this._Buttons.AutoSize = true;
		this._Buttons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
		this._Buttons.Controls.Add(this._ButtonCancel);
		this._Buttons.Controls.Add(this._ButtonOK);
		this._Buttons.Dock = System.Windows.Forms.DockStyle.Right;
		this._Buttons.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
		this._Buttons.Margin = new System.Windows.Forms.Padding(0, 12, 0, 0);
		this._Buttons.Name = "_Buttons";
		this._Buttons.Size = new System.Drawing.Size(180, 33);
		this._Buttons.TabIndex = 2;
		//
		// _ButtonCancel
		//
		this._ButtonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
		this._ButtonCancel.Name = "_ButtonCancel";
		this._ButtonCancel.Size = new System.Drawing.Size(84, 27);
		this._ButtonCancel.TabIndex = 1;
		this._ButtonCancel.Text = "Cancel";
		this._ButtonCancel.UseVisualStyleBackColor = true;
		//
		// _ButtonOK
		//
		this._ButtonOK.DialogResult = System.Windows.Forms.DialogResult.OK;
		this._ButtonOK.Name = "_ButtonOK";
		this._ButtonOK.Size = new System.Drawing.Size(84, 27);
		this._ButtonOK.TabIndex = 0;
		this._ButtonOK.Text = "OK";
		this._ButtonOK.UseVisualStyleBackColor = true;
		//
		// SshPromptDialog
		//
		this.AcceptButton = this._ButtonOK;
		this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
		this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		this.AutoSize = true;
		this.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
		this.CancelButton = this._ButtonCancel;
		this.ClientSize = new System.Drawing.Size(380, 144);
		this.Controls.Add(this._Layout);
		this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
		this.MaximizeBox = false;
		this.MinimizeBox = false;
		this.Name = "SshPromptDialog";
		this.Padding = new System.Windows.Forms.Padding(12);
		this.ShowIcon = false;
		this.ShowInTaskbar = false;
		this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
		this.Text = "SSH Sign-In";
		this._Layout.ResumeLayout(false);
		this._Layout.PerformLayout();
		this._Buttons.ResumeLayout(false);
		this.ResumeLayout(false);
		this.PerformLayout();

	}

	#endregion

	private System.Windows.Forms.TableLayoutPanel _Layout;
	private System.Windows.Forms.Label _LabelText;
	private System.Windows.Forms.TableLayoutPanel _Table;
	private System.Windows.Forms.FlowLayoutPanel _Buttons;
	private System.Windows.Forms.Button _ButtonCancel;
	private System.Windows.Forms.Button _ButtonOK;
}
