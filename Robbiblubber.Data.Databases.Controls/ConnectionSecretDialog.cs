namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that asks for the password of a connection file.</summary>
/// <remarks><para><see cref="Unlock"/> asks for the password of a locked file and unlocks it; a wrong password can be corrected without
///          closing the dialog. Deriving the key takes a moment, the dialog stays responsive meanwhile.</para>
///          <para><see cref="RequestSecret"/> asks for a new password twice and shows its strength; it does not change the
///          file.</para>
///          <para>"OK" is enabled only when a password has been entered and, for a new password, both boxes match.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed partial class ConnectionSecretDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection file.</summary>
	private readonly ConnectionFile _File;

	/// <summary>Determines if the dialog unlocks the file; FALSE if it asks for a new password.</summary>
	private readonly bool _Unlock;

	/// <summary>Determines if the file is being unlocked.</summary>
	private bool _Busy = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="unlock">Determines if the dialog unlocks the file; FALSE if it asks for a new password.</param>
	internal ConnectionSecretDialog(ConnectionFile file, bool unlock)
	{
		ArgumentNullException.ThrowIfNull(file);

		InitializeComponent();

		_File = file;
		_Unlock = unlock;

		_LabelPassword.Text = "dbclient:label.password".LookUp("Password") + ":";
		_LabelConfirm.Text = "dbclient:label.confirm".LookUp("Confirm") + ":";
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");
		_LabelError.Text = string.Empty;

		if(unlock)
		{
			Text = "dbclient:secret.unlock.title".LookUp("Unlock Connection File");
			_LabelText.Text = "dbclient:secret.unlock.text".LookUp("Enter the password of \"$file\".", ("file", file.Name));

			_LabelConfirm.Visible = _TextConfirm.Visible = _Strength.Visible = false;
			int d = (_LabelError.Top - _LabelConfirm.Top);
			_LabelError.Top -= d;
			ClientSize = new(ClientSize.Width, (ClientSize.Height - d));
		}
		else
		{
			Text = "dbclient:secret.set.title".LookUp("Set Password");
			_LabelText.Text = "dbclient:secret.set.text".LookUp("Enter the new password of \"$file\".", ("file", file.Name));
		}

		_UpdateState();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows an error and focuses the password.</summary>
	/// <param name="text">Text.</param>
	private void _ShowError(string text)
	{
		_LabelError.Text = text;
		_TextPassword.Focus();
		_TextPassword.SelectAll();
	}


	/// <summary>Enables OK for the input and shows if the passwords do not match.</summary>
	/// <remarks>A mismatch is shown as soon as the confirmation is no longer the beginning of the password.</remarks>
	private void _UpdateState()
	{
		if(_Busy) { return; }

		string password = _TextPassword.Text;
		string confirm = _TextConfirm.Text;
		bool match = (_Unlock || (password == confirm));

		_ButtonOK.Enabled = ((password.Length > 0) && match);
		_LabelError.Text = ((match || password.StartsWith(confirm, StringComparison.Ordinal))
							? string.Empty : "dbclient:error.mismatch".LookUp("The passwords do not match."));
	}


	/// <summary>Enables or disables the input while the file is unlocked.</summary>
	/// <param name="busy">Determines if the file is being unlocked.</param>
	private void _SetBusy(bool busy)
	{
		_Busy = busy;
		_TextPassword.Enabled = _ButtonOK.Enabled = _ButtonCancel.Enabled = (!busy);
		UseWaitCursor = busy;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the password box.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the confirmation box.</summary>
	internal TextBox _ConfirmBox
	{
		get { return _TextConfirm; }
	}


	/// <summary>Gets the OK button.</summary>
	internal Button _OKButton
	{
		get { return _ButtonOK; }
	}


	/// <summary>Gets the error text.</summary>
	internal string _ErrorText
	{
		get { return _LabelError.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the input as OK does and unlocks the file or sets <see cref="Secret"/>.</summary>
	/// <returns>Returns TRUE if the dialog can be closed with OK, otherwise returns FALSE.</returns>
	internal async Task<bool> _AcceptAsync()
	{
		if(_Busy) { return false; }

		if(_TextPassword.Text.Length == 0)
		{
			_ShowError("dbclient:error.nopassword".LookUp("Please enter a password."));
			return false;
		}

		if(!_Unlock)
		{
			if(_TextPassword.Text != _TextConfirm.Text)
			{
				_ShowError("dbclient:error.mismatch".LookUp("The passwords do not match."));
				return false;
			}
			Secret = _TextPassword.Text;
			return true;
		}

		_SetBusy(true);
		_LabelError.Text = "dbclient:text.unlocking".LookUp("Checking the password…");

		bool rval;
		string? error = null;
		try
		{
			rval = await _File.UnlockAsync(_TextPassword.Text);
		}
		catch(Exception ex)
		{
			rval = false;
			error = ex.Message;
		}

		if(IsDisposed) { return rval; }
		_SetBusy(false);

		if(rval)
		{
			_LabelError.Text = string.Empty;
		}
		else { _ShowError(error ?? "dbclient:error.wrongpassword".LookUp("The password is wrong.")); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the new password, NULL if it has not been entered.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string? Secret
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks for the password of a locked connection file and unlocks it.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="file">Connection file.</param>
	/// <returns>Returns TRUE if the file is unlocked, FALSE if the dialog has been cancelled.</returns>
	public static bool Unlock(IWin32Window? owner, ConnectionFile file)
	{
		ArgumentNullException.ThrowIfNull(file);
		if(!file.IsLocked) { return true; }

		using ConnectionSecretDialog f = new(file, true);
		return ((f.ShowDialog(owner) == DialogResult.OK) && (!file.IsLocked));
	}


	/// <summary>Asks for a new password of a connection file.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="file">Connection file; it is not changed.</param>
	/// <returns>Returns the new password, NULL if the dialog has been cancelled.</returns>
	public static string? RequestSecret(IWin32Window? owner, ConnectionFile file)
	{
		ArgumentNullException.ThrowIfNull(file);

		using ConnectionSecretDialog f = new(file, false);
		return ((f.ShowDialog(owner) == DialogResult.OK) ? f.Secret : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of the OK button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(await _AcceptAsync() && (!IsDisposed)) { DialogResult = DialogResult.OK; }
	}


	/// <summary>Handles the TextChanged event of the password boxes.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Text_TextChanged(object? sender, EventArgs e)
	{
		_UpdateState();
	}


	/// <summary>Handles the FormClosing event of the dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Dialog_FormClosing(object? sender, FormClosingEventArgs e)
	{
		if(_Busy) { e.Cancel = true; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}
}
