namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that shows the questions of an SSH server during the sign-in, for example for a
///          one-time code (keyboard-interactive).</summary>
/// <remarks>The dialog shows the name and the instruction of the server and one input box per question. Answers the server does
///          not echo, such as codes and passwords, are masked.</remarks>
[SupportedOSPlatform("windows")]
public sealed partial class SshPromptDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Input boxes, one per question.</summary>
	private readonly List<TextBox> _Boxes = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="request">Questions.</param>
	/// <exception cref="ArgumentNullException">Thrown when the questions are NULL.</exception>
	internal SshPromptDialog(DbSshPromptRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		InitializeComponent();

		DbSshTunnelSettings s = request.Settings;
		string server = (s.Host + ((s.Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + s.Port.ToString())));

		Text = ((request.Name.Trim().Length > 0) ? request.Name.Trim() : "dbclient:ssh.secret.title".LookUp("SSH Sign-In"));
		_LabelText.Text = ((request.Instruction.Trim().Length > 0) ? request.Instruction.Trim()
																  : "dbclient:ssh.prompt.text".LookUp("The SSH server $user@$server asks:", ("user", s.User), ("server", server)));
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");

		_Table.SuspendLayout();
		foreach((string Text, bool Echo) i in request.Prompts)
		{
			Label label = new() { Text = i.Text.Trim(), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new(0, 6, 8, 3) };
			TextBox box = new() { UseSystemPasswordChar = (!i.Echo), Width = 220, Anchor = (AnchorStyles.Left | AnchorStyles.Right), Margin = new(0, 3, 0, 3) };
			_Table.RowStyles.Add(new(SizeType.AutoSize));
			_Table.Controls.Add(label, 0, _Table.RowCount);
			_Table.Controls.Add(box, 1, _Table.RowCount);
			_Table.RowCount++;
			_Boxes.Add(box);
		}
		_Table.ResumeLayout();

		if(_Boxes.Count > 0) { ActiveControl = _Boxes[0]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the input boxes.</summary>
	internal IReadOnlyList<TextBox> _InputBoxes
	{
		get { return _Boxes; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the answers, one per question.</summary>
	public IReadOnlyList<string> Answers
	{
		get { return _Boxes.Select(m => m.Text).ToArray(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks the questions of an SSH server.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="request">Questions.</param>
	/// <returns>Returns one answer per question, NULL if the dialog has been cancelled.</returns>
	/// <remarks>Must be called on the thread of the user interface.</remarks>
	public static IReadOnlyList<string>? Ask(IWin32Window? owner, DbSshPromptRequest request)
	{
		using SshPromptDialog f = new(request);
		return ((f.ShowDialog(owner) == DialogResult.OK) ? f.Answers : null);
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
