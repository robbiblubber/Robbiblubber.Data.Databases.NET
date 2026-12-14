namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that asks for the user name and the password of a connection when signing in with
///          the saved settings has failed.</summary>
/// <remarks><para><see cref="SignInAsync"/> shows the error, the user name of the connection (it can be changed) and an empty password.
///          "OK" tests the input with a separate connection; a wrong input can be corrected without closing the dialog. Testing
///          takes a moment, the dialog stays responsive meanwhile.</para>
///          <para>Accepted credentials are set for the session (<see cref="IDbProvider.SetCredentials"/>), so the tabs and other
///          clones of the connection use them too; they are never saved. Cancelling removes credentials that have been tried.</para>
///          <para>An empty password can be tried, since some accounts have none.</para>
///          <para>If several clones of a connection fail at the same time, for example the tabs of a window, only the first one
///          asks; the others wait for its result.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed partial class ConnectionSignInDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Results of the dialogs that are open, per identifier of the connection.</summary>
	private static readonly Dictionary<string, Task<bool>> _Pending = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection.</summary>
	private readonly IDbProvider _Provider;

	/// <summary>Determines if the input is being tested.</summary>
	private bool _Busy = false;

	/// <summary>Determines if credentials have been set by the dialog.</summary>
	private bool _Tried = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Connection.</param>
	/// <param name="error">Message of the failed sign-in.</param>
	internal ConnectionSignInDialog(IDbProvider provider, string error)
	{
		ArgumentNullException.ThrowIfNull(provider);

		InitializeComponent();

		_Provider = provider;

		Text = "dbclient:signin.title".LookUp("Sign In");
		_LabelText.Text = "dbclient:signin.text".LookUp("Sign in to \"$name\".", ("name", provider.Name));
		_LabelUser.Text = "dbclient:label.user".LookUp("User") + ":";
		_LabelPassword.Text = "dbclient:label.password".LookUp("Password") + ":";
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");
		_LabelError.Text = error;

		_TextUser.Text = provider.GetUserName();
		ActiveControl = ((_TextUser.Text.Length > 0) ? _TextPassword : _TextUser);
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


	/// <summary>Enables or disables the input while it is tested.</summary>
	/// <param name="busy">Determines if the input is being tested.</param>
	private void _SetBusy(bool busy)
	{
		_Busy = busy;
		_TextUser.Enabled = _TextPassword.Enabled = _ButtonOK.Enabled = _ButtonCancel.Enabled = (!busy);
		UseWaitCursor = busy;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user box.</summary>
	internal TextBox _UserBox
	{
		get { return _TextUser; }
	}


	/// <summary>Gets the password box.</summary>
	internal TextBox _PasswordBox
	{
		get { return _TextPassword; }
	}


	/// <summary>Gets the error text.</summary>
	internal string _ErrorText
	{
		get { return _LabelError.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the input for the session and tests it, as OK does.</summary>
	/// <returns>Returns TRUE if signing in has succeeded and the dialog can be closed with OK, otherwise returns FALSE.</returns>
	internal async Task<bool> _AcceptAsync()
	{
		if(_Busy) { return false; }

		_SetBusy(true);
		_LabelError.Text = "dbclient:text.signingin".LookUp("Signing in…");

		string? error = null;
		try
		{
			_Provider.SetCredentials(_TextUser.Text, _TextPassword.Text);
			_Tried = true;
			await _Provider.TestAsync();
		}
		catch(Exception ex) { error = ex.Message; }

		if(IsDisposed) { return (error is null); }
		_SetBusy(false);

		if(error is null)
		{
			_LabelError.Text = string.Empty;
			return true;
		}
		_ShowError(error);
		return false;
	}


	/// <summary>Removes the credentials that have been tried, as cancelling does.</summary>
	internal void _Discard()
	{
		if(_Tried) { _Provider.ClearCredentials(); }
		_Tried = false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks for the user name and the password after an error, if the error is a failed sign-in.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="provider">Connection.</param>
	/// <param name="error">Exception thrown when the connection was opened.</param>
	/// <returns>Returns TRUE if credentials have been entered and signing in with them has succeeded, so opening can be repeated;
	///          FALSE if the error is no failed sign-in, the provider does not support credentials or the dialog has been
	///          cancelled.</returns>
	/// <remarks>Must be called on the thread of the user interface.</remarks>
	public static async Task<bool> SignInAsync(IWin32Window? owner, IDbProvider provider, Exception error)
	{
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentNullException.ThrowIfNull(error);
		if((!provider.SupportsCredentials) || (!provider.IsAuthenticationError(error))) { return false; }

		if(_Pending.TryGetValue(provider.Id, out Task<bool>? pending)) { return await pending; }

		TaskCompletionSource<bool> result = new();
		_Pending[provider.Id] = result.Task;
		bool rval = false;
		try
		{
			using ConnectionSignInDialog f = new(provider, error.Message);
			rval = (f.ShowDialog(owner) == DialogResult.OK);
			if(!rval) { f._Discard(); }
		}
		finally
		{
			_Pending.Remove(provider.Id);
			result.SetResult(rval);
		}
		return rval;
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
