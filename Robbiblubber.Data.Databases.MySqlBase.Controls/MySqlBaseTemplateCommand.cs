namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the commands of the "New" submenu of the providers of the MySQL family
///          that open a script template for a new object in the editor: New › Database… of the server.</summary>
/// <remarks><para>The template is opened in a new tab (<see cref="CatalogCommandContext.OpenScript"/>) or, if the application has
///          no tabs, inserted into the editor (<see cref="CatalogCommandContext.CopyToEditor"/>). Nothing is executed, so the
///          catalog does not change; the explorer is refreshed after the script has run.</para>
///          <para>The template for databases is available for the server. The other objects have editors
///          (<see cref="MySqlBaseEditorCommand"/>). Derived classes pass the kind and are marked with
///          <see cref="CatalogCommandAttribute"/> for their provider.</para></remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseTemplateCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keys, locale symbols, default texts and orders of the templates by the key of the kind.</summary>
	private static readonly Dictionary<string, (string Key, string Symbol, string Text, int Order)> _Texts = new()
	{
		[CatalogKind.Database.Key] = ("new.database", "mysqlbase:command.new.database", "&Database…", 1)
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kind of the created objects.</summary>
	private readonly CatalogKind _ContentKind;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="contentKind">Kind of the created objects: <see cref="CatalogKind.Database"/>.</param>
	/// <exception cref="ArgumentException">Thrown when there is no template for the kind.</exception>
	protected MySqlBaseTemplateCommand(CatalogKind contentKind)
	{
		if(!_Texts.ContainsKey(contentKind.Key)) { throw new ArgumentException("There is no template for the kind.", nameof(contentKind)); }

		_ContentKind = contentKind;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the item that a template is created for.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the server; NULL if the template is not available for the item.</returns>
	private ICatalogItem? _GetTarget(ICatalogItem item)
	{
		return (((_ContentKind == CatalogKind.Database) && (item is MySqlBaseServerItem)) ? item : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the template for a catalog item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the script.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the template is not available for the item.</exception>
	internal string _CreateScript(ICatalogItem item)
	{
		if(_GetTarget(item) is null) { throw new InvalidOperationException("The template is not available for the item."); }

		bool maria = (((MySqlBaseCatalog) item.Catalog).Features.Flavor == MySqlBaseFlavor.MARIADB);
		return ("CREATE DATABASE new_database\n" +
				"    CHARACTER SET utf8mb4\n" +
				"    COLLATE " + (maria ? "utf8mb4_unicode_ci" : "utf8mb4_0900_ai_ci") + ";\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return _Texts[_ContentKind.Key].Key; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return _Texts[_ContentKind.Key].Symbol.LookUp(_Texts[_ContentKind.Key].Text); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return _Texts[_ContentKind.Key].Order; }
	}


	/// <inheritdoc/>
	public bool IsAvailable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return (_GetTarget(item) is not null);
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
