namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes a PostgreSQL sequence, for the sequence editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new sequence.
///          <see cref="GetStatements"/> changes an existing sequence with ALTER SEQUENCE; <see cref="Restart"/> sets the next
///          value.</para>
///          <para>Sequences of identity columns are read-only (<see cref="ReadOnlyReason"/>); they are changed with the
///          column.</para></remarks>
public sealed class PostgreSqlSequenceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default data type.</summary>
	public const string BIGINT = "bigint";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public PostgreSqlSequenceDefinition(string schema, string name)
	{
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type: <c>smallint</c>, <c>integer</c> or <c>bigint</c>.</summary>
	public string DataType
	{
		get; set;
	} = BIGINT;


	/// <summary>Gets or sets the start value, NULL for the default (the minimum for ascending, the maximum for descending
	///          sequences).</summary>
	public long? Start
	{
		get; set;
	}


	/// <summary>Gets or sets the increment.</summary>
	public long Increment
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the minimum, NULL for the default of the data type.</summary>
	public long? MinValue
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum, NULL for the default of the data type.</summary>
	public long? MaxValue
	{
		get; set;
	}


	/// <summary>Gets or sets how many values are allocated in advance.</summary>
	public long Cache
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets if the sequence starts again at the other end when it reaches its limit.</summary>
	public bool Cycle
	{
		get; set;
	}


	/// <summary>Gets or sets the column that owns the sequence, as it is written in SQL (<c>schema.table.column</c>); NULL for
	///          none. The sequence is dropped with the column.</summary>
	public string? OwnedBy
	{
		get; set;
	}


	/// <summary>Gets or sets the value the sequence restarts with, NULL to keep its current value.</summary>
	public long? Restart
	{
		get; set;
	}


	/// <summary>Gets the last value that the sequence has returned, NULL if it has not been used yet.</summary>
	public long? LastValue
	{
		get; private set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the sequence cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a sequence from the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such sequence.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<PostgreSqlSequenceDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? row = (await PostgreSqlCatalog._ReadAsync(m, "SELECT format_type(q.seqtypid, NULL), q.seqstart, q.seqincrement, q.seqmin, q.seqmax, q.seqcache, q.seqcycle, " +
																	 "quote_ident(tn.nspname) || '.' || quote_ident(t.relname) || '.' || quote_ident(a.attname), d.deptype::text, " +
																	 "obj_description(c.oid, 'pg_class'), pg_sequence_last_value(c.oid) " +
																	 "FROM pg_class c JOIN pg_namespace s ON s.oid = c.relnamespace JOIN pg_sequence q ON q.seqrelid = c.oid " +
																	 "LEFT JOIN pg_depend d ON d.classid = 'pg_class'::regclass AND d.objid = c.oid AND d.refclassid = 'pg_class'::regclass " +
																	 "AND d.refobjsubid > 0 AND d.deptype IN ('a', 'i') " +
																	 "LEFT JOIN pg_class t ON t.oid = d.refobjid LEFT JOIN pg_namespace tn ON tn.oid = t.relnamespace " +
																	 "LEFT JOIN pg_attribute a ON a.attrelid = d.refobjid AND a.attnum = d.refobjsubid " +
																	 "WHERE s.nspname = @s AND c.relname = @n AND c.relkind = 'S'", n, ("s", schema), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return null; }

			PostgreSqlSequenceDefinition rval = new(schema, name)
			{
				DataType = (PostgreSqlCatalog._String(row[0]) ?? BIGINT),
				Start = PostgreSqlCatalog._Long(row[1]),
				Increment = PostgreSqlCatalog._Long(row[2]),
				MinValue = PostgreSqlCatalog._Long(row[3]),
				MaxValue = PostgreSqlCatalog._Long(row[4]),
				Cache = PostgreSqlCatalog._Long(row[5]),
				Cycle = PostgreSqlCatalog._Bool(row[6]),
				OwnedBy = PostgreSqlCatalog._String(row[7]),
				Comment = PostgreSqlCatalog._String(row[9]),
				LastValue = ((row[10] is null) ? null : PostgreSqlCatalog._Long(row[10]))
			};
			if(PostgreSqlCatalog._String(row[8]) == "i")
			{
				rval.ReadOnlyReason = "postgresql:sequence.readonly.identity".LookUp("The sequence belongs to the identity column $name; change it with the column.", ("name", rval.OwnedBy));
			}
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a number for SQL.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the number.</returns>
	private static string _Number(long value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:sequence.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("postgresql:sequence.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the limits of the data type.</summary>
	/// <returns>Returns the smallest and the largest value.</returns>
	private (long Min, long Max) _GetTypeLimits()
	{
		return DataType.Trim().ToLowerInvariant() switch
		{
			"smallint" => (short.MinValue, short.MaxValue),
			"integer" or "int" => (int.MinValue, int.MaxValue),
			_ => (long.MinValue, long.MaxValue)
		};
	}


	/// <summary>Gets the limits that apply: the minimum and maximum, or the defaults for the data type and the direction.</summary>
	/// <returns>Returns the smallest and the largest value.</returns>
	private (long Min, long Max) _GetLimits()
	{
		(long min, long max) = _GetTypeLimits();
		return ((MinValue ?? ((Increment > 0) ? 1 : min)), (MaxValue ?? ((Increment > 0) ? max : -1)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the data type; a minimum or maximum that is the limit of the old data type becomes the limit of the new
	///          one, as PostgreSQL does.</summary>
	/// <param name="type">Data type: <c>smallint</c>, <c>integer</c> or <c>bigint</c>.</param>
	public void ChangeDataType(string type)
	{
		ArgumentNullException.ThrowIfNull(type);

		(long oldMin, long oldMax) = _GetTypeLimits();
		DataType = type;
		(long min, long max) = _GetTypeLimits();
		if(MinValue == oldMin) { MinValue = min; }
		if(MaxValue == oldMax) { MaxValue = max; }
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlSequenceDefinition Clone()
	{
		return (PostgreSqlSequenceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlSequenceDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The sequence needs a name."); }
		if(DataType.Trim().ToLowerInvariant() is not ("smallint" or "integer" or "int" or "bigint")) { return _Error("type", "The data type is smallint, integer or bigint."); }
		if(Increment == 0) { return _Error("increment", "The increment cannot be 0."); }
		if(Cache < 1) { return _Error("cache", "The cache is at least 1."); }

		(long typeMin, long typeMax) = _GetTypeLimits();
		(long min, long max) = _GetLimits();
		if((min < typeMin) || (max > typeMax)) { return _Error("range", "The minimum and maximum must fit the data type."); }
		if(min >= max) { return _Error("minmax", "The minimum must be less than the maximum."); }
		if((Start is long start) && ((start < min) || (start > max))) { return _Error("start", "The start value must be between the minimum and the maximum."); }
		if((Restart is long restart) && ((restart < min) || (restart > max))) { return _Error("restart", "The restart value must be between the minimum and the maximum."); }

		return null;
	}


	/// <summary>Gets the statements that create the sequence or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(PostgreSqlSequenceDefinition? original)
	{
		List<string> rval = [];
		List<string> options = [];
		string type = DataType.Trim().ToLowerInvariant();

		if(original is null)
		{
			if(type != BIGINT) { options.Add("AS " + type); }
			if(Increment != 1) { options.Add("INCREMENT BY " + _Number(Increment)); }
			if(MinValue is long min) { options.Add("MINVALUE " + _Number(min)); }
			if(MaxValue is long max) { options.Add("MAXVALUE " + _Number(max)); }
			if(Start is long start) { options.Add("START WITH " + _Number(start)); }
			if(Cache != 1) { options.Add("CACHE " + _Number(Cache)); }
			if(Cycle) { options.Add("CYCLE"); }
			if(!string.IsNullOrWhiteSpace(OwnedBy)) { options.Add("OWNED BY " + OwnedBy.Trim()); }

			rval.Add("CREATE SEQUENCE " + QualifiedName + string.Concat(options.Select(m => "\n    " + m)));
			if(Comment is not null) { rval.Add("COMMENT ON SEQUENCE " + QualifiedName + " IS " + PostgreSqlCatalog._Literal(Comment)); }
			return rval;
		}

		if(Name != original.Name) { rval.Add("ALTER SEQUENCE " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name)); }

		if(type != original.DataType.Trim().ToLowerInvariant()) { options.Add("AS " + type); }
		if(Increment != original.Increment) { options.Add("INCREMENT BY " + _Number(Increment)); }
		if(MinValue != original.MinValue) { options.Add((MinValue is long minimum) ? ("MINVALUE " + _Number(minimum)) : "NO MINVALUE"); }
		if(MaxValue != original.MaxValue) { options.Add((MaxValue is long maximum) ? ("MAXVALUE " + _Number(maximum)) : "NO MAXVALUE"); }
		if((Start != original.Start) && (Start is long first)) { options.Add("START WITH " + _Number(first)); }
		if(Restart is long restart) { options.Add("RESTART WITH " + _Number(restart)); }
		if(Cache != original.Cache) { options.Add("CACHE " + _Number(Cache)); }
		if(Cycle != original.Cycle) { options.Add(Cycle ? "CYCLE" : "NO CYCLE"); }
		if((OwnedBy?.Trim() ?? string.Empty) != (original.OwnedBy?.Trim() ?? string.Empty)) { options.Add("OWNED BY " + (string.IsNullOrWhiteSpace(OwnedBy) ? "NONE" : OwnedBy.Trim())); }

		if(options.Count > 0) { rval.Add("ALTER SEQUENCE " + QualifiedName + string.Concat(options.Select(m => "\n    " + m))); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON SEQUENCE " + QualifiedName + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}
}
