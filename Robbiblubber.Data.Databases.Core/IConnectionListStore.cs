namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface store the list of connection files loaded by a user.</summary>
/// <remarks>The default implementation is <see cref="DdnConnectionListStore"/>.</remarks>
public interface IConnectionListStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the list.</summary>
	/// <returns>Returns the file paths in their order, an empty list if nothing has been saved yet.</returns>
	public IReadOnlyList<string> Load();


	/// <summary>Saves the list.</summary>
	/// <param name="paths">File paths in their order.</param>
	public void Save(IReadOnlyList<string> paths);
}
