namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle sequence, for the sequence editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new sequence.
///          <see cref="GetStatements"/> changes an existing sequence with <c>ALTER SEQUENCE</c>; <see cref="Restart"/> sets the
///          next value (<c>RESTART START WITH</c>). A minimum or maximum of NULL is the default of Oracle
///          (<c>NOMINVALUE</c>, <c>NOMAXVALUE</c>).</para>
///          <para>Only sequences of the session user can be renamed (<c>RENAME</c>). Sequences of identity columns are
///          read-only (<see cref="ReadOnlyReason"/>); they are changed with the column.</para></remarks>
public sealed class OracleSequenceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default cache of Oracle.</summary>
	public const int DEFAULT_CACHE = 20;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Largest maximum of ascending sequences (<c>NOMAXVALUE</c>).</summary>
	private const decimal _MAX = 9999999999999999999999999999M;

	/// <summary>Smallest minimum of descending sequences (<c>NOMINVALUE</c>).</summary>
	private const decimal _MIN = -999999999999999999999999999M;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleSequenceDefinition(string owner, string name)
	{
		Owner = owner;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the increment.</summary>
	public decimal Increment
	{
		get; set;
	} = 1;


	/// <summary>Gets or sets the minimum, NULL for the default (1 for ascending, the smallest value for descending sequences).</summary>
	public decimal? MinValue
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum, NULL for the default (the largest value for ascending, -1 for descending sequences).</summary>
	public decimal? MaxValue
	{
		get; set;
	}


	/// <summary>Gets or sets the start value of a new sequence, NULL for the default (the minimum for ascending, the maximum for
	///          descending sequences).</summary>
	public decimal? Start
	{
		get; set;
	}


	/// <summary>Gets or sets how many values are allocated in advance; 0 for <c>NOCACHE</c>.</summary>
	public int Cache
	{
		get; set;
	} = DEFAULT_CACHE;


	/// <summary>Gets or sets if the sequence starts again at the other end when it reaches its limit.</summary>
	public bool Cycle
	{
		get; set;
	}


	/// <summary>Gets or sets if the values are generated in the order of the requests (<c>ORDER</c>, for Real Application
	///          Clusters).</summary>
	public bool Order
	{
		get; set;
	}


	/// <summary>Gets or sets the value the sequence restarts with, NULL to keep its current value.</summary>
	public decimal? Restart
	{
		get; set;
	}


	/// <summary>Gets the last number that Oracle has written to disk (<c>LAST_NUMBER</c>): the next value without cache, NULL for a
	///          new sequence.</summary>
	public decimal? LastNumber
	{
		get; private set;
	}


	/// <summary>Gets if the sequence can be renamed: it belongs to the session user.</summary>
	public bool CanRename
	{
		get; private set;
	} = true;


	/// <summary>Gets why the sequence cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a sequence from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such sequence.</returns>
	/// <remarks>The numbers are read as text, so that they are exact also with drivers that read <c>NUMBER</c> as floating-point
	///          number, such as the Oracle ODBC driver.</remarks>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleSequenceDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? row = (await OracleCatalog._ReadAsync(m, "SELECT TO_CHAR(s.min_value), TO_CHAR(s.max_value), TO_CHAR(s.increment_by), s.cycle_flag, s.order_flag, s.cache_size, TO_CHAR(s.last_number), " +
																"(SELECT MAX(i.owner || '.' || i.table_name || '.' || i.column_name) FROM all_tab_identity_cols i " +
																"WHERE i.sequence_name = s.sequence_name AND i.owner = s.sequence_owner), SYS_CONTEXT('USERENV', 'SESSION_USER') " +
																"FROM all_sequences s WHERE s.sequence_owner = :o AND s.sequence_name = :n", n, ("o", owner), ("n", name)).ConfigureAwait(false))
							.FirstOrDefault();
			if(row is null) { return null; }

			decimal increment = (_OracleDefinitions._Decimal(row[2]) ?? 1), min = (_OracleDefinitions._Decimal(row[0]) ?? 1), max = (_OracleDefinitions._Decimal(row[1]) ?? _MAX);
			OracleSequenceDefinition rval = new(owner, name)
			{
				Increment = increment,
				MinValue = (((increment > 0) && (min == 1)) || ((increment < 0) && (min == _MIN)) ? null : min),
				MaxValue = (((increment > 0) && (max == _MAX)) || ((increment < 0) && (max == -1)) ? null : max),
				Cycle = (OracleCatalog._String(row[3]) == "Y"),
				Order = (OracleCatalog._String(row[4]) == "Y"),
				Cache = (int) (OracleCatalog._Long(row[5]) ?? 0),
				LastNumber = _OracleDefinitions._Decimal(row[6]),
				CanRename = (OracleCatalog._String(row[8]) == owner)
			};
			if(OracleCatalog._String(row[7]) is string column)
			{
				rval.ReadOnlyReason = "oracle:sequence.readonly.identity".LookUp("The sequence belongs to the identity column $name; change it with the column.", ("name", column));
			}
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return _OracleDefinitions._Error("sequence", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the limits that apply: the minimum and maximum, or the defaults for the direction.</summary>
	/// <returns>Returns the smallest and the largest value.</returns>
	private (decimal Min, decimal Max) _GetLimits()
	{
		return ((MinValue ?? ((Increment > 0) ? 1 : _MIN)), (MaxValue ?? ((Increment > 0) ? _MAX : -1)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleSequenceDefinition Clone()
	{
		return (OracleSequenceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleSequenceDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _Error("name", "The sequence needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name) && (!original.CanRename)) { return _Error("rename", "Only sequences of your own schema can be renamed."); }
		if(Increment == 0) { return _Error("increment", "The increment cannot be 0."); }
		if((Cache == 1) || (Cache < 0)) { return _Error("cache", "The cache is 0 (none) or at least 2."); }

		(decimal min, decimal max) = _GetLimits();
		if((min < _MIN) || (max > _MAX)) { return _Error("range", "The minimum and maximum have at most 28 digits."); }
		if(min >= max) { return _Error("minmax", "The minimum must be less than the maximum."); }
		if((Start is decimal start) && ((start < min) || (start > max))) { return _Error("start", "The start value must be between the minimum and the maximum."); }
		if((Restart is decimal restart) && ((restart < min) || (restart > max))) { return _Error("restart", "The restart value must be between the minimum and the maximum."); }
		if(Cycle && (Increment > 0) && (MaxValue is null)) { return _Error("cyclemax", "An ascending sequence that cycles needs a maximum."); }
		if(Cycle && (Increment < 0) && (MinValue is null)) { return _Error("cyclemin", "A descending sequence that cycles needs a minimum."); }
		if(Cycle && (Cache > 0) && ((max - min) / Math.Abs(Increment) < Cache)) { return _Error("cyclecache", "A cycling sequence needs more values in one cycle than the cache holds."); }
		return null;
	}


	/// <summary>Gets the statements that create the sequence or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new sequence.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>The sequence is renamed last, so a failing change leaves it as it was.</remarks>
	public IReadOnlyList<string> GetStatements(OracleSequenceDefinition? original)
	{
		List<string> rval = [], options = [];

		if(original is null)
		{
			if(Increment != 1) { options.Add("INCREMENT BY " + _OracleDefinitions._Number(Increment)); }
			if(MinValue is decimal min) { options.Add("MINVALUE " + _OracleDefinitions._Number(min)); }
			if(MaxValue is decimal max) { options.Add("MAXVALUE " + _OracleDefinitions._Number(max)); }
			if(Start is decimal start) { options.Add("START WITH " + _OracleDefinitions._Number(start)); }
			if(Cache != DEFAULT_CACHE) { options.Add((Cache == 0) ? "NOCACHE" : ("CACHE " + _OracleDefinitions._Number(Cache))); }
			if(Cycle) { options.Add("CYCLE"); }
			if(Order) { options.Add("ORDER"); }
			rval.Add("CREATE SEQUENCE " + QualifiedName + string.Concat(options.Select(m => "\n    " + m)));
			return rval;
		}

		if(Increment != original.Increment) { options.Add("INCREMENT BY " + _OracleDefinitions._Number(Increment)); }
		if((MinValue != original.MinValue) || ((MinValue is null) && (Increment != original.Increment)))
		{
			options.Add((MinValue is decimal minimum) ? ("MINVALUE " + _OracleDefinitions._Number(minimum)) : "NOMINVALUE");
		}
		if((MaxValue != original.MaxValue) || ((MaxValue is null) && (Increment != original.Increment)))
		{
			options.Add((MaxValue is decimal maximum) ? ("MAXVALUE " + _OracleDefinitions._Number(maximum)) : "NOMAXVALUE");
		}
		if(Restart is decimal restart) { options.Add("RESTART START WITH " + _OracleDefinitions._Number(restart)); }
		if(Cache != original.Cache) { options.Add((Cache == 0) ? "NOCACHE" : ("CACHE " + _OracleDefinitions._Number(Cache))); }
		if(Cycle != original.Cycle) { options.Add(Cycle ? "CYCLE" : "NOCYCLE"); }
		if(Order != original.Order) { options.Add(Order ? "ORDER" : "NOORDER"); }
		if(options.Count > 0) { rval.Add("ALTER SEQUENCE " + original.QualifiedName + string.Concat(options.Select(m => "\n    " + m))); }
		if(Name != original.Name) { rval.Add("RENAME " + _OracleDefinitions._Quote(original.Name) + " TO " + _OracleDefinitions._Quote(Name)); }
		return rval;
	}
}
