namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are reference items: they stand for another object of the catalog that uses an
///          object or is used by it, for example a view that selects from a table.</summary>
/// <remarks><para>References have the kind <see cref="CatalogKind.Reference"/>, so commands and plug-ins of the target kind do not
///          apply to them. Objects show them in folders such as <i>Referenced by</i> and <i>Uses</i>; clients show the icon of
///          <see cref="TargetKind"/> and go to the target when a reference is activated (<see cref="GetTargetAsync"/>).</para>
///          <para>The name of a reference is the name of the target; its definition is the definition of the target.</para></remarks>
public interface IReferenceItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the target, for example <see cref="CatalogKind.View"/>.</summary>
	public CatalogKind TargetKind { get; }


	/// <summary>Gets the qualified name of the target.</summary>
	public string TargetQualifiedName { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the target.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the catalog item of the target, NULL if it has not been found.</returns>
	public ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default);
}
