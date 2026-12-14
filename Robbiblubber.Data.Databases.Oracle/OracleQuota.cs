namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes the space a user may use in a tablespace (<c>QUOTA … ON …</c>).</summary>
public sealed class OracleQuota
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="tablespace">Tablespace as the data dictionary stores it.</param>
	/// <param name="bytes">Maximum number of bytes, NULL for <c>UNLIMITED</c>.</param>
	public OracleQuota(string tablespace, long? bytes)
	{
		ArgumentNullException.ThrowIfNull(tablespace);

		Tablespace = tablespace;
		Bytes = bytes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tablespace as the data dictionary stores it.</summary>
	public string Tablespace
	{
		get;
	}


	/// <summary>Gets or sets the maximum number of bytes, NULL for <c>UNLIMITED</c>.</summary>
	public long? Bytes
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the quota.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleQuota Clone()
	{
		return (OracleQuota) MemberwiseClone();
	}
}
