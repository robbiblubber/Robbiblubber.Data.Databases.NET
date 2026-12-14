namespace Robbiblubber.Data.Databases.H2;

using System.Globalization;
using System.Text;



/// <summary>This class describes an H2 sequence, for the sequence editor.</summary>
/// <remarks>H2 cannot rename a sequence or change its data type; both are set when the sequence is created. The next value is
///          changed with <see cref="Restart"/>.</remarks>
public sealed class H2SequenceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default data type.</summary>
	public const string BIGINT = "BIGINT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2SequenceDefinition(string schema, string name)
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


	/// <summary>Gets or sets the data type, for example <c>BIGINT</c> or <c>INTEGER</c>.</summary>
	public string DataType
	{
		get; set;
	} = BIGINT;


	/// <summary>Gets or sets the start value, NULL for the default.</summary>
	public long? Start
	{
		get; set;
	}


	/// <summary>Gets or sets the increment.</summary>
	public long Increment
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the minimum value, NULL for the default.</summary>
	public long? MinValue
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum value, NULL for the default.</summary>
	public long? MaxValue
	{
		get; set;
	}


	/// <summary>Gets or sets if the sequence starts again at the minimum (or maximum) when it reaches the other end.</summary>
	public bool Cycle
	{
		get; set;
	}


	/// <summary>Gets or sets the number of values that are reserved in advance, NULL for the default.</summary>
	public long? Cache
	{
		get; set;
	}


	/// <summary>Gets or sets the value the sequence restarts with, NULL to leave it.</summary>
	public long? Restart
	{
		get; set;
	}


	/// <summary>Gets the next value of an existing sequence, NULL for a new one.</summary>
	public long? NextValue
	{
		get; private set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return _H2Sql._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a sequence.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the sequence does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2SequenceDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		List<_H2Row> rows = await _H2Sql._Catalog(catalog)._QueryAsync("SELECT DATA_TYPE, START_VALUE, MINIMUM_VALUE, MAXIMUM_VALUE, INCREMENT, CYCLE_OPTION, CACHE, " +
																		"BASE_VALUE, REMARKS FROM INFORMATION_SCHEMA.SEQUENCES WHERE SEQUENCE_SCHEMA = " +
																		H2Catalog._Literal(schema) + " AND SEQUENCE_NAME = " + H2Catalog._Literal(name),
																		cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		_H2Row r = rows[0];
		return new H2SequenceDefinition(schema, name)
		{
			DataType = (r._Text("DATA_TYPE") ?? BIGINT),
			Start = r._Number("START_VALUE"),
			Increment = (r._Number("INCREMENT") ?? 1),
			MinValue = r._Number("MINIMUM_VALUE"),
			MaxValue = r._Number("MAXIMUM_VALUE"),
			Cycle = (r._Text("CYCLE_OPTION") == "YES"),
			Cache = r._Number("CACHE"),
			NextValue = r._Number("BASE_VALUE"),
			Comment = r._Text("REMARKS")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a number for SQL.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number.</returns>
	private static string _Number(long value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2SequenceDefinition Clone()
	{
		return (H2SequenceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2SequenceDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("sequence", "name", "The sequence needs a name."); }
		if(string.IsNullOrWhiteSpace(DataType)) { return _H2Sql._Error("sequence", "type", "The sequence needs a data type."); }
		if(original is not null)
		{
			if(Name.Trim() != original.Name) { return _H2Sql._Error("sequence", "rename", "H2 cannot rename a sequence."); }
			if(!string.Equals(DataType.Trim(), original.DataType, StringComparison.OrdinalIgnoreCase)) { return _H2Sql._Error("sequence", "datatype", "H2 cannot change the data type of a sequence."); }
		}
		if(Increment == 0) { return _H2Sql._Error("sequence", "increment", "The increment cannot be 0."); }
		if((MinValue is long min) && (MaxValue is long max) && (min >= max)) { return _H2Sql._Error("sequence", "range", "The minimum must be less than the maximum."); }
		foreach(long? i in new[] { Start, Restart })
		{
			if((i is long v) && (((MinValue is long a) && (v < a)) || ((MaxValue is long b) && (v > b))))
			{
				return _H2Sql._Error("sequence", "outside", "The start and restart values must be between the minimum and the maximum.");
			}
		}
		if(Cache is < 1) { return _H2Sql._Error("sequence", "cache", "The cache must be at least 1."); }
		return null;
	}


	/// <summary>Gets the statements that create the sequence or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(H2SequenceDefinition? original)
	{
		List<string> rval = [];
		StringBuilder options = new();
		if((Start is long start) && (start != original?.Start)) { options.Append(" START WITH " + _Number(start)); }
		if((original is not null) && (Restart is long restart)) { options.Append(" RESTART WITH " + _Number(restart)); }
		if(Increment != (original?.Increment ?? 1)) { options.Append(" INCREMENT BY " + _Number(Increment)); }
		if(MinValue != original?.MinValue) { options.Append((MinValue is long min) ? (" MINVALUE " + _Number(min)) : " NO MINVALUE"); }
		if(MaxValue != original?.MaxValue) { options.Append((MaxValue is long max) ? (" MAXVALUE " + _Number(max)) : " NO MAXVALUE"); }
		if(Cycle != (original?.Cycle ?? false)) { options.Append(Cycle ? " CYCLE" : " NO CYCLE"); }
		if((Cache is long cache) && (cache != original?.Cache)) { options.Append(" CACHE " + _Number(cache)); }

		if(original is null)
		{
			rval.Add("CREATE SEQUENCE " + QualifiedName + " AS " + DataType.Trim() + options);
		}
		else if(options.Length > 0)
		{
			rval.Add("ALTER SEQUENCE " + QualifiedName + options);
		}
		if(Comment != original?.Comment) { rval.Add("COMMENT ON SEQUENCE " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
		return rval;
	}
}
