namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that asks if an unknown or changed host key of an SSH server is trusted.</summary>
/// <remarks><para>The dialog shows the server, the algorithm and the SHA256 fingerprint of the key, as OpenSSH does. "Always trust"
///          saves the key (<see cref="DbSshHostKeyDecision.ACCEPT_ALWAYS"/>), "Only this time" trusts it until the application
///          ends (<see cref="DbSshHostKeyDecision.ACCEPT_ONCE"/>), "Cancel" rejects it.</para>
///          <para>For a changed key, the dialog warns that the connection could be intercepted and shows the known key as well;
///          "Cancel" is the default button then.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed partial class SshHostKeyDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="request">Question.</param>
	/// <exception cref="ArgumentNullException">Thrown when the question is NULL.</exception>
	internal SshHostKeyDialog(DbSshHostKeyRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		InitializeComponent();

		DbSshHostKey key = request.Key;
		string server = (key.Host + ((key.Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + key.Port.ToString())));
		bool changed = (request.Status == DbSshHostKeyStatus.CHANGED);

		Text = "dbclient:ssh.hostkey.title".LookUp("SSH Host Key");
		_LabelText.Text = (changed ? "dbclient:ssh.hostkey.changed".LookUp("WARNING: The host key of $server has changed. Someone could be intercepting the connection. Only trust the new key if you know why it has changed.", ("server", server))
								   : "dbclient:ssh.hostkey.unknown".LookUp("The host key of $server is unknown. Trust it only if the fingerprint matches the key of the server.", ("server", server)));
		_LabelAlgorithm.Text = "dbclient:ssh.hostkey.algorithm".LookUp("Algorithm") + ":";
		_LabelFingerprint.Text = "dbclient:ssh.hostkey.fingerprint".LookUp("Fingerprint") + ":";
		_LabelKnown.Text = "dbclient:ssh.hostkey.known".LookUp("Known key") + ":";
		_TextAlgorithm.Text = key.Algorithm;
		_TextFingerprint.Text = key.Fingerprint;
		_TextKnown.Text = ((request.KnownKey is null) ? string.Empty : (request.KnownKey.Algorithm + " " + request.KnownKey.Fingerprint));
		_LabelKnown.Visible = _TextKnown.Visible = changed;

		_ButtonAlways.Text = (changed ? "dbclient:ssh.hostkey.replace".LookUp("&Replace Key") : "dbclient:ssh.hostkey.always".LookUp("&Always Trust"));
		_ButtonOnce.Text = "dbclient:ssh.hostkey.once".LookUp("&Only This Time");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");
		_Icon.Image = (changed ? SystemIcons.Warning : SystemIcons.Question).ToBitmap();

		AcceptButton = (changed ? _ButtonCancel : _ButtonAlways);
		ActiveControl = (changed ? _ButtonCancel : _ButtonAlways);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the button that trusts the key always.</summary>
	internal Button _AlwaysButton
	{
		get { return _ButtonAlways; }
	}


	/// <summary>Gets the button that trusts the key this time.</summary>
	internal Button _OnceButton
	{
		get { return _ButtonOnce; }
	}


	/// <summary>Gets the box with the known key.</summary>
	internal TextBox _KnownBox
	{
		get { return _TextKnown; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the decision.</summary>
	public DbSshHostKeyDecision Decision
	{
		get; private set;
	} = DbSshHostKeyDecision.REJECT;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks if a host key is trusted.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="request">Question.</param>
	/// <returns>Returns the decision.</returns>
	/// <remarks>Must be called on the thread of the user interface.</remarks>
	public static DbSshHostKeyDecision Ask(IWin32Window? owner, DbSshHostKeyRequest request)
	{
		using SshHostKeyDialog f = new(request);
		f.ShowDialog(owner);
		return f.Decision;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of the "Always trust" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAlways_Click(object? sender, EventArgs e)
	{
		Decision = DbSshHostKeyDecision.ACCEPT_ALWAYS;
		DialogResult = DialogResult.OK;
	}


	/// <summary>Handles the Click event of the "Only this time" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOnce_Click(object? sender, EventArgs e)
	{
		Decision = DbSshHostKeyDecision.ACCEPT_ONCE;
		DialogResult = DialogResult.OK;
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
