namespace Robbiblubber.Data.Databases;

using Robbiblubber.Localization;



/// <summary>This struct represents the kind of a catalog item, for example table or column.</summary>
/// <remarks><para>Kinds are identified by their key. The common kinds are provided as static fields; DBMS implementations define
///          further kinds with keys prefixed by the provider key, for example <c>postgresql.sequence</c> or
///          <c>oracle.packagebody</c>.</para>
///          <para>The display text is looked up in the current locale on each access. The symbol is
///          <c>&lt;prefix&gt;:kind.&lt;name&gt;</c>, where the prefix is <c>databases</c> for common kinds and the provider key
///          for DBMS-specific kinds, for example <c>databases:kind.table</c> or <c>postgresql:kind.sequence</c>.</para>
///          <para>A DBMS-specific kind can name a common kind as its base. Clients that do not know the specific kind, for
///          example to show an icon, fall back to the base.</para></remarks>
/// <example><code>
/// public static readonly CatalogKind Body = new("oracle.packagebody", "Package Body", CatalogKind.Package);
/// </code></example>
public readonly struct CatalogKind: IEquatable<CatalogKind>, ILocaleSymbolBearing
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Symbol prefix for common kinds.</summary>
	private const string _PREFIX = "databases";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Key.</summary>
	private readonly string? _Key;

	/// <summary>Default text.</summary>
	private readonly string? _DefaultText;

	/// <summary>Key of the base kind, NULL if the kind has no base.</summary>
	private readonly string? _BaseKey;

	/// <summary>Default text of the base kind.</summary>
	private readonly string? _BaseText;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder that groups items.</summary>
	public static readonly CatalogKind Folder = new("folder", "Folder");

	/// <summary>Server or host.</summary>
	public static readonly CatalogKind Server = new("server", "Server");

	/// <summary>Database.</summary>
	public static readonly CatalogKind Database = new("database", "Database");

	/// <summary>Schema.</summary>
	public static readonly CatalogKind Schema = new("schema", "Schema");

	/// <summary>Table.</summary>
	public static readonly CatalogKind Table = new("table", "Table");

	/// <summary>View.</summary>
	public static readonly CatalogKind View = new("view", "View");

	/// <summary>Materialized view.</summary>
	public static readonly CatalogKind MaterializedView = new("mview", "Materialized View");

	/// <summary>Column.</summary>
	public static readonly CatalogKind Column = new("column", "Column");

	/// <summary>Constraint.</summary>
	public static readonly CatalogKind Constraint = new("constraint", "Constraint");

	/// <summary>Index.</summary>
	public static readonly CatalogKind Index = new("index", "Index");

	/// <summary>Trigger.</summary>
	public static readonly CatalogKind Trigger = new("trigger", "Trigger");

	/// <summary>Sequence.</summary>
	public static readonly CatalogKind Sequence = new("sequence", "Sequence");

	/// <summary>Function.</summary>
	public static readonly CatalogKind Function = new("function", "Function");

	/// <summary>Procedure.</summary>
	public static readonly CatalogKind Procedure = new("procedure", "Procedure");

	/// <summary>Package of functions and procedures.</summary>
	public static readonly CatalogKind Package = new("package", "Package");

	/// <summary>User-defined type.</summary>
	public static readonly CatalogKind UserDefinedType = new("type", "Type");

	/// <summary>Synonym.</summary>
	public static readonly CatalogKind Synonym = new("synonym", "Synonym");

	/// <summary>User.</summary>
	public static readonly CatalogKind User = new("user", "User");

	/// <summary>Role or group.</summary>
	public static readonly CatalogKind Role = new("role", "Role");

	/// <summary>Privilege.</summary>
	public static readonly CatalogKind Privilege = new("privilege", "Privilege");

	/// <summary>Reference to another object, for example in a <i>Referenced by</i> folder (<see cref="IReferenceItem"/>).</summary>
	public static readonly CatalogKind Reference = new("reference", "Reference");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this struct.</summary>
	/// <param name="key">Key. Keys consist of lower case letters, digits, dots and hyphens; DBMS-specific keys start with the
	///                   provider key and a dot.</param>
	/// <param name="defaultText">Default text, used when the current locale has no text; NULL uses the key.</param>
	/// <param name="baseKind">Common kind the kind is based on, the default value for no base.</param>
	/// <exception cref="ArgumentException">Thrown when the key is NULL or empty, or when the base kind is DBMS-specific or equal to
	///                                      the kind.</exception>
	public CatalogKind(string key, string? defaultText = null, CatalogKind baseKind = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(key);

		if(baseKind.Key.Length > 0)
		{
			if(baseKind.IsSpecific) { throw new ArgumentException("The base kind must be a common kind.", nameof(baseKind)); }
			if(string.Equals(baseKind.Key, key, StringComparison.Ordinal)) { throw new ArgumentException("A kind cannot be its own base.", nameof(baseKind)); }

			_BaseKey = baseKind.Key;
			_BaseText = baseKind._DefaultText;
		}

		_Key = key;
		_DefaultText = defaultText;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Compares two kinds.</summary>
	/// <param name="a">Kind.</param>
	/// <param name="b">Kind.</param>
	/// <returns>Returns TRUE if the kinds are equal, otherwise returns FALSE.</returns>
	public static bool operator ==(CatalogKind a, CatalogKind b)
	{
		return a.Equals(b);
	}


	/// <summary>Compares two kinds.</summary>
	/// <param name="a">Kind.</param>
	/// <param name="b">Kind.</param>
	/// <returns>Returns TRUE if the kinds are not equal, otherwise returns FALSE.</returns>
	public static bool operator !=(CatalogKind a, CatalogKind b)
	{
		return (!a.Equals(b));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key.</summary>
	/// <remarks>Returns an empty string for the default value of this struct.</remarks>
	public string Key
	{
		get { return (_Key ?? string.Empty); }
	}


	/// <summary>Gets if the kind is DBMS-specific.</summary>
	public bool IsSpecific
	{
		get { return Key.Contains('.'); }
	}


	/// <summary>Gets the common kind the kind is based on, NULL if the kind has no base.</summary>
	public CatalogKind? Base
	{
		get { return ((_BaseKey is null) ? null : new CatalogKind(_BaseKey, _BaseText)); }
	}


	/// <summary>Gets the display text in the current locale.</summary>
	public string Text
	{
		get { return LocaleSymbol.LookUp(_DefaultText ?? Key); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] ValueType                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return ((obj is CatalogKind kind) && Equals(kind));
	}


	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return StringComparer.Ordinal.GetHashCode(Key);
	}


	/// <inheritdoc/>
	public override string ToString()
	{
		return Key;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEquatable<CatalogKind>                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool Equals(CatalogKind other)
	{
		return string.Equals(Key, other.Key, StringComparison.Ordinal);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ILocaleSymbolBearing                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string LocaleSymbol
	{
		get
		{
			int n = Key.IndexOf('.');

			if(n < 0) { return _PREFIX + ":kind." + Key; }
			return Key[..n] + ":kind." + Key[(n + 1)..];
		}
	}
}
