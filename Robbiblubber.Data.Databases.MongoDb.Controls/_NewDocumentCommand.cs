namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the row command New Document… for edited results of collections.</summary>
[SupportedOSPlatform("windows")]
[SqlRowCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _NewDocumentCommand: _DocumentCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewDocumentCommand(): base("new.document", "mongodb:command.new.document", "&New Document…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DocumentCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Task<SqlRowCommandResult> ExecuteAsync(SqlRowCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDocumentTarget target = (MongoDbDocumentTarget.FromTarget(context.Target) ?? throw new InvalidOperationException("The result is no collection."));
		return Task.FromResult(_Show(context, target, null));
	}
}
