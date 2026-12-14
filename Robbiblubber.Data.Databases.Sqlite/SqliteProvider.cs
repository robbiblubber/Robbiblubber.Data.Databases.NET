namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;

using Microsoft.Data.Sqlite;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for SQLite databases.</summary>
/// <remarks><para>Relative file paths are resolved against the directory of the connection file the provider belongs to, so
///          connection files can be moved together with their databases; providers outside a connection file resolve them against
///          the current directory.</para>
///          <para>If <see cref="DbProviderBase.EnhancedConnectionString"/> is set, <see cref="File"/>, <see cref="CreateIfMissing"/>,
///          <see cref="ReadOnly"/> and <see cref="ForeignKeys"/> are ignored; <see cref="Attachments"/> are still attached.</para>
///          <para>Connection pooling is switched off, so a database file is released as soon as its connections are closed.
///          Attached databases are attached on every connection, including the catalog connection, so the catalog shows
///          them.</para>
///          <para><see cref="AttachAsync"/> and <see cref="DetachAsync"/> change the attached databases while the provider is
///          open: on its connection and on the catalog connection at once, on connections opened later through
///          <see cref="Attachments"/>.</para>
///          <para>As guest of a generic provider such as ODBC (<see cref="IDbGuestProvider"/>), the file and the attachments belong to
///          the connection of the host: the databases are read from <c>pragma_database_list</c> when the connection is prepared,
///          and the settings of this provider are not used.</para></remarks>
public sealed class SqliteProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Characters that mark the text before the first <c>=</c> of an attachment as part of a file.</summary>
	private static readonly char[] _PATH_CHARS = ['\\', '/', ':', '?', '.'];

	/// <summary>Characters an alias of an attached database must not contain.</summary>
	private static readonly char[] _ALIAS_CHARS = ['\\', '/', ':', '?', '.', '='];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal members                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Databases of the connection of the host, NULL if the provider works on its own or the connection has not been
	///          prepared.</summary>
	internal volatile IReadOnlyList<(string Alias, string File)>? _HostDatabases = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits an attachment into alias and file.</summary>
	/// <param name="attachment">Attachment in the form <c>alias=file</c> or <c>file</c>.</param>
	/// <returns>Returns alias and file.</returns>
	/// <remarks>Without an alias, the alias is the file name without its extension. Text before the first <c>=</c> that
	///          contains one of <c>\ / : ? .</c> belongs to the file, so <c>file:x.db?mode=ro</c> is a file as well.</remarks>
	/// <exception cref="FormatException">Thrown when the attachment is invalid.</exception>
	internal static (string Alias, string File) _SplitAttachment(string attachment)
	{
		int n = attachment.IndexOf('=');

		if((n >= 0) && (attachment.IndexOfAny(_PATH_CHARS, 0, n) < 0))
		{
			string alias = attachment[..n].Trim();
			string file = attachment[(n + 1)..].Trim();

			if((alias.Length == 0) || (file.Length == 0)) { throw new FormatException($"Invalid attachment \"{attachment}\"; expected alias=file or file."); }
			return (alias, file);
		}

		string rval = attachment.Trim();
		string name = rval;

		if(name.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) { name = name[5..]; }
		if((n = name.IndexOf('?')) >= 0) { name = name[..n]; }
		name = Path.GetFileNameWithoutExtension(name.Replace('\\', '/').Split('/')[^1]);

		if(name.Length == 0) { throw new FormatException($"Invalid attachment \"{attachment}\"; expected alias=file or file."); }
		return (name, rval);
	}


	/// <summary>Checks the alias of a database to attach or detach.</summary>
	/// <param name="alias">Alias.</param>
	/// <returns>Returns the alias without leading and trailing blanks.</returns>
	/// <exception cref="FormatException">Thrown when the alias is empty, contains one of <c>\ / : ? . =</c> or is <c>main</c> or
	///                                    <c>temp</c>.</exception>
	internal static string _CheckAlias(string alias)
	{
		ArgumentNullException.ThrowIfNull(alias);

		string rval = alias.Trim();
		if((rval.Length == 0) || (rval.IndexOfAny(_ALIAS_CHARS) >= 0))
		{
			throw new FormatException("sqlite:attach.error.alias".LookUp("Invalid alias \"$ALIAS\". Enter a name without \\ / : ? . =", ("ALIAS", rval)));
		}
		if(rval.Equals("main", StringComparison.OrdinalIgnoreCase) || rval.Equals("temp", StringComparison.OrdinalIgnoreCase))
		{
			throw new FormatException("sqlite:attach.error.reserved".LookUp("The alias $ALIAS is reserved by SQLite.", ("ALIAS", rval)));
		}
		return rval;
	}


	/// <summary>Gets if a database is attached to a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="alias">Alias.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the connection has a database with the alias, otherwise returns FALSE.</returns>
	private static async Task<bool> _IsAttachedAsync(DbConnection connection, string alias, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT 1 FROM pragma_database_list WHERE name = @a COLLATE NOCASE";
		cmd.Parameters.Add(new SqliteParameter("@a", alias));
		return (await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not (null or DBNull));
	}


	/// <summary>Detaches a database from a connection if it is attached.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="alias">Alias.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the database has been detached.</returns>
	private static async Task _DetachAsync(DbConnection connection, string alias, CancellationToken cancellationToken)
	{
		if(!await _IsAttachedAsync(connection, alias, cancellationToken).ConfigureAwait(false)) { return; }

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "DETACH DATABASE " + SqliteLanguage.Instance.QuoteIdentifier(alias);
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets alias and file of the attachments, skipping blank entries.</summary>
	/// <param name="attachments">Attachments.</param>
	/// <returns>Returns alias and file of each attachment.</returns>
	/// <exception cref="FormatException">Thrown when an attachment is invalid.</exception>
	internal static IEnumerable<(string Alias, string File)> _SplitAttachments(IEnumerable<string> attachments)
	{
		foreach(string i in attachments)
		{
			if(!string.IsNullOrWhiteSpace(i)) { yield return _SplitAttachment(i); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Attaches a database to a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="alias">Alias.</param>
	/// <param name="file">File, resolved like <see cref="File"/>.</param>
	/// <param name="check">Determines if a database that is attached already is skipped.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the database has been attached.</returns>
	private async Task _AttachAsync(DbConnection connection, string alias, string file, bool check, CancellationToken cancellationToken)
	{
		if(check && await _IsAttachedAsync(connection, alias, cancellationToken).ConfigureAwait(false)) { return; }

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "ATTACH DATABASE @file AS " + SqliteLanguage.Instance.QuoteIdentifier(alias);
		cmd.Parameters.Add(new SqliteParameter("@file", _ResolvePath(file)));
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Throws an exception if the provider has an open transaction.</summary>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	private void _CheckTransaction()
	{
		if((State == DbProviderState.OPEN) && (Transaction is not null))
		{
			throw new InvalidOperationException("sqlite:attach.error.transaction".LookUp("Databases cannot be attached or detached while a transaction is open."));
		}
	}


	/// <summary>Resolves a file path.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the full path; special names such as <c>:memory:</c> are returned unchanged.</returns>
	private string _ResolvePath(string path)
	{
		if(string.IsNullOrWhiteSpace(path) || path.StartsWith(':') || path.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) { return path; }
		if(Path.IsPathRooted(path)) { return path; }

		string? dir = Path.GetDirectoryName(_ConnectionFile?.Path);

		return Path.GetFullPath(string.IsNullOrEmpty(dir) ? path : Path.Combine(dir, path));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the database file.</summary>
	/// <remarks>A relative path is relative to the directory of the connection file; <c>:memory:</c> opens a database in
	///          memory.</remarks>
	[DbSetting("sqlite:setting.file", "Database file", Order = 100, Required = true, Editor = DbSettingEditor.FILE,
			   Filter = "SQLite|*.db;*.sqlite;*.sqlite3;*.db3|*|*.*")]
	public string File
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the database file is created if it does not exist.</summary>
	/// <remarks>The default is FALSE, so a mistyped path does not create an empty database.</remarks>
	[DbSetting("sqlite:setting.createifmissing", "Create the file if it does not exist", Order = 120)]
	[DbSettingCondition(nameof(ReadOnly), false)]
	public bool CreateIfMissing
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the database is opened read-only.</summary>
	[DbSetting("sqlite:setting.readonly", "Read-only", Order = 110)]
	public bool ReadOnly
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if foreign key constraints are enforced.</summary>
	/// <remarks>The default is TRUE. SQLite itself does not enforce foreign keys unless they are switched on per connection.</remarks>
	[DbSetting("sqlite:setting.foreignkeys", "Enforce foreign keys", Order = 130)]
	public bool ForeignKeys
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the databases attached to every connection.</summary>
	/// <remarks>Each entry has the form <c>alias=file</c>, for example <c>archive=archive.db</c>, or is just a file; then the
	///          alias is the file name without its extension. Blank entries are ignored. Relative paths are resolved like
	///          <see cref="File"/>.</remarks>
	[DbSetting("sqlite:setting.attachments", "Attached databases", Order = 140, Connection = false,
			   Description = "One database per line as alias=file or just as file (the alias is the file name then), for example archive=archive.db or archive.db.")]
	public string[] Attachments
	{
		get; set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Attaches a database.</summary>
	/// <param name="alias">Alias, the schema name of the database.</param>
	/// <param name="file">Database file; a relative path is resolved like <see cref="File"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the database has been attached.</returns>
	/// <remarks><para>The database is added to <see cref="Attachments"/>, so connections opened later attach it. If the provider is
	///          open, it is attached to its connection and to the catalog connection, and the catalog is invalidated, so it shows the
	///          database.</para>
	///          <para>Attaching a database that is attached already with the same file does nothing more than attaching it to the
	///          open connections where it is missing.</para></remarks>
	/// <exception cref="FormatException">Thrown when the alias or the file is invalid.</exception>
	/// <exception cref="InvalidOperationException">Thrown when another database has the alias or a transaction is open.</exception>
	public async Task AttachAsync(string alias, string file, CancellationToken cancellationToken = default)
	{
		alias = _CheckAlias(alias);
		ArgumentNullException.ThrowIfNull(file);
		file = file.Trim();
		if(file.Length == 0) { throw new FormatException("sqlite:attach.error.file".LookUp("Enter a database file.")); }

		(string Alias, string File) existing = _SplitAttachments(Attachments).FirstOrDefault(m => m.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));
		if((existing.Alias is not null) && (existing.File != file))
		{
			throw new InvalidOperationException("sqlite:attach.error.exists".LookUp("A database with the alias $ALIAS is attached already.", ("ALIAS", alias)));
		}
		_CheckTransaction();

		bool open = (State == DbProviderState.OPEN);
		if(open) { await _AttachAsync(Connection, alias, file, true, cancellationToken).ConfigureAwait(false); }
		if(existing.Alias is null) { Attachments = [.. Attachments, alias + "=" + file]; }
		if(!open) { return; }

		await ((SqliteCatalog) Catalog).UseConnectionAsync((m, n) => _AttachAsync(m, alias, file, true, n), cancellationToken).ConfigureAwait(false);
		Catalog.Invalidate();
	}


	/// <summary>Detaches a database.</summary>
	/// <param name="alias">Alias.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the database has been detached.</returns>
	/// <remarks>The database is removed from <see cref="Attachments"/>. If the provider is open, it is detached from its connection
	///          and from the catalog connection, and the catalog is invalidated. Detaching a database that is not attached does
	///          nothing.</remarks>
	/// <exception cref="FormatException">Thrown when the alias is invalid.</exception>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is open.</exception>
	public async Task DetachAsync(string alias, CancellationToken cancellationToken = default)
	{
		alias = _CheckAlias(alias);
		_CheckTransaction();

		bool open = (State == DbProviderState.OPEN);
		if(open) { await _DetachAsync(Connection, alias, cancellationToken).ConfigureAwait(false); }
		Attachments = Attachments.Where(m => !_IsAlias(m, alias)).ToArray();
		if(!open) { return; }

		await ((SqliteCatalog) Catalog).UseConnectionAsync((m, n) => _DetachAsync(m, alias, n), cancellationToken).ConfigureAwait(false);
		Catalog.Invalidate();

		static bool _IsAlias(string attachment, string alias)
		{
			if(string.IsNullOrWhiteSpace(attachment)) { return false; }
			try
			{
				return _SplitAttachment(attachment).Alias.Equals(alias, StringComparison.OrdinalIgnoreCase);
			}
			catch(FormatException) { return false; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		return new SqliteConnectionStringBuilder()
		{
			DataSource = _ResolvePath(File),
			Mode = (ReadOnly ? SqliteOpenMode.ReadOnly : (CreateIfMissing ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite)),
			Pooling = false,
			ForeignKeys = ForeignKeys
		}.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>A relative data source is resolved like <see cref="File"/>; everything else is used as it is.</remarks>
	protected override string _PrepareEnhancedConnectionString(string connectionString)
	{
		SqliteConnectionStringBuilder rval = new(connectionString);

		rval.DataSource = _ResolvePath(rval.DataSource);
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new SqliteConnection(connectionString);
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the databases of the connection are read instead (<see cref="_HostDatabases"/>).</remarks>
	protected override async Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(HostProvider is not null)
		{
			List<(string Alias, string File)> list = [];

			await using(DbCommand cmd = connection.CreateCommand())
			{
				cmd.CommandText = "SELECT name, file FROM pragma_database_list ORDER BY seq";
				await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
				while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
				{
					string alias = Convert.ToString(re.GetValue(0)) ?? string.Empty;
					if((alias.Length == 0) || alias.Equals("temp", StringComparison.OrdinalIgnoreCase)) { continue; }
					list.Add((alias, (re.IsDBNull(1) ? string.Empty : (Convert.ToString(re.GetValue(1)) ?? string.Empty))));
				}
			}
			_HostDatabases = list;
			return;
		}

		foreach((string alias, string file) in _SplitAttachments(Attachments))
		{
			await _AttachAsync(connection, alias, file, false, cancellationToken).ConfigureAwait(false);
		}
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new SqliteCatalog(this);
	}


	/// <inheritdoc/>
	/// <remarks>As guest, the language does not use <c>RETURNING</c>, because the rows cannot be read through every driver.</remarks>
	[Ddn.Ignore]
	public override ISqlLanguage Language
	{
		get { return ((HostProvider is null) ? base.Language : SqliteLanguage._WithoutReturning); }
	}
}
