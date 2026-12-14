namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a database that a recognizer (<see cref="IDbRecognizer"/>) has recognized.</summary>
public sealed class DbRecognition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Key of the provider that can handle the database.</param>
	/// <param name="confidence">Confidence from 0 to 100; values outside are clamped.</param>
	/// <param name="product">Product and version for display, for example <c>MariaDB 10.11.14</c>; NULL if not known.</param>
	/// <exception cref="ArgumentException">Thrown when the provider key is empty.</exception>
	public DbRecognition(string providerKey, int confidence, string? product = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);

		ProviderKey = providerKey;
		Confidence = Math.Clamp(confidence, 0, 100);
		Product = (string.IsNullOrWhiteSpace(product) ? null : product.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the provider that can handle the database.</summary>
	public string ProviderKey
	{
		get;
	}


	/// <summary>Gets the confidence from 0 to 100.</summary>
	/// <remarks>When several recognizers recognize a database, the one with the highest confidence wins.</remarks>
	public int Confidence
	{
		get;
	}


	/// <summary>Gets the product and version for display, NULL if not known.</summary>
	public string? Product
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return $"{ProviderKey} ({Confidence}){((Product is null) ? string.Empty : (": " + Product))}";
	}
}
