namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class represents a sequence, function, procedure, domain or trigger of an H2 database in the catalog.</summary>
/// <remarks>The definition is the one of <c>DB_OBJECT_SQL</c>; domains add their check constraints.</remarks>
public sealed class H2ObjectItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of the drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object type for <c>DB_OBJECT_SQL</c>, for example <c>SEQUENCE</c>.</summary>
	private readonly string _ObjectType;

	/// <summary>Statement that drops the object, without its name, for example <c>DROP SEQUENCE</c>.</summary>
	private readonly string _Drop;

	/// <summary>Properties: key, locale symbol, default text and value.</summary>
	private readonly IReadOnlyList<(string Key, string Symbol, string Text, object? Value)> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="objectType">Object type for <c>DB_OBJECT_SQL</c>.</param>
	/// <param name="drop">Statement that drops the object, without its name.</param>
	/// <param name="remarks">Comment, NULL if there is none.</param>
	/// <param name="properties">Properties: key, locale symbol, default text and value; NULL values are left out.</param>
	private H2ObjectItem(H2Catalog catalog, ICatalogItem parent, string schema, string name, CatalogKind kind, CatalogItemFlag flags, string objectType, string drop,
						 string? remarks, IEnumerable<(string Key, string Symbol, string Text, object? Value)> properties):
			base(catalog, parent, name, kind, false, (flags & CatalogItemFlag.SYSTEM))
	{
		SchemaName = schema;
		Remarks = remarks;
		_ObjectType = objectType;
		_Drop = drop;
		_Properties = properties.Where(m => m.Value is not null).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the item of a sequence.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.SEQUENCES</c>.</param>
	/// <param name="flags">Flags of the schema.</param>
	/// <returns>Returns the item.</returns>
	internal static H2ObjectItem _Sequence(H2Catalog catalog, ICatalogItem parent, string schema, _H2Row row, CatalogItemFlag flags)
	{
		return new(catalog, parent, schema, (row._Text("SEQUENCE_NAME") ?? string.Empty), CatalogKind.Sequence, flags, "SEQUENCE", "DROP SEQUENCE", row._Text("REMARKS"),
				   [("datatype", "databases:property.datatype", "Data type", row._Text("DATA_TYPE")),
					("current", "h2:property.current", "Current value", row._Number("BASE_VALUE")),
					("start", "h2:property.start", "Start", row._Number("START_VALUE")),
					("increment", "h2:property.increment", "Increment", row._Number("INCREMENT")),
					("minimum", "h2:property.minimum", "Minimum", row._Number("MINIMUM_VALUE")),
					("maximum", "h2:property.maximum", "Maximum", row._Number("MAXIMUM_VALUE")),
					("cycle", "h2:property.cycle", "Cycle", (row._Text("CYCLE_OPTION") == "YES")),
					("cache", "h2:property.cache", "Cache", row._Number("CACHE"))]);
	}


	/// <summary>Creates the item of a function, procedure or aggregate.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="name">Name.</param>
	/// <param name="rows">Rows of <c>INFORMATION_SCHEMA.ROUTINES</c>, one per overload.</param>
	/// <param name="flags">Flags of the schema.</param>
	/// <returns>Returns the item.</returns>
	internal static H2ObjectItem _Routine(H2Catalog catalog, ICatalogItem parent, string schema, string name, IReadOnlyList<_H2Row> rows, CatalogItemFlag flags)
	{
		_H2Row f = rows[0];
		string type = (f._Text("ROUTINE_TYPE") ?? "FUNCTION");
		bool aggregate = (type == "AGGREGATE");

		return new(catalog, parent, schema, name, ((type == "PROCEDURE") ? CatalogKind.Procedure : CatalogKind.Function), flags, "ROUTINE",
				   (aggregate ? "DROP AGGREGATE" : "DROP ALIAS"), f._Text("REMARKS"),
				   [("type", "databases:property.type", "Type", type),
					("returns", "h2:property.returns", "Returns", f._Text("DATA_TYPE")),
					("overloads", "h2:property.overloads", "Overloads", ((rows.Count > 1) ? (object) rows.Count : null)),
					("deterministic", "h2:property.deterministic", "Deterministic", f._Bool("IS_DETERMINISTIC")),
					("java", "h2:property.java", "Java method", f._Text("EXTERNAL_NAME"))]);
	}


	/// <summary>Creates the item of a domain.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.DOMAINS</c>.</param>
	/// <param name="flags">Flags of the schema.</param>
	/// <returns>Returns the item.</returns>
	internal static H2ObjectItem _Domain(H2Catalog catalog, ICatalogItem parent, string schema, _H2Row row, CatalogItemFlag flags)
	{
		return new(catalog, parent, schema, (row._Text("DOMAIN_NAME") ?? string.Empty), CatalogKind.UserDefinedType, flags, "DOMAIN", "DROP DOMAIN", row._Text("REMARKS"),
				   [("datatype", "databases:property.datatype", "Data type", row._Text("DATA_TYPE")),
					("default", "databases:property.default", "Default", row._Text("DOMAIN_DEFAULT"))]);
	}


	/// <summary>Creates the item of a trigger.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema name of the trigger.</param>
	/// <param name="row">Row of <c>INFORMATION_SCHEMA.TRIGGERS</c>.</param>
	/// <param name="flags">Flags of the table.</param>
	/// <returns>Returns the item.</returns>
	internal static H2ObjectItem _Trigger(H2Catalog catalog, ICatalogItem parent, string schema, _H2Row row, CatalogItemFlag flags)
	{
		return new(catalog, parent, schema, (row._Text("TRIGGER_NAME") ?? string.Empty), CatalogKind.Trigger, flags, "TRIGGER", "DROP TRIGGER", row._Text("REMARKS"),
				   [("timing", "h2:property.timing", "Timing", row._Text("ACTION_TIMING")),
					("event", "h2:property.event", "Event", row._Text("EVENT_MANIPULATION")),
					("orientation", "h2:property.orientation", "For each", row._Text("ACTION_ORIENTATION")),
					("java", "h2:property.javaclass", "Java class", row._Text("JAVA_CLASS"))]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new H2Catalog Catalog
	{
		get { return (H2Catalog) base.Catalog; }
	}


	/// <summary>Gets the schema name.</summary>
	public string SchemaName
	{
		get;
	}


	/// <summary>Gets the comment, NULL if there is none.</summary>
	public string? Remarks
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return Catalog._Qualify(SchemaName, Name); }
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string? rval = await Catalog._ObjectSqlAsync(_ObjectType, SchemaName, Name, cancellationToken).ConfigureAwait(false);
		if((rval is null) || (Kind != CatalogKind.UserDefinedType)) { return rval; }

		List<_H2Row> checks = await Catalog._QueryAsync("SELECT D.CONSTRAINT_NAME, C.CHECK_CLAUSE FROM INFORMATION_SCHEMA.DOMAIN_CONSTRAINTS D " +
														"JOIN INFORMATION_SCHEMA.CHECK_CONSTRAINTS C ON C.CONSTRAINT_SCHEMA = D.CONSTRAINT_SCHEMA AND C.CONSTRAINT_NAME = D.CONSTRAINT_NAME " +
														$"WHERE D.DOMAIN_SCHEMA = {H2Catalog._Literal(SchemaName)} AND D.DOMAIN_NAME = {H2Catalog._Literal(Name)} ORDER BY D.CONSTRAINT_NAME",
														cancellationToken).ConfigureAwait(false);
		foreach(_H2Row i in checks)
		{
			rval += ("\nALTER DOMAIN " + QualifiedName + " ADD CONSTRAINT " + H2Language.Instance.QuoteIdentifier(i._Text("CONSTRAINT_NAME") ?? string.Empty) +
					 " CHECK(" + i._Text("CHECK_CLAUSE") + ");");
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = _Properties.Select(m => new CatalogProperty(m.Key, m.Symbol.LookUp(m.Text), m.Value)).ToList();
		if(Remarks is not null) { rval.Add(new("remarks", "h2:property.remarks".LookUp("Comment"), Remarks)); }

		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => _Drop + " " + m.QualifiedName)];
	}
}
