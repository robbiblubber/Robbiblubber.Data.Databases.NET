namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the command Import… of the providers of the MySQL family: it runs an
///          SQL script file in a user database.</summary>
/// <remarks>Derived classes are marked with <see cref="CatalogCommandAttribute"/> for their provider.</remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseImportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected MySqlBaseImportCommand()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "import"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.IMPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.import".LookUp("Import…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for user databases.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is MySqlBaseDatabaseItem) && ReferenceEquals(MySqlBaseExportCommand._GetDatabase(item), item));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MySqlBaseDatabaseItem database = ((context.Item as MySqlBaseDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		using _ImportEditor editor = new(database);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
