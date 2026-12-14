namespace Robbiblubber.Data.Databases;

using System.Data.Common;

using Robbiblubber.Spellbook;



/// <summary>This class represents a saved provider whose type is not registered.</summary>
/// <remarks>The provider keeps its data and saves it unchanged; name, identifier and the common settings can be changed. It cannot be
///          opened.</remarks>
internal sealed class _UnknownProvider: DbProviderBase, IDbProvider, IConnectionItem, IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Saved data.</summary>
	private readonly DdnElement _Data;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="source">Saved data.</param>
	public _UnknownProvider(DdnElement source): base(new _UnknownProviderDescriptor(source[_PROVIDER_ELEMENT].Value ?? string.Empty))
	{
		_Data = source.Clone();
		Load(source);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns an empty string.</remarks>
	protected override string _BuildConnectionString()
	{
		return string.Empty;
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown.</exception>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		throw new NotSupportedException($"The provider type \"{Descriptor.Key}\" is not available.");
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown.</exception>
	protected override ICatalog _CreateCatalog()
	{
		throw new NotSupportedException($"The provider type \"{Descriptor.Key}\" is not available.");
	}


	/// <inheritdoc/>
	public override IDbProvider Clone(bool newId = false)
	{
		DdnElement data = Ddn.Create();

		data.Merge(_Data);
		base.Save(data);

		_UnknownProvider rval = new(data);
		if(newId) { rval._Id = StringOp.Unique(); }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Writes the saved data and the current common settings.</remarks>
	public override void Save(DdnElement target)
	{
		ArgumentNullException.ThrowIfNull(target);

		target.Merge(_Data);
		base.Save(target);
	}
}
