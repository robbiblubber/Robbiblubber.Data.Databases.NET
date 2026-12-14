namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class describes the result of an explorer command (<see cref="ICatalogCommand.ExecuteAsync"/>).</summary>
/// <remarks>If the catalog has changed, the explorer loads it again and selects the item given by <see cref="SelectParent"/>,
///          <see cref="SelectKind"/> and <see cref="SelectName"/>, for example a new index.</remarks>
public sealed class CatalogCommandResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="changed">Determines if the catalog has changed.</param>
	/// <param name="selectParent">Item that contains the item to select, NULL to keep the selection.</param>
	/// <param name="selectKind">Kind of the item to select.</param>
	/// <param name="selectName">Name of the item to select, NULL to keep the selection.</param>
	public CatalogCommandResult(bool changed, ICatalogItem? selectParent = null, CatalogKind selectKind = default, string? selectName = null)
	{
		Changed = changed;
		SelectParent = selectParent;
		SelectKind = selectKind;
		SelectName = selectName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result of a command that has not changed anything.</summary>
	public static CatalogCommandResult None
	{
		get;
	} = new(false);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the catalog has changed.</summary>
	public bool Changed
	{
		get;
	}


	/// <summary>Gets the item that contains the item to select, NULL to keep the selection.</summary>
	public ICatalogItem? SelectParent
	{
		get;
	}


	/// <summary>Gets the kind of the item to select.</summary>
	public CatalogKind SelectKind
	{
		get;
	}


	/// <summary>Gets the name of the item to select, NULL to keep the selection.</summary>
	public string? SelectName
	{
		get;
	}
}
