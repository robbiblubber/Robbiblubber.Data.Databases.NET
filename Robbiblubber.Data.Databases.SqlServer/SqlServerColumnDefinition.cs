namespace Robbiblubber.Data.Databases.SqlServer;

using System.Text;



/// <summary>This class describes a column of a <see cref="SqlServerTableDefinition"/>.</summary>
/// <remarks><para>Columns that have been read from the database remember their column ID, so the table editor tells renamed
///          columns from new ones.</para>
///          <para>The period columns of system-versioned tables and the internal columns of graph tables are maintained by SQL
///          Server: they are <see cref="IsFixed"/> and cannot be changed.</para></remarks>
public sealed class SqlServerColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="dataType">Data type as it is written in SQL, for example <c>decimal(10, 2)</c>; empty for a computed
	///                        column.</param>
	public SqlServerColumnDefinition(string name, string dataType)
	{
		Name = name;
		DataType = dataType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the default constraint in the database, NULL for none.</summary>
	internal string? _DefaultName
	{
		get; set;
	}


	/// <summary>Gets or sets if the name of the default constraint was given by a user, not by SQL Server.</summary>
	internal bool _IsDefaultNamed
	{
		get; set;
	}


	/// <summary>Gets or sets the line of the column in <c>CREATE TABLE</c> as it is in the database, for fixed columns.</summary>
	internal string? _Line
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column ID in the database, 0 for a new column.</summary>
	public int ColumnId
	{
		get; internal set;
	}


	/// <summary>Gets if the column has been read from the database.</summary>
	public bool IsExisting
	{
		get { return (ColumnId > 0); }
	}


	/// <summary>Gets if SQL Server maintains the column: a period column of a system-versioned table or an internal column of a
	///          graph table.</summary>
	public bool IsFixed
	{
		get; internal set;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type as it is written in SQL; empty for a computed column.</summary>
	public string DataType
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is NOT NULL.</summary>
	public bool IsNotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the default expression, without the parentheses SQL Server puts around it; NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets seed and increment of an identity column, for example <c>1, 1</c>; NULL for no identity column.</summary>
	public string? Identity
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a computed column, without the parentheses SQL Server puts around it; NULL for a
	///          stored column.</summary>
	public string? Computed
	{
		get; set;
	}


	/// <summary>Gets or sets if the values of the computed column are stored (<c>PERSISTED</c>).</summary>
	public bool IsPersisted
	{
		get; set;
	}


	/// <summary>Gets or sets the collation, NULL for the collation of the database.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is <c>SPARSE</c>: NULL values take no space.</summary>
	public bool IsSparse
	{
		get; set;
	}


	/// <summary>Gets or sets the comment (the extended property <c>MS_Description</c>), NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads seed and increment of an identity.</summary>
	/// <param name="identity">Identity, for example <c>1, 1</c> or <c>100</c> (increment 1).</param>
	/// <returns>Returns seed and increment as they are written in SQL, NULL if the text is no identity.</returns>
	internal static (string Seed, string Increment)? _ParseIdentity(string? identity)
	{
		if(string.IsNullOrWhiteSpace(identity)) { return null; }
		string[] parts = identity.Split(',', StringSplitOptions.TrimEntries);
		if((parts.Length > 2) || parts.Any(m => !decimal.TryParse(m, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out _)))
		{
			return null;
		}
		return (parts[0], ((parts.Length == 2) ? parts[1] : "1"));
	}


	/// <summary>Normalizes a data type for comparisons: lower case, without white space.</summary>
	/// <param name="type">Data type.</param>
	/// <returns>Returns the normalized type.</returns>
	internal static string _NormalizeType(string? type)
	{
		return string.Concat((type ?? string.Empty).Where(m => !char.IsWhiteSpace(m))).ToLowerInvariant();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the column with collation, sparse and nullability, as it is written after the name in
	///          <c>ALTER COLUMN</c>.</summary>
	/// <returns>Returns the SQL, for example <c>nvarchar(50) COLLATE Latin1_General_CI_AS NOT NULL</c>.</returns>
	internal string _GetTypeSql()
	{
		StringBuilder rval = new(DataType.Trim());
		if(!string.IsNullOrWhiteSpace(Collation)) { rval.Append(" COLLATE ").Append(Collation.Trim()); }
		if(IsSparse) { rval.Append(" SPARSE"); }
		rval.Append(IsNotNull ? " NOT NULL" : " NULL");
		return rval.ToString();
	}


	/// <summary>Gets the clause of the default, as it is written in a column definition.</summary>
	/// <returns>Returns the clause, for example <c>CONSTRAINT DF_a DEFAULT 0</c>; NULL if the column has no default.</returns>
	internal string? _GetDefaultSql()
	{
		if(string.IsNullOrWhiteSpace(Default)) { return null; }
		return ((_IsDefaultNamed && (_DefaultName is not null)) ? ("CONSTRAINT " + SqlServerCatalog._Quote(_DefaultName) + " ") : string.Empty) + "DEFAULT " + Default.Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy; it refers to the same column in the database.</returns>
	public SqlServerColumnDefinition Clone()
	{
		return (SqlServerColumnDefinition) MemberwiseClone();
	}


	/// <summary>Gets the column as it is written in <c>CREATE TABLE</c> and <c>ALTER TABLE … ADD</c>.</summary>
	/// <returns>Returns the SQL, for example <c>id int IDENTITY(1, 1) NOT NULL</c>, <c>name nvarchar(50) NOT NULL DEFAULT N'x'</c> or <c>total AS a * b PERSISTED</c>.</returns>
	public string ToSql()
	{
		if(IsFixed && (_Line is not null)) { return _Line; }

		StringBuilder rval = new(SqlServerCatalog._Quote(Name.Trim()));
		if(!string.IsNullOrWhiteSpace(Computed))
		{
			rval.Append(" AS ").Append(Computed.Trim());
			if(IsPersisted) { rval.Append(" PERSISTED").Append(IsNotNull ? " NOT NULL" : string.Empty); }
			return rval.ToString();
		}

		rval.Append(' ').Append(DataType.Trim());
		if(!string.IsNullOrWhiteSpace(Collation)) { rval.Append(" COLLATE ").Append(Collation.Trim()); }
		if(IsSparse) { rval.Append(" SPARSE"); }
		if(_ParseIdentity(Identity) is (string seed, string increment)) { rval.Append(" IDENTITY(").Append(seed).Append(", ").Append(increment).Append(')'); }
		rval.Append(IsNotNull ? " NOT NULL" : " NULL");
		if(_GetDefaultSql() is string def) { rval.Append(' ').Append(def); }
		return rval.ToString();
	}
}
