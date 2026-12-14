namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Check Constraint… for SQLite tables: the table properties with a new constraint on its
///          page.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewCheckCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewCheckCommand(): base(CatalogConstraintType.CHECK)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _NewConstraintCommand                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string Key
	{
		get { return "new.check"; }
	}


	/// <inheritdoc/>
	public override string Text
	{
		get { return "sqlite:command.new.check".LookUp("C&heck Constraint…"); }
	}
}
