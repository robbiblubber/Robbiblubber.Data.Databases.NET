namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a data file or temp file of a tablespace.</summary>
public sealed class OracleDataFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="fileName">File name on the server, NULL for a file that Oracle names (Oracle Managed Files,
	///                        <c>DB_CREATE_FILE_DEST</c>).</param>
	/// <param name="size">Size in bytes, NULL for the default of Oracle Managed Files.</param>
	public OracleDataFile(string? fileName, long? size)
	{
		FileName = fileName;
		Size = size;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the file name on the server, NULL for a file that Oracle names; it can only be set for a new file.</summary>
	public string? FileName
	{
		get; set;
	}


	/// <summary>Gets or sets the size in bytes, NULL for the default of Oracle Managed Files.</summary>
	public long? Size
	{
		get; set;
	}


	/// <summary>Gets or sets if the file grows when it is full (<c>AUTOEXTEND ON</c>).</summary>
	public bool AutoExtend
	{
		get; set;
	}


	/// <summary>Gets or sets by how many bytes the file grows, NULL for the default (one block).</summary>
	public long? Next
	{
		get; set;
	}


	/// <summary>Gets or sets the largest size in bytes, NULL for <c>UNLIMITED</c>.</summary>
	public long? MaxSize
	{
		get; set;
	}


	/// <summary>Gets if the file exists in the database.</summary>
	public bool Exists
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the clause of the growth.</summary>
	/// <returns>Returns <c>AUTOEXTEND OFF</c> or <c>AUTOEXTEND ON [NEXT …] MAXSIZE …</c>.</returns>
	internal string _AutoExtend()
	{
		if(!AutoExtend) { return "AUTOEXTEND OFF"; }
		return "AUTOEXTEND ON" + ((Next is long next) ? (" NEXT " + OracleSecurity.FormatSize(next)) : string.Empty) +
			   " MAXSIZE " + ((MaxSize is long max) ? OracleSecurity.FormatSize(max) : "UNLIMITED");
	}


	/// <summary>Gets the file as it is written in <c>CREATE TABLESPACE</c> and <c>ADD DATAFILE</c>.</summary>
	/// <returns>Returns the file specification.</returns>
	internal string _Specification()
	{
		List<string> parts = [];
		if(FileName is string name) { parts.Add(OracleCatalog._Literal(name)); }
		if(Size is long size) { parts.Add("SIZE " + OracleSecurity.FormatSize(size)); }
		parts.Add(_AutoExtend());
		return string.Join(" ", parts);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the file.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleDataFile Clone()
	{
		return (OracleDataFile) MemberwiseClone();
	}
}
