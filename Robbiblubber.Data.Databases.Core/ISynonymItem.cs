namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are synonyms: alternative names of other objects, for example the synonyms
///          and public synonyms of Oracle.</summary>
/// <remarks>Synonyms have the kind <see cref="CatalogKind.Synonym"/>. The auto completion uses <see cref="TargetKind"/> to offer
///          a synonym where its target fits, for example a synonym of a package where procedures are expected
///          (<see cref="SqlCatalogCache.IsKindOrSynonym"/>), and <see cref="GetTargetAsync"/> to read the members of the
///          target (<see cref="SqlCatalogCache.ResolveAsync"/>).</remarks>
public interface ISynonymItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the target, for example <see cref="CatalogKind.Table"/>.</summary>
	/// <remarks>The kind is NULL if it is not known, for example for synonyms of objects behind a database link, or if the
	///          target cannot be accessed.</remarks>
	public CatalogKind? TargetKind { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the target.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the catalog item of the target, NULL if it has not been found.</returns>
	public ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default);
}
