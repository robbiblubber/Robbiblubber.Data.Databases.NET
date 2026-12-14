namespace Robbiblubber.Data.Databases.MySql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MySqlBase.Controls;



/// <summary>This class implements the command New › Procedure… for MySQL databases, which shows the routine editor.</summary>
/// <remarks>See <see cref="MySqlBaseEditorCommand"/>.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MySqlProviderDescriptor.KEY)]
internal sealed class _NewProcedureCommand: MySqlBaseEditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewProcedureCommand(): base("new.procedure")
	{}
}
