namespace Robbiblubber.Data.Databases.SharepointTables.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class implements the editor for the settings of SharePoint connections.</summary>
/// <remarks><para>Which settings are shown and which are required is decided by <see cref="SharepointProvider"/>: the client secret for
///          <see cref="SharepointAuthentication.CLIENT_SECRET"/>, the certificate for <see cref="SharepointAuthentication.CERTIFICATE"/>,
///          the Web Account Manager and the redirect URI for <see cref="SharepointAuthentication.INTERACTIVE"/>, and the token cache for
///          the sign-ins of a user. Hidden settings keep their values.</para>
///          <para>"Sign out" removes the cached accounts and tokens of the input (<see cref="SharepointProvider.SignOutAsync"/>), so
///          the next connection signs in again; it is shown for the sign-ins of a user.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed class SharepointEditor: DefaultProviderEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Panel with the sign-out button and its status, NULL before the inputs have been built.</summary>
	private FlowLayoutPanel? _SignOutPanel = null;

	/// <summary>Sign-out button, NULL before the inputs have been built.</summary>
	private Button? _ButtonSignOut = null;

	/// <summary>Status of the sign-out, NULL before the inputs have been built.</summary>
	private Label? _LabelSignOut = null;

	/// <summary>Determines if a sign-out is running.</summary>
	private bool _SigningOut = false;

	/// <summary>Descriptor of the provider type the inputs have been built for, NULL before.</summary>
	private DbProviderDescriptor? _Descriptor = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointEditor(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chosen sign-in.</summary>
	private SharepointAuthentication _Authentication
	{
		get { return ((_GetInputValue(nameof(SharepointProvider.Authentication)) as SharepointAuthentication?) ?? SharepointAuthentication.INTERACTIVE); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of an input.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns the trimmed text, an empty string if the input is empty.</returns>
	private string _GetText(string name)
	{
		return ((_GetInputValue(name) as string)?.Trim() ?? string.Empty);
	}


	/// <summary>Shows and enables the sign-out.</summary>
	private void _UpdateInputs()
	{
		bool user = (_Authentication is SharepointAuthentication.INTERACTIVE or SharepointAuthentication.DEVICE_CODE);

		if(_SignOutPanel is not null) { _SignOutPanel.Visible = user; }
		if(_ButtonSignOut is not null)
		{
			_ButtonSignOut.Enabled = ((!_SigningOut) && (_GetText(nameof(SharepointProvider.Site)).Length > 0) &&
									  (_GetText(nameof(SharepointProvider.ClientId)).Length > 0));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Signs out with the sign-in settings of the input.</summary>
	/// <returns>Returns a task that completes when the user has been signed out; the result is shown next to the button.</returns>
	internal async Task _SignOutAsync()
	{
		if(_SigningOut || (_LabelSignOut is null) || (_Descriptor is null)) { return; }

		_SigningOut = true;
		_UpdateInputs();
		_LabelSignOut.Text = string.Empty;

		string status;
		try
		{
			await using IDbProvider p = _Descriptor.Create();
			SaveTo(p);
			await ((SharepointProvider) p).SignOutAsync();
			status = "sharepoint:text.signedout".LookUp("Signed out. The next connection signs in again.");
		}
		catch(Exception ex) { status = "sharepoint:error.signout".LookUp("Sign-out failed: $message", ("message", ex.Message)); }
		finally { _SigningOut = false; }

		if(_LabelSignOut.IsDisposed) { return; }
		_LabelSignOut.Text = status;
		_UpdateInputs();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Adds the sign-out button.</remarks>
	protected override void _OnBuilt(DbProviderDescriptor descriptor)
	{
		_Descriptor = descriptor;

		_ButtonSignOut = new() { Text = "sharepoint:button.signout".LookUp("Sign out"), AutoSize = true, Margin = new(3, 3, 6, 3) };
		_ButtonSignOut.Click += _ButtonSignOut_Click;
		_LabelSignOut = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new(3, 8, 3, 3) };

		_SignOutPanel = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 12, 0, 3) };
		_SignOutPanel.Controls.Add(_ButtonSignOut);
		_SignOutPanel.Controls.Add(_LabelSignOut);
		_AddControl(_SignOutPanel);
	}


	/// <inheritdoc/>
	/// <remarks>Shows the inputs of the chosen sign-in first.</remarks>
	protected override void OnInputChanged(EventArgs e)
	{
		_UpdateInputs();
		base.OnInputChanged(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of the sign-out button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonSignOut_Click(object? sender, EventArgs e)
	{
		await _SignOutAsync();
	}
}
