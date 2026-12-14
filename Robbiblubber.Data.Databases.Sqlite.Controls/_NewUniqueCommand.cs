namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Unique Constraint… for SQLite tables: the table properties with a new constraint on its
///          page.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _NewUniqueCommand: _NewConstraintCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUniqueCommand(): base(CatalogConstraintType.UNIQUE)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _NewConstraintCommand                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string Key
	{
		get { return "new.unique"; }
	}


	/// <inheritdoc/>
	public override string Text
	{
		get { return "sqlite:command.new.unique".LookUp("&Unique Constraint…"); }
	}
}
