namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window that sends feedback to robbiblubber.org (Help &gt; Give Feedback).</summary>
/// <remarks><para>The user chooses the kind of feedback (general feedback, bug report, feature proposal or support request), can
///          enter contact information for an answer, writes the text and rates rqoon with up to five stars (none if not rated).
///          System information (<see cref="_GetSystemInfo"/>) is sent unless the user unchecks it. Send is enabled when there is a
///          text.</para>
///          <para>The feedback is sent as JSON to <see cref="_URL"/> (<see cref="_CreateJson"/>). While it is being sent the input is
///          disabled; Cancel stops sending. If sending fails the window stays open with the input, so the user can try again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _FeedbackWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Address the feedback is sent to.</summary>
	internal const string _URL = "https://robbiblubber.org/feedback/api/items";

	/// <summary>Key of the application.</summary>
	internal const string _APP_KEY = "rqoon";

	/// <summary>Maximum length of the contact information.</summary>
	internal const int _MAX_CONTACT = 255;

	/// <summary>Maximum length of the text.</summary>
	internal const int _MAX_TEXT = 10000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of feedback: code that is sent, locale key and default text.</summary>
	internal static readonly IReadOnlyList<(string Code, string Key, string Text)> _Types =
		[("f", "rqoon:feedback.type.general", "General Feedback"), ("b", "rqoon:feedback.type.bug", "Bug Report"),
		 ("p", "rqoon:feedback.type.proposal", "Feature Proposal"), ("s", "rqoon:feedback.type.support", "Support Request")];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Label of the kind.</summary>
	private readonly Label _LabelType = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>Kind of feedback.</summary>
	private readonly ComboBox _ComboType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Anchor = AnchorStyles.Left, Margin = new Padding(0) };

	/// <summary>Label of the contact information.</summary>
	private readonly Label _LabelContact = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) };

	/// <summary>Contact information.</summary>
	private readonly TextBox _TextContact = new() { Dock = DockStyle.Fill, MaxLength = _MAX_CONTACT, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Note on the contact information.</summary>
	private readonly Label _LabelContactNote = new() { AutoSize = true, Margin = new Padding(0, 2, 0, 0) };

	/// <summary>Label of the text.</summary>
	private readonly Label _LabelText = new() { AutoSize = true, Margin = new Padding(0, 10, 0, 4) };

	/// <summary>Text.</summary>
	private readonly TextBox _TextText = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
												 MaxLength = _MAX_TEXT, Margin = new Padding(0) };

	/// <summary>Label of the rating.</summary>
	private readonly Label _LabelRating = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) };

	/// <summary>Rating.</summary>
	private readonly _StarRating _Stars = new() { Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) };

	/// <summary>Text of the rating.</summary>
	private readonly Label _LabelStars = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 0, 0) };

	/// <summary>Determines if the system information is sent.</summary>
	private readonly CheckBox _CheckSysInfo = new() { AutoSize = true, Checked = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) };

	/// <summary>Shows the system information.</summary>
	private readonly LinkLabel _LinkSysInfo = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 0, 0) };

	/// <summary>Status line: where the feedback goes, or that it is being sent.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>"Send" button.</summary>
	private readonly Button _ButtonSend = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true, Margin = new Padding(8, 0, 0, 0) };

	/// <summary>"Cancel" button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true,
													Margin = new Padding(8, 0, 0, 0) };

	/// <summary>Cancels sending, NULL while nothing is being sent.</summary>
	private CancellationTokenSource? _Sending;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _FeedbackWindow(): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(560, 440);
		MinimumSize = new Size(440, 380);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "rqoon:feedback.title".LookUp("Give Feedback");

		_LabelType.Text = "rqoon:feedback.type".LookUp("&Kind:");
		foreach((_, string key, string text) in _Types) { _ComboType.Items.Add(key.LookUp(text)); }
		_ComboType.SelectedIndex = 0;
		_LabelContact.Text = "rqoon:feedback.contact".LookUp("&Contact information:");
		_LabelContactNote.Text = "rqoon:feedback.contactnote".LookUp("Optional: an e-mail address or another way to reach you, if you would like an answer.");
		_LabelText.Text = "rqoon:feedback.text".LookUp("&Text:");
		_LabelRating.Text = "rqoon:feedback.rating".LookUp("&How do you like rqoon?");
		_Stars.AccessibleName = _LabelRating.Text.Replace("&", string.Empty);
		_CheckSysInfo.Text = "rqoon:feedback.sysinfo".LookUp("Include system &information");
		_LinkSysInfo.Text = "rqoon:feedback.sysinfoshow".LookUp("What is sent?");
		_ButtonSend.Text = "rqoon:feedback.send".LookUp("&Send");
		_ButtonCancel.Text = "rqoon:feedback.cancel".LookUp("Cancel");
		_LabelStatus.Text = _GetDefaultStatus();
		_LabelContactNote.ForeColor = SystemColors.GrayText;
		_LabelStatus.ForeColor = SystemColors.GrayText;
		_UpdateStars();

		_TextText.TextChanged += (s, e) => _UpdateButtons();
		_Stars._ValueChanged += (s, e) => _UpdateStars();
		_ButtonSend.Click += _ButtonSend_Click;
		_ButtonCancel.Click += _ButtonCancel_Click;
		_LinkSysInfo.LinkClicked += _LinkSysInfo_LinkClicked;

		TableLayoutPanel fields = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 3, Margin = new Padding(0) };
		fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		fields.Controls.Add(_LabelType, 0, 0);
		fields.Controls.Add(_ComboType, 1, 0);
		fields.Controls.Add(_LabelContact, 0, 1);
		fields.Controls.Add(_TextContact, 1, 1);
		fields.Controls.Add(_LabelContactNote, 1, 2);

		FlowLayoutPanel rating = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
		rating.Controls.Add(_LabelRating);
		rating.Controls.Add(_Stars);
		rating.Controls.Add(_LabelStars);

		FlowLayoutPanel sysinfo = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
		sysinfo.Controls.Add(_CheckSysInfo);
		sysinfo.Controls.Add(_LinkSysInfo);

		TableLayoutPanel buttons = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		buttons.Controls.Add(_LabelStatus, 0, 0);
		buttons.Controls.Add(_ButtonSend, 1, 0);
		buttons.Controls.Add(_ButtonCancel, 2, 0);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(fields, 0, 0);
		layout.Controls.Add(_LabelText, 0, 1);
		layout.Controls.Add(_TextText, 0, 2);
		layout.Controls.Add(rating, 0, 3);
		layout.Controls.Add(sysinfo, 0, 4);
		layout.Controls.Add(buttons, 0, 5);
		Controls.Add(layout);

		CancelButton = _ButtonCancel;
		ActiveControl = _TextText;
		_UpdateButtons();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the function that creates the handler of the HTTP requests, NULL for the default handler.</summary>
	/// <remarks>Tests set a handler that answers the requests without the network.</remarks>
	internal static Func<HttpMessageHandler>? _CreateHandler
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the kind of feedback: <c>f</c>, <c>b</c>, <c>p</c> or <c>s</c>.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _Type
	{
		get { return _Types[Math.Max(0, _ComboType.SelectedIndex)].Code; }
		set
		{
			int i = _Types.ToList().FindIndex(m => m.Code == value);
			if(i < 0) { throw new ArgumentException("The kind " + value + " is not known.", nameof(value)); }
			_ComboType.SelectedIndex = i;
		}
	}


	/// <summary>Gets or sets the contact information.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _Contact
	{
		get { return _TextContact.Text; }
		set { _TextContact.Text = value; }
	}


	/// <summary>Gets or sets the text.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _Text
	{
		get { return _TextText.Text; }
		set { _TextText.Text = value; }
	}


	/// <summary>Gets or sets the rating: 1 to 5 stars, 0 if there is none.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _Rating
	{
		get { return _Stars._Rating; }
		set { _Stars._Rating = value; }
	}


	/// <summary>Gets or sets if the system information is sent.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _SendSystemInfo
	{
		get { return _CheckSysInfo.Checked; }
		set { _CheckSysInfo.Checked = value; }
	}


	/// <summary>Gets the Send button.</summary>
	internal Button _Send
	{
		get { return _ButtonSend; }
	}


	/// <summary>Gets the error of the last attempt to send, NULL if there is none; tests read it instead of the message box.</summary>
	internal string? _LastError
	{
		get; private set;
	}


	/// <summary>Gets or sets if messages are shown; tests turn them off.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ShowMessages
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the JSON that is sent.</summary>
	/// <param name="type">Kind of feedback: <c>f</c>, <c>b</c>, <c>p</c> or <c>s</c>.</param>
	/// <param name="version">Version of the application.</param>
	/// <param name="contact">Contact information.</param>
	/// <param name="text">Text.</param>
	/// <param name="sysinfo">System information, NULL if it is not sent.</param>
	/// <param name="stars">Rating: 1 to 5 stars, 0 if there is none.</param>
	/// <returns>Returns the JSON object <c>{"type", "appkey", "appv", "contact", "text", "sysinfo", "stars"}</c>; the contact
	///          information and the text are trimmed, <c>sysinfo</c> is <c>null</c> if it is not sent.</returns>
	internal static string _CreateJson(string type, string version, string contact, string text, string? sysinfo, int stars)
	{
		using MemoryStream stream = new();
		using(Utf8JsonWriter writer = new(stream))
		{
			writer.WriteStartObject();
			writer.WriteString("type", type);
			writer.WriteString("appkey", _APP_KEY);
			writer.WriteString("appv", version);
			writer.WriteString("contact", contact.Trim());
			writer.WriteString("text", text.Trim());
			if(sysinfo is null) { writer.WriteNull("sysinfo"); } else { writer.WriteString("sysinfo", sysinfo); }
			writer.WriteNumber("stars", Math.Clamp(stars, 0, _StarRating._MAX));
			writer.WriteEndObject();
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}


	/// <summary>Gets the system information: the versions of rqoon, Windows and .NET, the language, and the providers and loaded
	///          plug-ins with their versions.</summary>
	/// <returns>Returns the information, one item per line.</returns>
	internal static string _GetSystemInfo()
	{
		StringBuilder rval = new();
		rval.Append("rqoon: ").Append(_GetVersion()).Append('\n');
		rval.Append("OS: ").Append(RuntimeInformation.OSDescription).Append(" (").Append(RuntimeInformation.OSArchitecture).Append(")\n");
		rval.Append(".NET: ").Append(RuntimeInformation.FrameworkDescription).Append(" (").Append(RuntimeInformation.ProcessArchitecture).Append(")\n");
		rval.Append("Language: ").Append(Locale.Current?.Key ?? "-").Append(", culture ").Append(CultureInfo.CurrentCulture.Name).Append('\n');
		rval.Append("Providers: ").Append(string.Join(", ", DbProviders.All.Select(m => m.Key + " " + (m.GetType().Assembly.GetName().Version?.ToString(3) ?? "?")))).Append('\n');

		IEnumerable<PlugInEntry> plugins = [];
		try
		{
			plugins = _Program._PlugIns.Entries.Where(m => m.State == PlugInState.LOADED).ToList();
		}
		catch(Exception) {}
		rval.Append("Plug-ins: ").Append(plugins.Any() ? string.Join(", ", plugins.Select(m => m.Name + " " + (m.Version?.ToString(3) ?? "?"))) : "-");
		return rval.ToString();
	}


	/// <summary>Sends feedback.</summary>
	/// <param name="json">JSON (<see cref="_CreateJson"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns NULL if the feedback has been sent, otherwise the error.</returns>
	/// <exception cref="OperationCanceledException">Thrown when sending has been cancelled.</exception>
	internal static async Task<string?> _SendAsync(string json, CancellationToken cancellationToken = default)
	{
		using HttpClient client = new(_CreateHandler?.Invoke() ?? new HttpClientHandler(), true) { Timeout = TimeSpan.FromSeconds(30) };
		client.DefaultRequestHeaders.UserAgent.ParseAdd(_APP_KEY + "/" + _GetVersion());
		using StringContent content = new(json, Encoding.UTF8, "application/json");

		try
		{
			using HttpResponseMessage response = await client.PostAsync(_URL, content, cancellationToken).ConfigureAwait(false);
			if(response.IsSuccessStatusCode) { return null; }

			return "rqoon:feedback.status".LookUp("The server answered $status.", ("status", ((int) response.StatusCode).ToString() + " " + response.ReasonPhrase));
		}
		catch(OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch(TaskCanceledException)
		{
			return "rqoon:feedback.timeout".LookUp("The server did not answer in time.");
		}
		catch(HttpRequestException ex)
		{
			return ex.Message;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the version of the application.</summary>
	/// <returns>Returns the version, for example <c>4.0.0</c>.</returns>
	private static string _GetVersion()
	{
		return VersionOp.ApplicationVersion.ToVersionString();
	}


	/// <summary>Gets the status line while nothing is being sent.</summary>
	/// <returns>Returns the text.</returns>
	private static string _GetDefaultStatus()
	{
		return "rqoon:feedback.target".LookUp("The feedback is sent to robbiblubber.org.");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends the feedback; on success the window is closed with OK.</summary>
	/// <returns>Returns TRUE if the feedback has been sent, FALSE if it has failed or has been cancelled.</returns>
	internal async Task<bool> _SendFeedbackAsync()
	{
		if((_Sending is not null) || (!_ButtonSend.Enabled)) { return false; }

		string json = _CreateJson(_Type, _GetVersion(), _Contact, _Text, (_CheckSysInfo.Checked ? _GetSystemInfo() : null), _Rating);
		using CancellationTokenSource sending = new();
		_Sending = sending;
		_LastError = null;
		_SetBusy(true);

		string? error;
		try
		{
			error = await _SendAsync(json, sending.Token);
		}
		catch(OperationCanceledException)
		{
			return false;
		}
		finally
		{
			_Sending = null;
			if(!IsDisposed) { _SetBusy(false); }
		}
		if(IsDisposed) { return (error is null); }

		if(error is not null)
		{
			_LastError = error;
			if(_ShowMessages)
			{
				ThemedMessageBox.Show(this, "rqoon:feedback.failed".LookUp("The feedback could not be sent: $message", ("message", error)), Text,
									  MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
			return false;
		}

		if(_ShowMessages)
		{
			ThemedMessageBox.Show(this, "rqoon:feedback.thanks".LookUp("Thank you for your feedback!"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		DialogResult = DialogResult.OK;
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Updates the Send button: it is enabled when there is a text and nothing is being sent.</summary>
	private void _UpdateButtons()
	{
		_ButtonSend.Enabled = ((_Sending is null) && (_TextText.Text.Trim().Length > 0));
	}


	/// <summary>Updates the text of the rating.</summary>
	private void _UpdateStars()
	{
		_LabelStars.Text = ((_Stars._Rating == 0) ? "rqoon:feedback.norating".LookUp("(not rated)")
												  : "rqoon:feedback.stars".LookUp("$count of 5", ("count", _Stars._Rating.ToString())));
	}


	/// <summary>Disables the input while the feedback is being sent, and enables it again.</summary>
	/// <param name="busy">Determines if the feedback is being sent.</param>
	private void _SetBusy(bool busy)
	{
		_ComboType.Enabled = _TextContact.Enabled = _Stars.Enabled = _CheckSysInfo.Enabled = (!busy);
		_TextText.ReadOnly = busy;
		_LabelStatus.Text = (busy ? "rqoon:feedback.sending".LookUp("Sending…") : _GetDefaultStatus());
		UseWaitCursor = busy;
		_UpdateButtons();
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


	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_Sending?.Cancel();
		base.OnFormClosing(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>"Send" clicked: the feedback is sent.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonSend_Click(object? sender, EventArgs e)
	{
		await _SendFeedbackAsync();
	}


	/// <summary>"What is sent?" clicked: the system information is shown.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _LinkSysInfo_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
	{
		ThemedMessageBox.Show(this, _GetSystemInfo(), _CheckSysInfo.Text.Replace("&", string.Empty), MessageBoxButtons.OK, MessageBoxIcon.Information);
	}


	/// <summary>"Cancel" clicked: sending is stopped and the window is closed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCancel_Click(object? sender, EventArgs e)
	{
		_Sending?.Cancel();
	}
}
