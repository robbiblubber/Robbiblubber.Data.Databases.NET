namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class represents an object of a SQL Server catalog that has no class of its own: a procedure, function, sequence,
///          type, index, trigger, statistics, partition, default constraint, an object of a rare kind or an object of the database
///          or the server such as a user, a login or a job.</summary>
/// <remarks><para>Objects of schemas are named with their schema (<c>dbo.Abrechnen</c>), in other databases with the database as
///          well. Objects of tables (indexes, triggers, statistics) are named with the table; their statements use the names that
///          SQL Server expects.</para>
///          <para>The definition of modules (procedures, functions, triggers, rules and defaults) is read from
///          <c>sys.sql_modules</c>; other definitions are put together from the catalog.</para></remarks>
public sealed class SqlServerObjectItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Qualified name, NULL for the schema and the name.</summary>
	private readonly string? _QualifiedName;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="database">Database, NULL for objects of the server.</param>
	/// <param name="schema">Schema, NULL for objects without schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="objectType">Type of the object, for example <c>P</c> for a procedure (<c>sys.objects.type</c>) or a text such
	///                          as <c>LOGIN</c>.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="objectId">Object ID, NULL if the object has none.</param>
	/// <param name="qualifiedName">Qualified name, NULL for the schema and the name with the database if it is not the home
	///                             database.</param>
	internal SqlServerObjectItem(SqlServerCatalog catalog, ICatalogItem parent, CatalogKind kind, SqlServerDatabaseItem? database, string? schema, string name, string objectType,
								 CatalogItemFlag flags, long? objectId = null, string? qualifiedName = null): base(catalog, parent, name, kind, false, flags)
	{
		Database = database;
		Schema = schema;
		ObjectType = objectType;
		ObjectId = objectId;
		_QualifiedName = qualifiedName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of an object type.</summary>
	/// <param name="type">Type of <c>sys.objects</c>.</param>
	/// <returns>Returns the text, for example <c>Inline table-valued function</c>.</returns>
	internal static string _GetTypeText(string type)
	{
		return type switch
		{
			"U" => "Table",
			"ET" => "External table",
			"V" => "View",
			"SN" => "Synonym",
			"SO" => "Sequence",
			"P" => "Procedure",
			"PC" => "CLR procedure",
			"X" => "Extended procedure",
			"RF" => "Replication filter procedure",
			"FN" => "Scalar function",
			"IF" => "Inline table-valued function",
			"TF" => "Table-valued function",
			"FS" => "CLR scalar function",
			"FT" => "CLR table-valued function",
			"AF" => "CLR aggregate function",
			"R" => "Rule",
			"D" => "Default",
			"SQ" => "Service queue",
			"SP" => "Security policy",
			"TR" => "Trigger",
			"TA" => "CLR trigger",
			"XML" => "XML schema collection",
			_ => type
		};
	}


	/// <summary>Gets the kind of an object type.</summary>
	/// <param name="type">Type of <c>sys.objects</c>.</param>
	/// <returns>Returns the kind; <see cref="SqlServerKinds.Object"/> for types without kind of their own.</returns>
	internal static CatalogKind _GetKind(string? type)
	{
		return type switch
		{
			"U" or "ET" => CatalogKind.Table,
			"V" => CatalogKind.View,
			"SN" => CatalogKind.Synonym,
			"SO" => CatalogKind.Sequence,
			"P" or "PC" or "X" or "RF" => CatalogKind.Procedure,
			"FN" or "IF" or "TF" or "FS" or "FT" or "AF" => CatalogKind.Function,
			"TR" or "TA" => CatalogKind.Trigger,
			_ => SqlServerKinds.Object
		};
	}


	/// <summary>Gets the definition of a module from <c>sys.sql_modules</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="objectId">Object ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition with a line break at the end; a comment if the module is encrypted, NULL if there is no
	///          module or the user may not see its definition.</returns>
	internal static async Task<string?> _GetModuleAsync(SqlServerDatabaseItem database, long objectId, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await database._QueryAsync("SELECT m.definition, CASE WHEN m.definition IS NULL AND OBJECTPROPERTY(m.object_id, 'IsEncrypted') = 1 THEN 1 ELSE 0 END " +
														  "FROM sys.all_sql_modules m WHERE m.object_id = " + objectId.ToString(System.Globalization.CultureInfo.InvariantCulture),
														  cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }
		if(SqlServerCatalog._Bool(rows[0][1])) { return ("-- " + "sqlserver:definition.encrypted".LookUp("The definition is encrypted.") + "\n"); }
		return _Terminate(SqlServerCatalog._String(rows[0][0]));
	}


	/// <summary>Gets a definition with exactly one line break at the end.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the definition, NULL for NULL or an empty text.</returns>
	internal static string? _Terminate(string? definition)
	{
		if(string.IsNullOrWhiteSpace(definition)) { return null; }
		return (definition.Replace("\r\n", "\n", StringComparison.Ordinal).Trim('\n').TrimEnd() + "\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function that loads further properties.</summary>
	internal Func<CancellationToken, Task<IReadOnlyList<CatalogProperty>>>? _Properties
	{
		get; init;
	}


	/// <summary>Gets the function that loads the definition; NULL to read the definition of a module.</summary>
	internal Func<CancellationToken, Task<string?>>? _Definition
	{
		get; init;
	}


	/// <summary>Gets the function that creates the actions.</summary>
	internal Func<SqlServerObjectItem, IReadOnlyList<ICatalogAction>>? _Actions
	{
		get; init;
	}


	/// <summary>Gets the function that creates the statement that renames the object, NULL if it cannot be renamed.</summary>
	internal Func<string, string>? _Rename
	{
		get; init;
	}


	/// <summary>Gets the display name, NULL for the name.</summary>
	internal string? _DisplayName
	{
		get; init;
	}


	/// <summary>Gets the table of an object of a table, NULL for other objects.</summary>
	internal SqlServerTableItem? _Table
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}


	/// <summary>Gets the database, NULL for objects of the server.</summary>
	public SqlServerDatabaseItem? Database
	{
		get;
	}


	/// <summary>Gets the schema, NULL for objects without schema.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets the type of the object, for example <c>P</c> for a procedure.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the object ID, NULL if the object has none.</summary>
	public long? ObjectId
	{
		get;
	}


	/// <summary>Gets if the object is enabled (triggers, indexes, jobs).</summary>
	public bool IsEnabled
	{
		get; init;
	} = true;


	/// <summary>Gets if the object is an index that implements a primary key or unique constraint.</summary>
	internal bool _IsConstraintIndex
	{
		get; init;
	}


	/// <summary>Gets the name of the object as statements in its database use it: with the schema, if it has one.</summary>
	public string LocalName
	{
		get { return ((Schema is null) ? SqlServerCatalog._Quote(Name) : SqlServerCatalog._Qualify(Schema, Name)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get
		{
			if(_QualifiedName is not null) { return _QualifiedName; }
			return ((((Database is null) || Database.IsHome || (Schema is null)) ? string.Empty : (SqlServerCatalog._Quote(Database.Name) + ".")) + LocalName);
		}
	}


	/// <inheritdoc/>
	public override string DisplayName
	{
		get { return (_DisplayName ?? Name); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return ((_Actions is null) ? [] : _Actions(this));
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(_Definition is not null) { return _Definition(cancellationToken); }
		if((Database is null) || (ObjectId is null)) { return Task.FromResult<string?>(null); }
		return _GetModuleAsync(Database, ObjectId.Value, cancellationToken);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [];
		if(Schema is not null) { rval.Add(new CatalogProperty("schema", "sqlserver:property.objectschema".LookUp("Schema"), Schema)); }
		if((ObjectId is not null) && (Database is not null) && (_Table is null) && (Kind != SqlServerKinds.Object || ObjectType != "XML"))
		{
			object?[]? row = (await Database._QueryAsync("SELECT o.type_desc, o.create_date, o.modify_date, o.is_ms_shipped FROM sys.all_objects o WHERE o.object_id = " +
														 ObjectId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			if(row is not null)
			{
				rval.Add(new CatalogProperty("type", "databases:property.type".LookUp("Type"), _GetTypeText(ObjectType)));
				rval.Add(new CatalogProperty("created", "sqlserver:property.created".LookUp("Created"), row[1]));
				rval.Add(new CatalogProperty("changed", "sqlserver:property.changed".LookUp("Last changed"), row[2]));
				if(SqlServerCatalog._Bool(row[3])) { rval.Add(new CatalogProperty("system", "sqlserver:property.system".LookUp("System object"), true)); }
			}
		}
		if(_Properties is not null) { rval.AddRange(await _Properties(cancellationToken).ConfigureAwait(false)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool CanRename
	{
		get { return ((_Rename is not null) && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>([_Rename!(name)]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		if(statements.Count == 0) { return; }

		await Catalog._ExecuteInAsync(null, statements, cancellationToken).ConfigureAwait(false);
	}
}
