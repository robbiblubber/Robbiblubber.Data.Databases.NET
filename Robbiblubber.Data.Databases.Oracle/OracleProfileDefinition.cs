namespace Robbiblubber.Data.Databases.Oracle;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle profile, for the profile editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new profile with the
///          resources the server knows (<see cref="CreateAsync"/>). Reading needs <c>SELECT_CATALOG_ROLE</c>; creating and
///          changing needs <c>CREATE PROFILE</c> and <c>ALTER PROFILE</c>. Kernel limits only apply if the parameter
///          <c>RESOURCE_LIMIT</c> is <c>TRUE</c> (the default).</para>
///          <para>Limits of the profile <c>DEFAULT</c> cannot be <c>DEFAULT</c>. Profiles cannot be renamed; common profiles of
///          a pluggable database are read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed partial class OracleProfileDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the profile of users without a profile of their own.</summary>
	public const string DEFAULT = "DEFAULT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="limits">Limits.</param>
	public OracleProfileDefinition(string name, IEnumerable<OracleProfileLimit> limits)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(limits);

		Name = name;
		Limits = limits.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it; it can only be set for a new profile.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the limits, the kernel resources first.</summary>
	public List<OracleProfileLimit> Limits
	{
		get; private set;
	}


	/// <summary>Gets why the profile cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the name as it is written in SQL.</summary>
	public string QuotedName
	{
		get { return _OracleDefinitions._Quote(Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a profile from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such profile.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_PROFILES</c>.</exception>
	public static async Task<OracleProfileDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c.UseConnectionAsync((m, n) => OracleSecurity._ReadDbaAsync(m, "DBA_PROFILES", "SELECT resource_name, resource_type, limit, common FROM dba_profiles " +
																													"WHERE profile = :p ORDER BY resource_type, resource_name",
																								 n, ("p", name)), cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		OracleProfileDefinition rval = new(name, rows.Select(m => new OracleProfileLimit(OracleCatalog._String(m[0])!, (OracleCatalog._String(m[1]) == "PASSWORD"),
																						 (OracleCatalog._String(m[2]) ?? OracleProfileLimit.DEFAULT))));
		if(rows.Any(m => OracleCatalog._Bool(m[3]))) { rval.ReadOnlyReason = "oracle:profile.readonly.common".LookUp("This is a common profile; change it in the root container."); }
		return rval;
	}


	/// <summary>Creates the definition of a new profile: all resources the server knows, with the value <c>DEFAULT</c>.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_PROFILES</c>.</exception>
	public static async Task<OracleProfileDefinition> CreateAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		OracleProfileDefinition template = (await LoadAsync(catalog, DEFAULT, cancellationToken).ConfigureAwait(false)) ??
										   throw new InvalidOperationException("The profile DEFAULT does not exist.");
		return new(name, template.Limits.Select(m => new OracleProfileLimit(m.Resource, m.IsPassword, OracleProfileLimit.DEFAULT)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables of the text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, params (string Name, object? Value)[] variables)
	{
		return _OracleDefinitions._Error("profile", key, text, variables);
	}


	/// <summary>Gets the expression of numeric limits: digits, decimal points, operators and parentheses, for example <c>1/24</c>.</summary>
	/// <returns>Returns the expression.</returns>
	[GeneratedRegex(@"^[0-9.\s/*+\-()]+$")]
	private static partial Regex _NumberExpression();


	/// <summary>Gets a value as it is written in SQL.</summary>
	/// <param name="limit">Limit.</param>
	/// <returns>Returns the value; keywords are upper case, names of functions are quoted where needed.</returns>
	private static string _Value(OracleProfileLimit limit)
	{
		string value = limit.Value.Trim();
		if(value.Equals(OracleProfileLimit.DEFAULT, StringComparison.OrdinalIgnoreCase) || value.Equals(OracleProfileLimit.UNLIMITED, StringComparison.OrdinalIgnoreCase) ||
		   value.Equals("NULL", StringComparison.OrdinalIgnoreCase))
		{
			return value.ToUpperInvariant();
		}
		if(limit.Resource == OracleProfileLimit.PASSWORD_VERIFY_FUNCTION) { return _OracleDefinitions._Quote(value.ToUpperInvariant()); }
		return value.ToUpperInvariant();
	}


	/// <summary>Gets why a value is not valid.</summary>
	/// <param name="limit">Limit.</param>
	/// <param name="isDefault">Determines if the profile is <c>DEFAULT</c>.</param>
	/// <returns>Returns the error text, NULL if the value is valid.</returns>
	private static string? _GetError(OracleProfileLimit limit, bool isDefault)
	{
		string value = limit.Value.Trim();
		if(value.Equals(OracleProfileLimit.DEFAULT, StringComparison.OrdinalIgnoreCase))
		{
			return (isDefault ? _Error("default", "The limits of the profile DEFAULT cannot be DEFAULT ($resource).", ("resource", limit.Resource)) : null);
		}
		if(limit.Resource == OracleProfileLimit.PASSWORD_VERIFY_FUNCTION)
		{
			return (value.Equals("NULL", StringComparison.OrdinalIgnoreCase) || _OracleDefinitions._IsValidName(value) ? null
					: _Error("function", "Enter the function that checks passwords, NULL or DEFAULT."));
		}
		if(value.Equals(OracleProfileLimit.UNLIMITED, StringComparison.OrdinalIgnoreCase)) { return null; }
		if(limit.Resource == OracleProfileLimit.PRIVATE_SGA)
		{
			return ((OracleSecurity.ParseSize(value) is null) ? _Error("size", "$resource is a size such as 64K or 1M, UNLIMITED or DEFAULT.", ("resource", limit.Resource)) : null);
		}
		return ((value.Length == 0) || (!_NumberExpression().IsMatch(value)) ? _Error("number", "$resource is a number, UNLIMITED or DEFAULT.", ("resource", limit.Resource)) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleProfileDefinition Clone()
	{
		OracleProfileDefinition rval = (OracleProfileDefinition) MemberwiseClone();
		rval.Limits = Limits.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new profile.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleProfileDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _Error("name", "The profile needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && (Name != original.Name)) { return _Error("rename", "Oracle cannot rename profiles."); }
		return Limits.Select(m => _GetError(m, (Name == DEFAULT))).FirstOrDefault(m => m is not null);
	}


	/// <summary>Gets the statements that create the profile or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new profile.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>A new profile only names the limits that are not <c>DEFAULT</c>.</remarks>
	public IReadOnlyList<string> GetStatements(OracleProfileDefinition? original)
	{
		List<OracleProfileLimit> limits = ((original is null) ? Limits.Where(m => !m.Value.Trim().Equals(OracleProfileLimit.DEFAULT, StringComparison.OrdinalIgnoreCase))
															  : Limits.Where(m => original.Limits.FirstOrDefault(n => n.Resource == m.Resource) is not OracleProfileLimit o ||
																				  (_Value(o) != _Value(m)))).ToList();
		if((original is not null) && (limits.Count == 0)) { return []; }

		string verb = ((original is null) ? "CREATE PROFILE " : "ALTER PROFILE ");
		if(limits.Count == 0) { limits.Add(Limits.First()); }
		return [verb + QuotedName + " LIMIT" + string.Concat(limits.Select(m => "\n    " + m.Resource + " " + _Value(m)))];
	}
}
