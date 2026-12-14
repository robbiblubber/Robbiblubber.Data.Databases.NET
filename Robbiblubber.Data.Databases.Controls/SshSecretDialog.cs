namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that asks for the password on an SSH server or for the passphrase of a key
///          file.</summary>
/// <remarks>The input is used for this connection attempt only; it is never saved. After a failed attempt
///          (<see cref="DbSshSecretRequest.Retry"/>) the dialog says so.</remarks>
[SupportedOSPlatform("windows")]
public sealed partial class SshSecretDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="request">Question.</param>
	/// <exception cref="ArgumentNullException">Thrown when the question is NULL.</exception>
	internal SshSecretDialog(DbSshSecretRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		InitializeComponent();

		DbSshTunnelSettings s = request.Settings;
		string server = (s.Host + ((s.Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + s.Port.ToString())));
		bool passphrase = (request.Kind == DbSshSecretKind.PASSPHRASE);

		Text = "dbclient:ssh.secret.title".LookUp("SSH Sign-In");
		if(passphrase)
		{
			_LabelText.Text = "dbclient:ssh.passphrase.text".LookUp("The key file $file is protected with a passphrase.", ("file", Path.GetFileName(s.KeyFile)));
			_LabelSecret.Text = "dbclient:ssh.passphrase.label".LookUp("Passphrase") + ":";
			_LabelError.Text = (request.Retry ? "dbclient:ssh.passphrase.wrong".LookUp("The passphrase is wrong.") : string.Empty);
		}
		else
		{
			_LabelText.Text = "dbclient:ssh.password.text".LookUp("Sign in to the SSH server as $user@$server.", ("user", s.User), ("server", server));
			_LabelSecret.Text = "dbclient:label.password".LookUp("Password") + ":";
			_LabelError.Text = (request.Retry ? "dbclient:ssh.password.wrong".LookUp("The SSH server has rejected the sign-in.") : string.Empty);
		}
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");

		ActiveControl = _TextSecret;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the input box.</summary>
	internal TextBox _SecretBox
	{
		get { return _TextSecret; }
	}


	/// <summary>Gets the error text.</summary>
	internal string _ErrorText
	{
		get { return _LabelError.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks for a password or a passphrase.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="request">Question.</param>
	/// <returns>Returns the input, NULL if the dialog has been cancelled.</returns>
	/// <remarks>Must be called on the thread of the user interface.</remarks>
	public static string? Ask(IWin32Window? owner, DbSshSecretRequest request)
	{
		using SshSecretDialog f = new(request);
		return ((f.ShowDialog(owner) == DialogResult.OK) ? f._TextSecret.Text : null);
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
