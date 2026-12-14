namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class represents an object of a PostgreSQL catalog without parts of its own, for example a function, sequence,
///          type, index or trigger.</summary>
/// <remarks><para>The properties are read with the list of objects; the definition is read when it is requested.</para>
///          <para>Objects are dropped ("Drop", "Drop Cascade") and renamed, except for operators, extensions, user mappings and
///          casts, which cannot be renamed, and indexes of constraints, which are dropped with their constraint. Event triggers,
///          publications, subscriptions and user mappings only have "Drop", because no other objects depend on them. Indexes are
///          also reindexed; triggers, rules, event triggers and subscriptions enabled and disabled; the tables of subscriptions
///          refreshed. Objects of system schemas have no actions.</para>
///          <para>The qualified name of a user mapping is written as in its statements: <c>FOR</c> user <c>SERVER</c>
///          server.</para></remarks>
public sealed class PostgreSqlObjectItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SQL keywords and system catalogs of the kinds.</summary>
	private static readonly (CatalogKind Kind, string Keyword, string CatalogTable)[] _Types = [(CatalogKind.Function, "FUNCTION", "pg_proc"),
																							  (PostgreSqlKinds.TriggerFunction, "FUNCTION", "pg_proc"),
																							  (CatalogKind.Procedure, "PROCEDURE", "pg_proc"),
																							  (PostgreSqlKinds.Aggregate, "AGGREGATE", "pg_proc"),
																							  (CatalogKind.Sequence, "SEQUENCE", "pg_class"),
																							  (CatalogKind.UserDefinedType, "TYPE", "pg_type"),
																							  (PostgreSqlKinds.Domain, "DOMAIN", "pg_type"),
																							  (PostgreSqlKinds.Collation, "COLLATION", "pg_collation"),
																							  (PostgreSqlKinds.Operator, "OPERATOR", "pg_operator"),
																							  (PostgreSqlKinds.TextSearchConfiguration, "TEXT SEARCH CONFIGURATION", "pg_ts_config"),
																							  (PostgreSqlKinds.TextSearchDictionary, "TEXT SEARCH DICTIONARY", "pg_ts_dict"),
																							  (PostgreSqlKinds.TextSearchParser, "TEXT SEARCH PARSER", "pg_ts_parser"),
																							  (PostgreSqlKinds.TextSearchTemplate, "TEXT SEARCH TEMPLATE", "pg_ts_template"),
																							  (PostgreSqlKinds.Extension, "EXTENSION", "pg_extension"),
																							  (CatalogKind.Index, "INDEX", "pg_class"),
																							  (CatalogKind.Trigger, "TRIGGER", "pg_trigger"),
																							  (PostgreSqlKinds.Rule, "RULE", "pg_rewrite"),
																							  (PostgreSqlKinds.Policy, "POLICY", "pg_policy"),
																							  (PostgreSqlKinds.EventTrigger, "EVENT TRIGGER", "pg_event_trigger"),
																							  (PostgreSqlKinds.Publication, "PUBLICATION", "pg_publication"),
																							  (PostgreSqlKinds.Subscription, "SUBSCRIPTION", "pg_subscription"),
																							  (PostgreSqlKinds.ForeignDataWrapper, "FOREIGN DATA WRAPPER", "pg_foreign_data_wrapper"),
																							  (PostgreSqlKinds.ForeignServer, "SERVER", "pg_foreign_server"),
																							  (PostgreSqlKinds.UserMapping, "USER MAPPING", "pg_user_mapping"),
																							  (PostgreSqlKinds.Cast, "CAST", "pg_cast"),
																							  (PostgreSqlKinds.Language, "LANGUAGE", "pg_language")];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Display name, NULL for the name.</summary>
	private readonly string? _DisplayName;

	/// <summary>Qualified name.</summary>
	private readonly string _QualifiedName;

	/// <summary>Function that reads the definition.</summary>
	private readonly Func<CancellationToken, Task<string?>> _Definition;

	/// <summary>Properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="schema">Schema, NULL for objects that do not belong to a schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <param name="displayName">Display name, NULL for the name.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="definition">Function that reads the definition.</param>
	/// <param name="properties">Properties.</param>
	internal PostgreSqlObjectItem(PostgreSqlCatalog catalog, ICatalogItem parent, CatalogKind kind, long oid, string? schema, string name, string qualifiedName,
								  string? displayName, CatalogItemFlag flags, Func<CancellationToken, Task<string?>> definition,
								  IReadOnlyList<CatalogProperty> properties): base(catalog, parent, name, kind, false, flags)
	{
		Oid = oid;
		Schema = schema;
		_QualifiedName = qualifiedName;
		_DisplayName = displayName;
		_Definition = definition;
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL keyword and the system catalog of the kind, NULL if the kind is not known.</summary>
	private (CatalogKind Kind, string Keyword, string CatalogTable)? _Type
	{
		get
		{
			foreach((CatalogKind Kind, string Keyword, string CatalogTable) i in _Types)
			{
				if(i.Kind == Kind) { return i; }
			}
			return null;
		}
	}


	/// <summary>Gets the name of the object as it is written in DROP and ALTER statements: the signature of routines, the name and
	///          table of triggers, rules and policies, otherwise the qualified name.</summary>
	private string _SqlName
	{
		get
		{
			if((Kind == CatalogKind.Trigger) || (Kind == PostgreSqlKinds.Rule) || (Kind == PostgreSqlKinds.Policy)) { return (PostgreSqlCatalog._Quote(Name) + " ON " + (CatalogSqlAction.GetOwner(this)?.QualifiedName ?? string.Empty)); }
			if((Kind == PostgreSqlKinds.Aggregate) && _QualifiedName.EndsWith("()", StringComparison.Ordinal)) { return (_QualifiedName[..^2] + "(*)"); }
			return _QualifiedName;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}


	/// <summary>Gets the schema, NULL for objects that do not belong to a schema.</summary>
	public string? Schema
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string DisplayName
	{
		get { return (_DisplayName ?? Name); }
	}


	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return _QualifiedName; }
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return _Definition(cancellationToken);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM) || (_Type is not { } type)) { return []; }

		List<ICatalogAction> rval = [];
		if((Kind == PostgreSqlKinds.EventTrigger) || (Kind == PostgreSqlKinds.Publication) || (Kind == PostgreSqlKinds.Subscription) || (Kind == PostgreSqlKinds.UserMapping))
		{
			string statement = ("DROP " + type.Keyword + " " + _SqlName);
			rval.Add(new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
										  m => statement));
			if((Kind == PostgreSqlKinds.EventTrigger) || (Kind == PostgreSqlKinds.Subscription))
			{
				string head = ("ALTER " + type.Keyword + " " + _SqlName);
				rval.Add(Flags.HasFlag(CatalogItemFlag.INVALID)
						 ? new CatalogSqlAction("enable", "postgresql:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT, m => head + " ENABLE")
						 : new CatalogSqlAction("disable", "postgresql:action.disable", "Disable", CatalogActionOption.REFRESH_PARENT, m => head + " DISABLE"));
			}
			if((Kind == PostgreSqlKinds.Subscription) && !Flags.HasFlag(CatalogItemFlag.INVALID))
			{
				rval.Add(new CatalogSqlAction("refresh", "postgresql:action.refreshpublication", "Refresh Publication", CatalogActionOption.CONFIRM,
											  m => "ALTER SUBSCRIPTION " + _SqlName + " REFRESH PUBLICATION"));
			}
			return rval;
		}

		bool constraint = ((Kind == CatalogKind.Index) && (_Properties.FirstOrDefault(m => m.Key == "constraint")?.Value is true));
		if(!constraint)
		{
			string objects = ((type.CatalogTable == "pg_type") ? _PostgreSqlActions._TypeObjects(Oid) : _PostgreSqlActions._Objects(type.CatalogTable, Oid));
			rval.AddRange(_PostgreSqlActions._Drop("DROP " + type.Keyword + " " + _SqlName, objects));
		}
		if(Kind == CatalogKind.Index)
		{
			rval.Add(new CatalogSqlAction("reindex", "postgresql:action.reindex", "Reindex", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT),
										  m => "REINDEX INDEX " + m.QualifiedName));
		}
		else if((Kind == CatalogKind.Trigger) && (CatalogSqlAction.GetOwner(this) is PostgreSqlTableItem table))
		{
			string head = ("ALTER " + PostgreSqlTableItem._GetKeyword(table.RelationKind) + " " + table.QualifiedName);
			rval.Add(Flags.HasFlag(CatalogItemFlag.INVALID)
					 ? new CatalogSqlAction("enable", "postgresql:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT,
											m => head + " ENABLE TRIGGER " + PostgreSqlCatalog._Quote(m.Name))
					 : new CatalogSqlAction("disable", "postgresql:action.disable", "Disable", CatalogActionOption.REFRESH_PARENT,
											m => head + " DISABLE TRIGGER " + PostgreSqlCatalog._Quote(m.Name)));
		}
		else if((Kind == PostgreSqlKinds.Rule) && (CatalogSqlAction.GetOwner(this) is PostgreSqlTableItem owner))
		{
			string head = ("ALTER " + PostgreSqlTableItem._GetKeyword(owner.RelationKind) + " " + owner.QualifiedName);
			rval.Add(Flags.HasFlag(CatalogItemFlag.INVALID)
					 ? new CatalogSqlAction("enable", "postgresql:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT,
											m => head + " ENABLE RULE " + PostgreSqlCatalog._Quote(m.Name))
					 : new CatalogSqlAction("disable", "postgresql:action.disable", "Disable", CatalogActionOption.REFRESH_PARENT,
											m => head + " DISABLE RULE " + PostgreSqlCatalog._Quote(m.Name)));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Operators, extensions, user mappings, casts and objects of system schemas cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return ((!Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (_Type is not null) && (Kind != PostgreSqlKinds.Operator) && (Kind != PostgreSqlKinds.Extension) &&
					  (Kind != PostgreSqlKinds.UserMapping) && (Kind != PostgreSqlKinds.Cast)); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER " + _Type!.Value.Keyword + " " + _SqlName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
