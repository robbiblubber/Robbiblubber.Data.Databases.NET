namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes a sequence of a MariaDB server, for the sequence editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new sequence.
///          <see cref="GetStatements"/> renames a sequence with <c>RENAME TABLE</c>, changes it with <c>ALTER SEQUENCE</c> and
///          changes its comment with <c>ALTER TABLE</c>, since MariaDB keeps sequences as tables.</para>
///          <para><see cref="Restart"/> sets the next value; <see cref="Start"/> is only the value that <c>RESTART</c> without a
///          value goes back to.</para></remarks>
public sealed class MySqlBaseSequenceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Largest maximum value of a sequence.</summary>
	public const long MAX_VALUE = 9223372036854775806L;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of a MariaDB connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseSequenceDefinition(MySqlBaseCatalog catalog, string database, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a sequence from the database.</summary>
	/// <param name="catalog">Catalog of a MariaDB connection.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such sequence.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseSequenceDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);
		if(!c.Features.SupportsSequences) { return null; }

		object?[]? head = (await c._QueryAsync("SELECT TABLE_COMMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @n AND TABLE_TYPE = 'SEQUENCE'",
											   cancellationToken, ("d", database), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(head is null) { return null; }

		object?[] row = (await c._QueryAsync("SELECT next_not_cached_value, minimum_value, maximum_value, start_value, increment, cache_size, cycle_option FROM " +
											 c._Qualify(database, name), cancellationToken).ConfigureAwait(false))[0];
		return new MySqlBaseSequenceDefinition(c, database, name)
		{
			NextValue = MySqlBaseCatalog._Long(row[0]),
			MinValue = (MySqlBaseCatalog._Long(row[1]) ?? 1),
			MaxValue = (MySqlBaseCatalog._Long(row[2]) ?? MAX_VALUE),
			Start = (MySqlBaseCatalog._Long(row[3]) ?? 1),
			Increment = (MySqlBaseCatalog._Long(row[4]) ?? 1),
			Cache = (MySqlBaseCatalog._Long(row[5]) ?? 1000),
			IsCycle = MySqlBaseCatalog._Bool(row[6]),
			Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(head[0]))
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:sequence.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("mysqlbase:sequence.error." + key).LookUp(text);
	}


	/// <summary>Gets a number as it is written in SQL.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the text.</returns>
	private static string _Number(long value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the start value.</summary>
	public long Start
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the increment; negative for descending sequences.</summary>
	public long Increment
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the minimum value.</summary>
	public long MinValue
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the maximum value.</summary>
	public long MaxValue
	{
		get; set;
	} = MAX_VALUE;


	/// <summary>Gets or sets how many values the server reserves in memory; 0 or 1 for none.</summary>
	public long Cache
	{
		get; set;
	} = 1000;


	/// <summary>Gets or sets if the sequence starts again at the other end when it has reached its end.</summary>
	public bool IsCycle
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the first value that the server has not reserved yet; NULL for new sequences.</summary>
	public long? NextValue
	{
		get; private set;
	}


	/// <summary>Gets or sets the next value of an existing sequence; NULL to keep it.</summary>
	public long? Restart
	{
		get; set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _Catalog._Qualify(Database, Name.Trim()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseSequenceDefinition Clone()
	{
		return (MySqlBaseSequenceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseSequenceDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The sequence needs a name."); }
		if(Increment == 0) { return _Error("increment", "The increment cannot be 0."); }
		if(MinValue >= MaxValue) { return _Error("range", "The minimum value has to be less than the maximum value."); }
		if(MaxValue > MAX_VALUE) { return _Error("max", "The maximum value can be 9223372036854775806 at most."); }
		if((Start < MinValue) || (Start > MaxValue)) { return _Error("start", "The start value has to be between the minimum and the maximum value."); }
		if((Restart is long r) && ((r < MinValue) || (r > MaxValue))) { return _Error("restart", "The next value has to be between the minimum and the maximum value."); }
		if(Cache < 0) { return _Error("cache", "The cache cannot be negative."); }
		return null;
	}


	/// <summary>Gets the statements that create the sequence or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseSequenceDefinition? original)
	{
		if(original is null)
		{
			return ["CREATE SEQUENCE " + QualifiedName + "\n    START WITH " + _Number(Start) + "\n    INCREMENT BY " + _Number(Increment) + "\n    MINVALUE " + _Number(MinValue) +
					"\n    MAXVALUE " + _Number(MaxValue) + "\n    CACHE " + _Number(Cache) + "\n    " + (IsCycle ? "CYCLE" : "NOCYCLE") +
					((Comment is null) ? string.Empty : ("\n    COMMENT=" + MySqlBaseCatalog._Literal(Comment)))];
		}

		List<string> rval = [];
		if(Name.Trim() != original.Name) { rval.Add("RENAME TABLE " + original.QualifiedName + " TO " + QualifiedName); }

		List<string> parts = [];
		if(Increment != original.Increment) { parts.Add("INCREMENT BY " + _Number(Increment)); }
		if(MinValue != original.MinValue) { parts.Add("MINVALUE " + _Number(MinValue)); }
		if(MaxValue != original.MaxValue) { parts.Add("MAXVALUE " + _Number(MaxValue)); }
		if(Start != original.Start) { parts.Add("START WITH " + _Number(Start)); }
		if(Cache != original.Cache) { parts.Add("CACHE " + _Number(Cache)); }
		if(IsCycle != original.IsCycle) { parts.Add(IsCycle ? "CYCLE" : "NOCYCLE"); }
		if(Restart is long restart) { parts.Add("RESTART WITH " + _Number(restart)); }
		if(parts.Count > 0) { rval.Add("ALTER SEQUENCE " + QualifiedName + " " + string.Join(" ", parts)); }

		if(Comment != original.Comment) { rval.Add("ALTER TABLE " + QualifiedName + " COMMENT=" + MySqlBaseCatalog._Literal(Comment ?? string.Empty)); }
		return rval;
	}
}
