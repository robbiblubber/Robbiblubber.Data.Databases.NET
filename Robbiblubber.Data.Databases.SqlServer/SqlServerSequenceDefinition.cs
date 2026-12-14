namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text.RegularExpressions;



/// <summary>This class describes a SQL Server sequence, for the sequence editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new sequence.
///          <see cref="GetStatements"/> creates the sequence with <c>CREATE SEQUENCE</c> or changes it with
///          <c>ALTER SEQUENCE</c>; <see cref="Restart"/> sets the next value (<c>RESTART WITH</c>). A minimum or maximum of
///          NULL is the limit of the data type (<c>NO MINVALUE</c>, <c>NO MAXVALUE</c>), a cache of NULL the default of the
///          server.</para>
///          <para>The data type cannot be changed. The sequence is renamed last with <c>sp_rename</c>.</para></remarks>
public sealed partial class SqlServerSequenceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default data type.</summary>
	public const string DEFAULT_TYPE = "bigint";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Data types of sequences that are offered; <c>decimal</c> and <c>numeric</c> are also allowed with a precision and
	///          scale 0, for example <c>decimal(18, 0)</c>.</summary>
	public static readonly IReadOnlyList<string> DataTypes = ["tinyint", "smallint", "int", "bigint", "decimal(18, 0)", "numeric(18, 0)"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	public SqlServerSequenceDefinition(string? database, string schema, string name)
	{
		Database = database;
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type, for example <c>bigint</c> or <c>decimal(10, 0)</c>.</summary>
	public string DataType
	{
		get; set;
	} = DEFAULT_TYPE;


	/// <summary>Gets or sets the start value of a new sequence, NULL for the default of the server (the minimum for ascending, the
	///          maximum for descending sequences).</summary>
	public decimal? Start
	{
		get; set;
	}


	/// <summary>Gets or sets the increment.</summary>
	public decimal Increment
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the minimum, NULL for the smallest value of the data type.</summary>
	public decimal? MinValue
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum, NULL for the largest value of the data type.</summary>
	public decimal? MaxValue
	{
		get; set;
	}


	/// <summary>Gets or sets how many values are allocated in advance: NULL for the default of the server, 0 for
	///          <c>NO CACHE</c>.</summary>
	public int? Cache
	{
		get; set;
	}


	/// <summary>Gets or sets if the sequence starts again at the other end when it reaches its limit.</summary>
	public bool Cycle
	{
		get; set;
	}


	/// <summary>Gets or sets the value the sequence restarts with, NULL to keep its current value.</summary>
	public decimal? Restart
	{
		get; set;
	}


	/// <summary>Gets the last value the sequence has returned (<c>current_value</c>), NULL for a new sequence.</summary>
	public decimal? CurrentValue
	{
		get; private set;
	}


	/// <summary>Gets if the sequence has reached its limit and does not cycle.</summary>
	public bool IsExhausted
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a sequence from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such sequence.</returns>
	/// <remarks>The numbers are read as text, so they are exact with every driver.</remarks>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerSequenceDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync(database, "SELECT CAST(s.start_value AS nvarchar(50)), CAST(s.increment AS nvarchar(50)), CAST(s.minimum_value AS nvarchar(50)), " +
														"CAST(s.maximum_value AS nvarchar(50)), s.is_cycling, s.is_cached, s.cache_size, CAST(s.current_value AS nvarchar(50)), " +
														"TYPE_NAME(s.system_type_id), s.precision, s.is_exhausted FROM sys.sequences s " +
														"WHERE s.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(schema) + ") AND s.name = " + SqlServerCatalog._Literal(name),
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		string type = (SqlServerCatalog._String(row[8]) ?? DEFAULT_TYPE);
		if(type is "decimal" or "numeric") { type += "(" + (SqlServerCatalog._Long(row[9]) ?? 18).ToString(CultureInfo.InvariantCulture) + ", 0)"; }
		(decimal low, decimal high) = _GetTypeLimits(type) ?? (decimal.MinValue, decimal.MaxValue);
		decimal? min = _Parse(row[2]), max = _Parse(row[3]);

		return new SqlServerSequenceDefinition(database, schema, name)
		{
			DataType = type,
			Start = _Parse(row[0]),
			Increment = (_Parse(row[1]) ?? 1),
			MinValue = ((min == low) ? null : min),
			MaxValue = ((max == high) ? null : max),
			Cycle = SqlServerCatalog._Bool(row[4]),
			Cache = ((!SqlServerCatalog._Bool(row[5])) ? 0 : ((int?) SqlServerCatalog._Long(row[6]))),
			CurrentValue = _Parse(row[7]),
			IsExhausted = SqlServerCatalog._Bool(row[10])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Precision of decimal types: <c>decimal(p, 0)</c> or <c>numeric(p)</c>.</summary>
	[GeneratedRegex(@"^\s*(decimal|numeric)\s*(\(\s*(?<p>\d+)\s*(,\s*0\s*)?\))?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex _DecimalType();


	/// <summary>Reads a number from its text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL or a number that does not fit.</returns>
	private static decimal? _Parse(object? value)
	{
		return (decimal.TryParse(SqlServerCatalog._String(value), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal rval) ? rval : null);
	}


	/// <summary>Gets the limits of a data type.</summary>
	/// <param name="type">Data type.</param>
	/// <returns>Returns the smallest and the largest value, NULL if the data type cannot hold a sequence.</returns>
	/// <remarks>Decimal types with more than 28 digits are limited to the range of <see cref="decimal"/>.</remarks>
	internal static (decimal Min, decimal Max)? _GetTypeLimits(string type)
	{
		switch(type.Trim().ToLowerInvariant())
		{
			case "tinyint": return (0, byte.MaxValue);
			case "smallint": return (short.MinValue, short.MaxValue);
			case "int": return (int.MinValue, int.MaxValue);
			case "bigint": return (long.MinValue, long.MaxValue);
		}
		Match m = _DecimalType().Match(type);
		if(!m.Success) { return null; }

		int p = (m.Groups["p"].Success ? int.Parse(m.Groups["p"].Value, CultureInfo.InvariantCulture) : 18);
		if((p < 1) || (p > 38)) { return null; }
		if(p > 28) { return (decimal.MinValue, decimal.MaxValue); }

		decimal max = 1;
		for(int i = 0; i < p; i++) { max *= 10; }
		return (-(max - 1), (max - 1));
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return SqlServerDefinitions._Error("sequence", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerSequenceDefinition Clone()
	{
		return (SqlServerSequenceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerSequenceDefinition? original)
	{
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The sequence needs a name of at most 128 characters."); }
		if(_GetTypeLimits(DataType) is not (decimal, decimal) limits)
		{
			return _Error("type", "The data type must be tinyint, smallint, int, bigint, or decimal or numeric with scale 0.");
		}
		if((original is not null) && (!string.Equals(DataType.Replace(" ", string.Empty), original.DataType.Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase)))
		{
			return _Error("typechange", "The data type of a sequence cannot be changed.");
		}
		if(Increment == 0) { return _Error("increment", "The increment cannot be 0."); }
		if(decimal.Truncate(Increment) != Increment) { return _Error("whole", "The values of a sequence are whole numbers."); }
		if((Cache is int cache) && (cache < 0)) { return _Error("cache", "The cache is 0 (none) or more."); }

		decimal min = (MinValue ?? limits.Min), max = (MaxValue ?? limits.Max);
		if((min < limits.Min) || (max > limits.Max)) { return _Error("range", "The minimum and maximum must fit into the data type."); }
		if(min >= max) { return _Error("minmax", "The minimum must be less than the maximum."); }
		if((Start is decimal start) && ((start < min) || (start > max))) { return _Error("start", "The start value must be between the minimum and the maximum."); }
		if((Restart is decimal restart) && ((restart < min) || (restart > max))) { return _Error("restart", "The restart value must be between the minimum and the maximum."); }
		foreach(decimal? i in new[] { MinValue, MaxValue, Start, Restart })
		{
			if((i is decimal d) && (decimal.Truncate(d) != d)) { return _Error("whole", "The values of a sequence are whole numbers."); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the sequence or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	/// <remarks>The sequence is renamed last, so a failing change leaves its name as it was.</remarks>
	public IReadOnlyList<string> GetStatements(SqlServerSequenceDefinition? original)
	{
		List<string> rval = [], options = [];

		if(original is null)
		{
			options.Add("AS " + DataType.Trim());
			if(Start is decimal start) { options.Add("START WITH " + SqlServerDefinitions._Number(start)); }
			if(Increment != 1) { options.Add("INCREMENT BY " + SqlServerDefinitions._Number(Increment)); }
			if(MinValue is decimal min) { options.Add("MINVALUE " + SqlServerDefinitions._Number(min)); }
			if(MaxValue is decimal max) { options.Add("MAXVALUE " + SqlServerDefinitions._Number(max)); }
			if(Cycle) { options.Add("CYCLE"); }
			if(Cache is int cache) { options.Add((cache == 0) ? "NO CACHE" : ("CACHE " + SqlServerDefinitions._Number(cache))); }
			rval.Add("CREATE SEQUENCE " + QualifiedName + string.Concat(options.Select(m => "\n    " + m)));
			return SqlServerDefinitions._InDatabase(Database, rval);
		}

		if(Restart is decimal restart) { options.Add("RESTART WITH " + SqlServerDefinitions._Number(restart)); }
		if(Increment != original.Increment) { options.Add("INCREMENT BY " + SqlServerDefinitions._Number(Increment)); }
		if(MinValue != original.MinValue) { options.Add((MinValue is decimal minimum) ? ("MINVALUE " + SqlServerDefinitions._Number(minimum)) : "NO MINVALUE"); }
		if(MaxValue != original.MaxValue) { options.Add((MaxValue is decimal maximum) ? ("MAXVALUE " + SqlServerDefinitions._Number(maximum)) : "NO MAXVALUE"); }
		if(Cycle != original.Cycle) { options.Add(Cycle ? "CYCLE" : "NO CYCLE"); }
		if(Cache != original.Cache)
		{
			options.Add(Cache switch
			{
				null => "CACHE",
				0 => "NO CACHE",
				int n => ("CACHE " + SqlServerDefinitions._Number(n))
			});
		}
		if(options.Count > 0) { rval.Add("ALTER SEQUENCE " + original.QualifiedName + string.Concat(options.Select(m => "\n    " + m))); }
		if(Name != original.Name)
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(original.QualifiedName) + ", " + SqlServerCatalog._Literal(Name) + ", N'OBJECT'");
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
