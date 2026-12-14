namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a provider type that is not registered.</summary>
internal sealed class _UnknownProviderDescriptor: DbProviderDescriptor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Provider key.</param>
	public _UnknownProviderDescriptor(string key): base(key, key)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Type ProviderType
	{
		get { return typeof(_UnknownProvider); }
	}


	/// <inheritdoc/>
	public override ISqlLanguage Language
	{
		get { return AnsiLanguage.Instance; }
	}


	/// <inheritdoc/>
	/// <remarks>Always FALSE.</remarks>
	public override bool IsAvailable
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown.</exception>
	public override IDbProvider Create()
	{
		throw new NotSupportedException($"The provider type \"{Key}\" is not available.");
	}
}
