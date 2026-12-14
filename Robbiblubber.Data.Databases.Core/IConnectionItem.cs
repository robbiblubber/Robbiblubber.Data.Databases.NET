namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are items of a connection file: providers and folders.</summary>
public interface IConnectionItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the item.</summary>
	public string Name { get; }


	/// <summary>Gets the folder that contains the item, NULL if the item is not part of a connection file.</summary>
	public ConnectionFolder? Parent { get; }
}
