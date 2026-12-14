namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents an object of an Oracle catalog without parts of its own: a sequence, function, procedure,
///          package, type, trigger, index, database link, a function or procedure of a package, or an object of a type the
///          catalog only shows with its definition (<see cref="OracleKinds.Object"/>).</summary>
/// <remarks><para>The definition comes from <c>DBMS_METADATA.GET_DDL</c>; for packages and types it contains the specification
///          and the body. If the user may not read it, the source of PL/SQL units is read from <c>ALL_SOURCE</c>.</para>
///          <para>Packages have their functions and procedures as children, one item per name and kind; overloads are listed in
///          the property "Signatures".</para></remarks>
public sealed class OracleObjectItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Qualified name, NULL for <c>owner.name</c>.</summary>
	private readonly string? _QualifiedName;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="objectType">Object type of <c>ALL_OBJECTS</c>, for example <c>PACKAGE</c>.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="qualifiedName">Qualified name, NULL for <c>owner.name</c>.</param>
	internal OracleObjectItem(OracleCatalog catalog, ICatalogItem parent, CatalogKind kind, string owner, string name, string objectType, CatalogItemFlag flags,
							  string? qualifiedName = null): base(catalog, parent, name, kind, (kind == CatalogKind.Package) && (qualifiedName is null), flags)
	{
		Owner = owner;
		ObjectType = objectType;
		_QualifiedName = qualifiedName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a trigger item.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="owner">Owner of the trigger.</param>
	/// <param name="name">Name of the trigger.</param>
	/// <param name="enabled">Determines if the trigger is enabled.</param>
	/// <param name="valid">Determines if the trigger is valid.</param>
	/// <param name="flags">Further flags.</param>
	/// <returns>Returns the item; disabled and invalid triggers have the flag <see cref="CatalogItemFlag.INVALID"/>.</returns>
	internal static OracleObjectItem _Trigger(OracleCatalog catalog, ICatalogItem parent, string owner, string name, bool enabled, bool valid, CatalogItemFlag flags)
	{
		return new OracleObjectItem(catalog, parent, CatalogKind.Trigger, owner, name, "TRIGGER", (flags | ((enabled && valid) ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID)))
		{
			IsEnabled = enabled
		};
	}


	/// <summary>Gets the signatures of functions and procedures from <c>ALL_ARGUMENTS</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="package">Package, NULL for a standalone function or procedure.</param>
	/// <param name="name">Name of the function or procedure, NULL for all of the package.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the signatures by name, in the order of the overloads, for example <c>TOTAL(P_DEPT IN NUMBER) RETURN NUMBER</c>,
	///          and if they are functions.</returns>
	internal static async Task<List<(string Name, string Parameters, string? Returns)>> _GetSignaturesAsync(OracleCatalog catalog, string owner, string? package, string? name,
																										CancellationToken cancellationToken)
	{
		List<(string Name, object? Value)> parameters = [("o", owner)];
		if(package is not null) { parameters.Add(("p", package)); }
		if(name is not null) { parameters.Add(("n", name)); }

		List<object?[]> rows = await catalog._QueryAsync("SELECT object_name, overload, position, argument_name, in_out, data_type, type_owner, type_name, defaulted FROM all_arguments " +
														 "WHERE owner = :o AND " + ((package is null) ? "package_name IS NULL" : "package_name = :p") +
														 ((name is null) ? string.Empty : " AND object_name = :n") + " AND data_level = 0 " +
														 "ORDER BY subprogram_id, object_name, TO_NUMBER(NVL(overload, '0')), position",
														 cancellationToken, [.. parameters]).ConfigureAwait(false);
		List<(string Name, string Parameters, string? Returns)> rval = [];
		foreach(IGrouping<(string?, string?), object?[]> i in rows.GroupBy(m => (OracleCatalog._String(m[0]), OracleCatalog._String(m[1]))))
		{
			string? returns = null;
			List<string> arguments = [];
			foreach(object?[] j in i)
			{
				string type = (((OracleCatalog._String(j[7]) is string t) && (OracleCatalog._String(j[5]) is "OBJECT" or "TABLE" or "VARRAY" or "REF" or "PL/SQL RECORD" or "PL/SQL TABLE" or null))
							   ? (((OracleCatalog._String(j[6]) is string o) ? (o + ".") : string.Empty) + t) : (OracleCatalog._String(j[5]) ?? string.Empty));
				if(OracleCatalog._Long(j[2]) == 0) { returns = type; continue; }
				if(OracleCatalog._String(j[3]) is not string argument) { continue; }

				string mode = ((OracleCatalog._String(j[4]) ?? "IN") switch { "IN/OUT" => "IN OUT", string m => m });
				arguments.Add(argument + " " + mode + " " + type + (OracleCatalog._Bool(j[8]) ? " DEFAULT …" : string.Empty));
			}
			rval.Add((i.Key.Item1 ?? string.Empty, string.Join(", ", arguments), returns));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the functions and procedures of a package.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one item per name and kind, in the order of the specification.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadMembersAsync(CancellationToken cancellationToken)
	{
		OracleCatalog catalog = (OracleCatalog) Catalog;
		List<(string Name, string Parameters, string? Returns)> signatures = await _GetSignaturesAsync(catalog, Owner, Name, null, cancellationToken).ConfigureAwait(false);
		List<object?[]> rows = await catalog._QueryAsync("SELECT procedure_name FROM all_procedures WHERE owner = :o AND object_name = :n AND procedure_name IS NOT NULL ORDER BY subprogram_id",
														 cancellationToken, ("o", Owner), ("n", Name)).ConfigureAwait(false);
		List<ICatalogItem> rval = [];
		HashSet<(string, CatalogKind)> seen = [];
		foreach(string i in rows.Select(m => OracleCatalog._String(m[0])!))
		{
			List<(string Name, string Parameters, string? Returns)> own = signatures.Where(m => m.Name == i).ToList();
			foreach(bool function in own.Select(m => m.Returns is not null).DefaultIfEmpty(false).Distinct())
			{
				CatalogKind kind = (function ? CatalogKind.Function : CatalogKind.Procedure);
				if(!seen.Add((i, kind))) { continue; }

				string text = string.Join("\n", own.Where(m => (m.Returns is not null) == function).Select(m => i + "(" + m.Parameters + ")" + ((m.Returns is null) ? string.Empty : (" RETURN " + m.Returns))));
				rval.Add(new OracleObjectItem(catalog, this, kind, Owner, i, ObjectType, (Flags & CatalogItemFlag.SYSTEM), (QualifiedName + "." + catalog._Quote(i)))
				{
					_Properties = m => Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("package", "oracle:property.package".LookUp("Package"), QualifiedName),
																						 new CatalogProperty("signatures", "oracle:property.signatures".LookUp("Signatures"), text)]),
					_IsMember = true
				});
			}
		}
		return rval;
	}


	/// <summary>Reads the properties of the kind of the object.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the properties.</returns>
	private async Task<IEnumerable<CatalogProperty>> _LoadKindPropertiesAsync(CancellationToken cancellationToken)
	{
		OracleCatalog catalog = (OracleCatalog) Catalog;
		List<CatalogProperty> rval = [];

		if(Kind == CatalogKind.Sequence)
		{
			object?[]? row = (await catalog._QueryAsync("SELECT TO_CHAR(min_value), TO_CHAR(max_value), increment_by, cycle_flag, order_flag, cache_size, TO_CHAR(last_number) FROM all_sequences " +
														"WHERE sequence_owner = :o AND sequence_name = :n", cancellationToken, ("o", Owner), ("n", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return rval; }

			rval.Add(new CatalogProperty("minimum", "oracle:property.minimum".LookUp("Minimum"), OracleCatalog._String(row[0])));
			rval.Add(new CatalogProperty("maximum", "oracle:property.maximum".LookUp("Maximum"), OracleCatalog._String(row[1])));
			rval.Add(new CatalogProperty("increment", "oracle:property.increment".LookUp("Increment"), OracleCatalog._Long(row[2])));
			rval.Add(new CatalogProperty("cycle", "oracle:property.cycle".LookUp("Cycle"), OracleCatalog._Bool(row[3])));
			rval.Add(new CatalogProperty("order", "oracle:property.ordered".LookUp("Ordered"), OracleCatalog._Bool(row[4])));
			rval.Add(new CatalogProperty("cache", "oracle:property.cache".LookUp("Cache"), OracleCatalog._Long(row[5])));
			rval.Add(new CatalogProperty("last", "oracle:property.lastnumber".LookUp("Last number (cached)"), OracleCatalog._String(row[6])));
		}
		else if((Kind == CatalogKind.Function) || (Kind == CatalogKind.Procedure))
		{
			(string Name, string Parameters, string? Returns) signature = (await _GetSignaturesAsync(catalog, Owner, null, Name, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
			rval.Add(new CatalogProperty("parameters", "oracle:property.parameters".LookUp("Parameters"), OracleCatalog._NullIfEmpty(signature.Parameters)));
			if(Kind == CatalogKind.Function) { rval.Add(new CatalogProperty("returns", "oracle:property.returns".LookUp("Returns"), signature.Returns)); }
		}
		else if(Kind == CatalogKind.UserDefinedType)
		{
			object?[]? row = (await catalog._QueryAsync("SELECT typecode, attributes, methods, final, instantiable, supertype_owner, supertype_name FROM all_types WHERE owner = :o AND type_name = :n",
														cancellationToken, ("o", Owner), ("n", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return rval; }

			rval.Add(new CatalogProperty("typecode", "oracle:property.typecode".LookUp("Type code"), OracleCatalog._String(row[0])));
			rval.Add(new CatalogProperty("attributes", "oracle:property.attributes".LookUp("Attributes"), OracleCatalog._Long(row[1])));
			rval.Add(new CatalogProperty("methods", "oracle:property.methods".LookUp("Methods"), OracleCatalog._Long(row[2])));
			rval.Add(new CatalogProperty("final", "oracle:property.final".LookUp("Final"), OracleCatalog._Bool(row[3])));
			rval.Add(new CatalogProperty("instantiable", "oracle:property.instantiable".LookUp("Instantiable"), OracleCatalog._Bool(row[4])));
			if(OracleCatalog._String(row[6]) is string super)
			{
				rval.Add(new CatalogProperty("supertype", "oracle:property.supertype".LookUp("Supertype"), catalog._Qualify(OracleCatalog._String(row[5]) ?? Owner, super)));
			}
		}
		else if(Kind == CatalogKind.Trigger)
		{
			object?[]? row = (await catalog._QueryAsync("SELECT table_owner, table_name, base_object_type, trigger_type, triggering_event, status, when_clause FROM all_triggers " +
														"WHERE owner = :o AND trigger_name = :n", cancellationToken, ("o", Owner), ("n", Name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return rval; }

			string? table = OracleCatalog._String(row[1]);
			rval.Add(new CatalogProperty("table", "databases:property.table".LookUp("Table"), (((table is not null) && (OracleCatalog._String(row[0]) is string owner)) ? catalog._Qualify(owner, table) : null)));
			rval.Add(new CatalogProperty("baseobject", "oracle:property.baseobject".LookUp("Defined on"), OracleCatalog._NullIfEmpty(OracleCatalog._String(row[2]))));
			rval.Add(new CatalogProperty("triggertype", "oracle:property.triggertype".LookUp("Timing"), OracleCatalog._String(row[3])));
			rval.Add(new CatalogProperty("event", "oracle:property.event".LookUp("Event"), OracleCatalog._String(row[4])));
			rval.Add(new CatalogProperty("enabled", "oracle:property.enabled".LookUp("Enabled"), OracleCatalog._Bool(row[5])));
			rval.Add(new CatalogProperty("when", "oracle:property.when".LookUp("Condition"), OracleCatalog._NullIfEmpty(OracleCatalog._String(row[6]))));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function that reads further properties, NULL for those of the kind.</summary>
	internal Func<CancellationToken, Task<IReadOnlyList<CatalogProperty>>>? _Properties
	{
		get; init;
	}


	/// <summary>Gets the function that reads the definition, NULL for <c>DBMS_METADATA.GET_DDL</c>.</summary>
	internal Func<CancellationToken, Task<string?>>? _Definition
	{
		get; init;
	}


	/// <summary>Gets if the item is a function or procedure of a package.</summary>
	internal bool _IsMember
	{
		get; init;
	}


	/// <summary>Gets if an index is invisible to the optimizer.</summary>
	internal bool _IsInvisible
	{
		get; init;
	}


	/// <summary>Gets if an index belongs to a primary key or unique constraint, so it is dropped with the constraint.</summary>
	internal bool _IsConstraintIndex
	{
		get; init;
	}


	/// <summary>Gets the table of an index or trigger, NULL for other objects and for triggers that are not shown under their
	///          table.</summary>
	internal OracleTableItem? _Table
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the object type of <c>ALL_OBJECTS</c>, for example <c>PACKAGE</c> or <c>JAVA SOURCE</c>.</summary>
	/// <remarks>Functions and procedures of a package have the type <c>PACKAGE</c>.</remarks>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets if a trigger is enabled; TRUE for other objects.</summary>
	public bool IsEnabled
	{
		get; init;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (_QualifiedName ?? ((OracleCatalog) Catalog)._Qualify(Owner, Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>Objects of other types than those with folders of their own are shown with their type, for example
	///          <c>LOAD_JOB (JOB)</c>.</remarks>
	public override string DisplayName
	{
		get { return ((Kind == OracleKinds.Object) ? (Name + " (" + ObjectType + ")") : Name); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _OracleActions._ForObject(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return _LoadMembersAsync(cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>Functions and procedures of packages have no definition of their own.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(_Definition is not null) { return _Definition(cancellationToken); }
		if(_IsMember) { return Task.FromResult<string?>(null); }

		OracleCatalog catalog = (OracleCatalog) Catalog;
		if(ObjectType is not ("PACKAGE" or "TYPE")) { return catalog._GetDefinitionAsync(ObjectType, Owner, Name, cancellationToken); }

		return catalog._UseMetadataAsync(async (m, n) =>
		{
			if(await OracleCatalog._GetDdlAsync(m, ObjectType, Owner, Name, n).ConfigureAwait(false) is string rval) { return rval; }

			string? spec = await OracleCatalog._GetSourceAsync(m, ObjectType, Owner, Name, n).ConfigureAwait(false);
			string? body = await OracleCatalog._GetSourceAsync(m, ObjectType + " BODY", Owner, Name, n).ConfigureAwait(false);
			return ((spec is null) ? body : ((body is null) ? spec : (spec + "\n" + body)));
		}, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>Objects have their type, status, owner and the times of creation and last change; then the properties of their
	///          kind, for example the parameters of a function.</remarks>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		if(_IsMember) { return await _Properties!(cancellationToken).ConfigureAwait(false); }

		OracleCatalog catalog = (OracleCatalog) Catalog;
		List<CatalogProperty> rval = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), ObjectType),
									  new CatalogProperty("owner", "oracle:property.owner".LookUp("Owner"), Owner)];
		if(Kind != OracleKinds.DatabaseLink)
		{
			List<object?[]> rows = await catalog._QueryAsync("SELECT object_type, status, created, last_ddl_time FROM all_objects WHERE owner = :o AND object_name = :n AND subobject_name IS NULL " +
															 "AND object_type IN (:t, :b) ORDER BY object_type", cancellationToken,
															 ("o", Owner), ("n", Name), ("t", ObjectType), ("b", ObjectType + " BODY")).ConfigureAwait(false);
			foreach(object?[] i in rows)
			{
				bool body = (OracleCatalog._String(i[0]) != ObjectType);
				rval.Add(new CatalogProperty(body ? "bodystatus" : "status", body ? "oracle:property.bodystatus".LookUp("Status of the body") : "oracle:property.status".LookUp("Status"),
											 OracleCatalog._String(i[1])));
				if(body) { continue; }

				rval.Add(new CatalogProperty("created", "oracle:property.created".LookUp("Created"), i[2]));
				rval.Add(new CatalogProperty("changed", "oracle:property.changed".LookUp("Last changed"), i[3]));
			}
		}
		rval.AddRange(await _LoadKindPropertiesAsync(cancellationToken).ConfigureAwait(false));
		if(_Properties is not null) { rval.AddRange(await _Properties(cancellationToken).ConfigureAwait(false)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Indexes (<c>ALTER INDEX … RENAME TO</c>) and triggers (<c>ALTER TRIGGER … RENAME TO</c>) can be renamed;
	///          sequences only in the schema of the session user (<c>RENAME</c>). Other objects and objects of schemas that Oracle
	///          maintains cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return _OracleActions._CanRename(this); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_OracleActions._GetRenameStatements(this, name));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _OracleActions._RenameAsync(this, name, cancellationToken);
	}
}
