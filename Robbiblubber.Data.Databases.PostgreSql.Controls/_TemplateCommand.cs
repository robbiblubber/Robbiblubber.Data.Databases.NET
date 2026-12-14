namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class is the base of the commands of the "New" submenu that open a script template for a new object in the
///          editor, for example New › Function….</summary>
/// <remarks><para>The template is opened in a new tab (<see cref="CatalogCommandContext.OpenScript"/>) or, if the application has
///          no tabs, inserted into the editor (<see cref="CatalogCommandContext.CopyToEditor"/>). Nothing is executed, so the
///          catalog does not change; the explorer is refreshed after the script has run.</para>
///          <para>Templates of schema objects are available for the schemas and their folders of the kind, except for system
///          schemas; the others for the database and its folder of the kind. The folder of the kind may be in another folder of
///          the schema or the database. Templates with a group folder (for example "Foreign Data" or "Text Search") are available
///          for the group folder and the folder of the kind instead of the schema; those of the database (for example "Foreign
///          Data") also for the database.</para></remarks>
[SupportedOSPlatform("windows")]
internal abstract class _TemplateCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locale symbol of the text.</summary>
	private readonly string _Symbol;

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;

	/// <summary>Kind of the created objects.</summary>
	private readonly CatalogKind _ContentKind;

	/// <summary>Determines if the objects belong to the database instead of a schema.</summary>
	private readonly bool _Database;

	/// <summary>Locale symbol of the folder that holds the folder of the kind, NULL for none.</summary>
	private readonly string? _Group;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="symbol">Locale symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	/// <param name="order">Order in the menu.</param>
	/// <param name="contentKind">Kind of the created objects.</param>
	/// <param name="database">Determines if the objects belong to the database instead of a schema.</param>
	/// <param name="group">Locale symbol of the folder of the schema or the database that holds the folder of the kind; if it is
	///                     set, the template is also available for that folder, and templates of schema objects are not
	///                     available for the schema itself. NULL for none.</param>
	protected _TemplateCommand(string key, string symbol, string defaultText, int order, CatalogKind contentKind, bool database = false, string? group = null)
	{
		Key = key;
		_Symbol = symbol;
		_DefaultText = defaultText;
		Order = order;
		_ContentKind = contentKind;
		_Database = database;
		_Group = group;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if an item is in the database of the connection.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns TRUE if one of the parents of the item is the database, otherwise returns FALSE.</returns>
	private static bool _IsInDatabase(ICatalogItem item)
	{
		for(ICatalogItem? i = item.Parent; i is not null; i = i.Parent)
		{
			if(i is PostgreSqlDatabaseItem) { return true; }
		}
		return false;
	}


	/// <summary>Gets the schema of an item: the schema itself or the schema that holds it.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a schema.</returns>
	private static PostgreSqlSchemaItem? _GetSchema(ICatalogItem item)
	{
		for(ICatalogItem? i = item; i is not null; i = i.Parent)
		{
			if(i is PostgreSqlSchemaItem rval) { return rval; }
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the template.</summary>
	/// <param name="schema">Schema as it is written in SQL, NULL for objects of the database.</param>
	/// <returns>Returns the script.</returns>
	protected abstract string _GetTemplate(string? schema);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the template for a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the script.</returns>
	internal string _CreateScript(ICatalogItem item)
	{
		if(_Database) { return _GetTemplate(null); }

		ICatalogItem schema = ((ICatalogItem?) _GetSchema(item) ?? item);
		return _GetTemplate(PostgreSqlLanguage.Instance.QuoteIdentifier(schema.Name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return _Symbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsAvailable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(_Database)
		{
			if(item is PostgreSqlDatabaseItem) { return true; }
			return ((item is CatalogFolder f) && ((f.ContentKind == _ContentKind) || ((_Group is not null) && (f.LocaleSymbol == _Group))) && _IsInDatabase(f));
		}
		if(item is PostgreSqlSchemaItem s) { return ((_Group is null) && !s.Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
		return ((item is CatalogFolder g) && ((g.ContentKind == _ContentKind) || ((_Group is not null) && (g.LocaleSymbol == _Group))) &&
				(_GetSchema(g) is PostgreSqlSchemaItem p) && (!p.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the application can neither open nor insert a script.</exception>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		Action<string> open = (context.OpenScript ?? context.CopyToEditor ?? throw new InvalidOperationException("The application cannot open scripts."));
		open(_CreateScript(context.Item));
		return Task.FromResult(CatalogCommandResult.None);
	}
}
