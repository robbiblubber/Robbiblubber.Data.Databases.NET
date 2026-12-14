namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that marks an <see cref="IDbSshConnector"/> for discovery.</summary>
/// <remarks>The class needs a public parameterless constructor. The connector with the highest <see cref="Priority"/> is used.</remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DbSshConnectorAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the priority; the connector with the highest priority wins.</summary>
	public int Priority
	{
		get; set;
	}
}
