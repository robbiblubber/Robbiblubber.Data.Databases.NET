namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL tablespace for the tablespace editor and creates the statements that
///          create or change it.</summary>
/// <remarks><para>Tablespaces belong to the server. The directory (<see cref="Location"/>) is a directory on the server; it must
///          exist, be empty and belong to the operating system user of PostgreSQL. It cannot be changed later.</para>
///          <para><c>CREATE TABLESPACE</c> and <c>DROP TABLESPACE</c> cannot run in a transaction;
///          <see cref="CatalogBase.ExecuteScriptAsync"/> of the PostgreSQL catalog executes them on their own.</para>
///          <para>The tablespaces of the system, <c>pg_default</c> and <c>pg_global</c>, cannot be changed.</para></remarks>
public sealed class PostgreSqlTablespaceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Absolute paths: Unix paths and Windows paths with a drive letter.</summary>
	private static readonly Regex _Absolute = new("^(?:/|[A-Za-z]:[\\\\/])", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	public PostgreSqlTablespaceDefinition(string name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a number as it is written in SQL.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number with the invariant culture.</returns>
	private static string _Number(double value)
	{
		return value.ToString("R", CultureInfo.InvariantCulture);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a tablespace of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="name">Name of the tablespace.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the tablespace does not exist.</returns>
	public static async Task<PostgreSqlTablespaceDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		object?[]? row = (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT t.oid::bigint, pg_get_userbyid(t.spcowner)::text, pg_tablespace_location(t.oid), t.spcoptions, " +
																		  "shobj_description(t.oid, 'pg_tablespace') FROM pg_tablespace t WHERE t.spcname = @n",
																		  cancellationToken, ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		PostgreSqlTablespaceDefinition rval = new(name)
		{
			Oid = PostgreSqlCatalog._Long(row[0]),
			Owner = PostgreSqlCatalog._String(row[1]),
			Location = PostgreSqlCatalog._String(row[2]),
			Comment = PostgreSqlCatalog._String(row[4])
		};
		if(string.IsNullOrEmpty(rval.Location)) { rval.Location = null; }
		foreach(string i in PostgreSqlCatalog._Strings(row[3]))
		{
			int n = i.IndexOf('=');
			if(n < 0) { continue; }

			string key = i[..n], value = i[(n + 1)..];
			switch(key)
			{
				case "seq_page_cost": rval.SeqPageCost = double.Parse(value, CultureInfo.InvariantCulture); break;
				case "random_page_cost": rval.RandomPageCost = double.Parse(value, CultureInfo.InvariantCulture); break;
				case "effective_io_concurrency": rval.EffectiveIoConcurrency = int.Parse(value, CultureInfo.InvariantCulture); break;
				case "maintenance_io_concurrency": rval.MaintenanceIoConcurrency = int.Parse(value, CultureInfo.InvariantCulture); break;
			}
		}
		if(name is "pg_default" or "pg_global")
		{
			rval.ReadOnlyReason = "postgresql:tablespace.readonly.system".LookUp("pg_default and pg_global are the tablespaces of the system.");
		}
		return rval;
	}



	/// <summary>Gets the version of the server, for example 160004.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the version; <see cref="MaintenanceIoConcurrency"/> needs 130000 or more.</returns>
	public static async Task<int> GetServerVersionAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (int) PostgreSqlCatalog._Long(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT current_setting('server_version_num')::int", cancellationToken).ConfigureAwait(false));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options with values, as they are written after <c>WITH</c> or <c>SET</c>.</summary>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace; only changed options are returned
	///                        for an existing tablespace.</param>
	/// <returns>Returns the options.</returns>
	private List<string> _GetSetOptions(PostgreSqlTablespaceDefinition? original)
	{
		List<string> rval = [];
		if((SeqPageCost is double seq) && (seq != original?.SeqPageCost)) { rval.Add("seq_page_cost = " + _Number(seq)); }
		if((RandomPageCost is double random) && (random != original?.RandomPageCost)) { rval.Add("random_page_cost = " + _Number(random)); }
		if((EffectiveIoConcurrency is int effective) && (effective != original?.EffectiveIoConcurrency))
		{
			rval.Add("effective_io_concurrency = " + effective.ToString(CultureInfo.InvariantCulture));
		}
		if((MaintenanceIoConcurrency is int maintenance) && (maintenance != original?.MaintenanceIoConcurrency))
		{
			rval.Add("maintenance_io_concurrency = " + maintenance.ToString(CultureInfo.InvariantCulture));
		}
		return rval;
	}


	/// <summary>Gets the statements that create the tablespace or change it, without checks.</summary>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetStatements(PostgreSqlTablespaceDefinition? original)
	{
		List<string> rval = [];
		string name = PostgreSqlCatalog._Quote(Name.Trim());

		if(original is null)
		{
			StringBuilder create = new StringBuilder("CREATE TABLESPACE ").Append(name);
			if(Owner is not null) { create.Append(" OWNER ").Append(PostgreSqlCatalog._Quote(Owner)); }
			create.Append(" LOCATION ").Append(PostgreSqlCatalog._Literal(Location ?? string.Empty));
			List<string> options = _GetSetOptions(null);
			if(options.Count > 0) { create.Append("\n    WITH (").Append(string.Join(", ", options)).Append(')'); }
			rval.Add(create.ToString());
		}
		else
		{
			if(Name.Trim() != original.Name) { rval.Add("ALTER TABLESPACE " + PostgreSqlCatalog._Quote(original.Name) + " RENAME TO " + name); }
			if((Owner is not null) && (Owner != original.Owner)) { rval.Add("ALTER TABLESPACE " + name + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }

			List<string> options = _GetSetOptions(original);
			if(options.Count > 0) { rval.Add("ALTER TABLESPACE " + name + " SET (" + string.Join(", ", options) + ")"); }

			List<string> reset = [];
			if((SeqPageCost is null) && (original.SeqPageCost is not null)) { reset.Add("seq_page_cost"); }
			if((RandomPageCost is null) && (original.RandomPageCost is not null)) { reset.Add("random_page_cost"); }
			if((EffectiveIoConcurrency is null) && (original.EffectiveIoConcurrency is not null)) { reset.Add("effective_io_concurrency"); }
			if((MaintenanceIoConcurrency is null) && (original.MaintenanceIoConcurrency is not null)) { reset.Add("maintenance_io_concurrency"); }
			if(reset.Count > 0) { rval.Add("ALTER TABLESPACE " + name + " RESET (" + string.Join(", ", reset) + ")"); }
		}

		if(Comment != original?.Comment) { rval.Add("COMMENT ON TABLESPACE " + name + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new tablespace.</summary>
	public long Oid
	{
		get; private set;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner, NULL for the current user.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets or sets the directory on the server, an absolute path; NULL for <c>pg_default</c> and <c>pg_global</c>.</summary>
	public string? Location
	{
		get; set;
	}


	/// <summary>Gets or sets the estimated cost of reading a page sequentially (<c>seq_page_cost</c>), NULL for the setting of
	///          the server.</summary>
	public double? SeqPageCost
	{
		get; set;
	}


	/// <summary>Gets or sets the estimated cost of reading a page at random (<c>random_page_cost</c>), NULL for the setting of the
	///          server.</summary>
	public double? RandomPageCost
	{
		get; set;
	}


	/// <summary>Gets or sets the number of I/O operations PostgreSQL expects to run at the same time
	///          (<c>effective_io_concurrency</c>), NULL for the setting of the server.</summary>
	public int? EffectiveIoConcurrency
	{
		get; set;
	}


	/// <summary>Gets or sets the number of I/O operations of maintenance work at the same time
	///          (<c>maintenance_io_concurrency</c>, PostgreSQL 13 and later), NULL for the setting of the server.</summary>
	public int? MaintenanceIoConcurrency
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the tablespace cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlTablespaceDefinition Clone()
	{
		return (PostgreSqlTablespaceDefinition) MemberwiseClone();
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlTablespaceDefinition? original = null)
	{
		string name = Name.Trim();
		if(name.Length == 0) { return "postgresql:tablespace.error.name".LookUp("Enter a name."); }
		if((name != original?.Name) && name.StartsWith("pg_", StringComparison.Ordinal))
		{
			return "postgresql:tablespace.error.reserved".LookUp("Names that start with pg_ are reserved for the tablespaces of the system.");
		}
		if((SeqPageCost < 0) || (RandomPageCost < 0)) { return "postgresql:tablespace.error.cost".LookUp("The page costs must not be negative."); }
		if((EffectiveIoConcurrency is < 0 or > 1000) || (MaintenanceIoConcurrency is < 0 or > 1000))
		{
			return "postgresql:tablespace.error.concurrency".LookUp("The I/O concurrency must be between 0 and 1000.");
		}

		if(original is null)
		{
			if(string.IsNullOrWhiteSpace(Location)) { return "postgresql:tablespace.error.location".LookUp("Enter the directory of the tablespace."); }
			if(!_Absolute.IsMatch(Location)) { return "postgresql:tablespace.error.absolute".LookUp("The directory must be an absolute path on the server."); }
		}
		else if(Location != original.Location)
		{
			return "postgresql:tablespace.error.fixed".LookUp("The directory of a tablespace cannot be changed.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the tablespace or change it.</summary>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid or cannot be changed.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlTablespaceDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { throw new InvalidOperationException(reason); }
		if(GetError(original) is string error) { throw new InvalidOperationException(error); }

		return _GetStatements(original);
	}


	/// <summary>Gets the script that creates the tablespace; for <c>pg_default</c> and <c>pg_global</c> a comment.</summary>
	/// <returns>Returns the script.</returns>
	public string GetScript()
	{
		if(Location is null)
		{
			return ("-- " + "postgresql:tablespace.script.system".LookUp("$name is a tablespace of the system; it is created with the database cluster.", ("name", Name)) + "\n");
		}

		StringBuilder rval = new();
		foreach(string i in _GetStatements(null))
		{
			if(i.StartsWith("COMMENT ", StringComparison.Ordinal)) { rval.Append('\n'); }
			rval.Append(i).Append(";\n");
		}
		return rval.ToString();
	}
}
