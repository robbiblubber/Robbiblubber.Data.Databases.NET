namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor that sends a notification to the sessions that listen to a channel
///          (Send Notification…).</summary>
/// <remarks><para>The notification is sent with <c>NOTIFY</c> on the connection of the explorer. A channel that is written as a
///          plain name is folded to lower case, like the name after <c>LISTEN</c>; other channels are quoted.</para>
///          <para>The dialog stays open after Apply, so the notification can be sent again.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _NotifyEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of the payload in bytes.</summary>
	private const int _MAX_PAYLOAD = 7999;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a channel that is written without quotes.</summary>
	private static readonly Regex _PlainPattern = new(@"^[A-Za-z_][A-Za-z0-9_$]*$", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Channel.</summary>
	private readonly TextBox _TextChannel = new();

	/// <summary>Payload.</summary>
	private readonly TextBox _TextPayload = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 90, AcceptsReturn = true };

	/// <summary>Number of the notifications sent.</summary>
	private int _Sent = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	internal _NotifyEditor(ICatalog catalog)
	{
		_Catalog = catalog;
		Title = "postgresql:notify.title".LookUp("Send Notification");

		CatalogEditorPage page = new("postgresql:notify.page".LookUp("Notification"));
		page.AddField("postgresql:notify.channel".LookUp("&Channel:"), _TextChannel);
		page.AddField("postgresql:notify.payload".LookUp("&Payload:"), _TextPayload);
		page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), MaximumSize = new Size(440, 0),
								   Text = "postgresql:notify.hint".LookUp("All sessions that listen to the channel (LISTEN channel) get the notification, with the payload and the process ID of the sender. The SQL window shows notifications in the output.") });
		Pages = [page];

		_TextChannel.TextChanged += _Input_Changed;
		_TextPayload.TextChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that sends a notification.</summary>
	/// <param name="channel">Channel, as it is written after <c>LISTEN</c>.</param>
	/// <param name="payload">Payload, empty for none.</param>
	/// <returns>Returns the statement, for example <c>NOTIFY orders, '4711'</c>.</returns>
	internal static string _GetStatement(string channel, string payload)
	{
		channel = channel.Trim();
		string name = PostgreSqlLanguage.Instance.QuoteIdentifier(_PlainPattern.IsMatch(channel) ? channel.ToLowerInvariant() : channel);
		return ("NOTIFY " + name + ((payload.Length == 0) ? string.Empty : (", '" + payload.Replace("'", "''") + "'")));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the channel field, for tests.</summary>
	internal TextBox _ChannelBox
	{
		get { return _TextChannel; }
	}


	/// <summary>Gets the payload field, for tests.</summary>
	internal TextBox _PayloadBox
	{
		get { return _TextPayload; }
	}


	/// <summary>Gets the number of the notifications sent, for tests.</summary>
	internal int _SentCount
	{
		get { return _Sent; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			if(_TextChannel.Text.Trim().Length == 0) { return "postgresql:notify.error.channel".LookUp("Enter the channel."); }
			if(Encoding.UTF8.GetByteCount(_TextPayload.Text.ReplaceLineEndings("\n")) > _MAX_PAYLOAD)
			{
				return "postgresql:notify.error.payload".LookUp("The payload can have at most $n bytes.", ("n", _MAX_PAYLOAD));
			}
			return null;
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return ((Error is null) ? [_GetStatement(_TextChannel.Text, _TextPayload.Text.ReplaceLineEndings("\n"))] : []);
	}


	/// <inheritdoc/>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		return ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Sent++;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
