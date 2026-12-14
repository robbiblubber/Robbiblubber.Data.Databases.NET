namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using Robbiblubber.Localization;



/// <summary>This class implements the options of the assistant, which rqoon shows on the tab "Joey" of its settings.</summary>
/// <remarks>The model itself is configured in a file of its own (see <see cref="_AiState"/>); the tab edits it with
///          <see cref="_AiOptionsEditor"/>.</remarks>
internal sealed class _AiOptions: DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string? Text
	{
		get { return "dbai:options".LookUp("Joey (AI)"); }
	}


	/// <summary>Gets or sets if the assistant is enabled.</summary>
	[DbSetting("dbai:option.enabled", "Enable AI support", Order = 100, Description = "Joey answers questions about SQL, rqoon and the database with the model configured below.")]
	public bool Enabled
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the model settings shared by the robbiblubber.org applications are used.</summary>
	[DbSetting("dbai:option.shared", "Use the shared model settings", Order = 110, Description = "The shared settings are also used by other robbiblubber.org applications, for example the Localization Editor.")]
	public bool UseSharedSettings
	{
		get; set;
	} = false;


	/// <summary>Gets or sets when the structure of the database is sent to the model.</summary>
	[DbSetting("dbai:option.schema", "Send the database structure", Order = 200, Description = "Tables, columns and keys help Joey to write correct SQL. Data is sent only with queries by Joey that you confirm.")]
	public _SchemaAccess SchemaAccess
	{
		get; set;
	} = _SchemaAccess.ASK;


	/// <summary>Gets or sets if the model may look up the structure itself while it answers (<see cref="_ChatTools"/>).</summary>
	/// <remarks>The structure is looked up only as <see cref="SchemaAccess"/> allows.</remarks>
	[DbSetting("dbai:option.tools", "Let Joey look up tables, columns and definitions", Order = 210,
			   Description = "Joey looks up what is needed while answering, as far as the structure may be sent. Switch it off if the model does not support tools.")]
	public bool UseTools
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the model may run read-only queries that the user confirms, one by one or for the chat.</summary>
	/// <remarks>Queries are possible only when <see cref="UseTools"/> is set and the structure may be sent.</remarks>
	[DbSetting("dbai:option.queries", "Let Joey run queries that only read", Order = 220,
			   Description = "You confirm each query, or allow them for the chat. They run on a separate connection, and up to 50 rows of a result are sent to the model.")]
	public bool AllowQueries
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if rows of a result table are sent with "Explain Result", after the user has confirmed it.</summary>
	[DbSetting("dbai:option.results", "Send result rows with \"Explain Result\"", Order = 230,
			   Description = "You confirm it each time, or for the chat. Up to 50 rows are sent. Otherwise Joey gets only the statement and the columns.")]
	public bool SendResults
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the user reviews the points Joey has picked to remember before they are remembered.</summary>
	[DbSetting("dbai:option.reviewmemory", "Show what Joey is going to remember", Order = 240,
			   Description = "When Joey remembers a chat, the points are shown and can be changed first. Otherwise Joey remembers them at once; you can change them later under Chats > Manage Chats and Memory.")]
	public bool ReviewMemory
	{
		get; set;
	} = false;


	/// <summary>Gets or sets where the tab of the assistant is shown.</summary>
	[DbSetting("dbai:option.position", "Position of the tab", Order = 300)]
	public PlugInPanelPosition PanelPosition
	{
		get; set;
	} = PlugInPanelPosition.LAST;


	/// <summary>Gets or sets if the panel is shown in a window of its own instead of a tab.</summary>
	/// <remarks>The value follows the panel: the settings show whether it is docked now (<see cref="_AiState._SyncFromPanel"/>),
	///          and saving them docks or undocks it.</remarks>
	[DbSetting("dbai:option.window", "Show Joey in a window of its own", Order = 310, Description = "The tab of Joey also has \"Undock\", and the system menu of its window \"Dock\".")]
	public bool SeparateWindow
	{
		get; set;
	} = false;
}
