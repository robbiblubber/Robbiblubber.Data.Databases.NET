namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents a synonym of an Oracle catalog, private or public.</summary>
/// <remarks><para>Its child is a reference to the object it names (<see cref="OracleReferenceItem"/>).</para>
///          <para>A synonym of a table or view has the columns of the table or view, so the auto completion knows them; results
///          that are read through a synonym are edited in the table it names.</para>
///          <para>The schema reads the kind of the target with the synonyms (<see cref="TargetKind"/>), so the auto completion
///          offers synonyms of packages where procedures are expected and leaves out synonyms whose target the user cannot
///          access.</para></remarks>
public sealed class OracleSynonymItem: CatalogItemBase, ITableItem, IRenameableItem, ISynonymItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the target.</summary>
	private readonly object _Lock = new();

	/// <summary>Lookup of the kind of the target, NULL if it has not been requested.</summary>
	private Task<CatalogKind?>? _TargetKind = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="schema">Schema; <see cref="OracleSchemaItem.PUBLIC"/> for public synonyms.</param>
	/// <param name="name">Name.</param>
	/// <param name="targetOwner">Owner of the object, NULL if it is not known.</param>
	/// <param name="targetName">Name of the object.</param>
	/// <param name="link">Database link of a remote object, NULL for a local object.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="targetType">Object type of the target as the data dictionary names it (<c>ALL_OBJECTS.OBJECT_TYPE</c>), NULL if
	///                          the target cannot be accessed; only used if <paramref name="targetKnown"/> is TRUE.</param>
	/// <param name="targetKnown">Determines if the type of the target has been read; otherwise it is read when it is
	///                           needed.</param>
	internal OracleSynonymItem(OracleCatalog catalog, ICatalogItem parent, OracleSchemaItem schema, string name, string? targetOwner, string targetName, string? link, CatalogItemFlag flags,
							   string? targetType = null, bool targetKnown = false): base(catalog, parent, name, CatalogKind.Synonym, true, flags)
	{
		Schema = schema;
		TargetOwner = targetOwner;
		TargetName = targetName;
		Link = link;
		if(targetKnown) { _TargetKind = Task.FromResult((targetType is null) ? null : (CatalogKind?) OracleSchemaItem._GetKind(targetType)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the kind of the target.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the kind, NULL if the object does not exist, is remote or the user may not see it.</returns>
	private async Task<CatalogKind?> _LoadTargetKindAsync(CancellationToken cancellationToken)
	{
		if((Link is not null) || (TargetOwner is null)) { return null; }

		List<object?[]> rows = await Catalog._QueryAsync("SELECT object_type FROM all_objects WHERE owner = :o AND object_name = :n AND subobject_name IS NULL " +
														 "AND object_type NOT IN ('PACKAGE BODY', 'TYPE BODY', 'INDEX', 'LOB') ORDER BY DECODE(object_type, 'MATERIALIZED VIEW', 0, 1)",
														 cancellationToken, ("o", TargetOwner), ("n", TargetName)).ConfigureAwait(false);
		return ((OracleCatalog._String(rows.FirstOrDefault()?[0]) is string type) ? OracleSchemaItem._GetKind(type) : null);
	}


	/// <summary>Gets the kind of the target.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the kind, NULL if the object is not known.</returns>
	private Task<CatalogKind?> _GetTargetKindAsync(CancellationToken cancellationToken)
	{
		Task<CatalogKind?> rval;
		lock(_Lock)
		{
			if((_TargetKind is null) || _TargetKind.IsFaulted || _TargetKind.IsCanceled) { _TargetKind = _LoadTargetKindAsync(CancellationToken.None); }
			rval = _TargetKind;
		}
		return rval.WaitAsync(cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object the synonym names.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it is not known.</returns>
	internal async ValueTask<ICatalogItem?> _GetTargetAsync(CancellationToken cancellationToken)
	{
		if((await _GetTargetKindAsync(cancellationToken).ConfigureAwait(false) is not CatalogKind kind) || (TargetOwner is null)) { return null; }
		return await Catalog._FindInSchemaAsync(TargetOwner, TargetName, cancellationToken, kind).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new OracleCatalog Catalog
	{
		get { return (OracleCatalog) base.Catalog; }
	}


	/// <summary>Gets the schema; <see cref="OracleSchemaItem.PUBLIC"/> for public synonyms.</summary>
	public OracleSchemaItem Schema
	{
		get;
	}


	/// <summary>Gets if the synonym is public.</summary>
	public bool IsPublic
	{
		get { return Schema.IsPublic; }
	}


	/// <summary>Gets the owner of the object, NULL if it is not known.</summary>
	public string? TargetOwner
	{
		get;
	}


	/// <summary>Gets the name of the object.</summary>
	public string TargetName
	{
		get;
	}


	/// <summary>Gets the database link of a remote object, NULL for a local object.</summary>
	public string? Link
	{
		get;
	}


	/// <summary>Gets the kind of the target, NULL if it is not known yet, the target is remote or it cannot be accessed.</summary>
	public CatalogKind? TargetKind
	{
		get
		{
			lock(_Lock)
			{
				return ((_TargetKind is { IsCompletedSuccessfully: true } kind) ? kind.Result : null);
			}
		}
	}


	/// <summary>Gets the qualified name of the object, with the database link of a remote object.</summary>
	public string TargetQualifiedName
	{
		get
		{
			return (((TargetOwner is null) ? Catalog._Quote(TargetName) : Catalog._Qualify(TargetOwner, TargetName)) + ((Link is null) ? string.Empty : ("@" + Link)));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Public synonyms are not qualified.</remarks>
	public override string QualifiedName
	{
		get { return (IsPublic ? Catalog._Quote(Name) : Catalog._Qualify(Schema.Name, Name)); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return ("SELECT * FROM " + QualifiedName); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		lock(_Lock)
		{
			_TargetKind = null;
		}
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _OracleActions._ForSynonym(this);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		CatalogKind? kind = await _GetTargetKindAsync(cancellationToken).ConfigureAwait(false);
		if((kind is null) && (Link is null)) { return []; }

		return [new OracleReferenceItem(Catalog, this, (TargetOwner ?? string.Empty), TargetName, (kind ?? CatalogKind.Table), link: Link)];
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<string?>("CREATE OR REPLACE " + (IsPublic ? "PUBLIC SYNONYM " : "SYNONYM ") + QualifiedName + " FOR " + TargetQualifiedName + ";\n");
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		CatalogKind? kind = await _GetTargetKindAsync(cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new CatalogProperty("public", "oracle:property.public".LookUp("Public"), IsPublic),
									  new CatalogProperty("target", "oracle:property.target".LookUp("Object"), TargetQualifiedName),
									  new CatalogProperty("targettype", "oracle:property.targettype".LookUp("Object type"), kind?.Text)];
		if(Link is not null) { rval.Add(new CatalogProperty("link", "oracle:property.dblink".LookUp("Database link"), Link)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns FALSE: results are edited in the table the synonym names.</remarks>
	public bool IsUpdatable
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public bool? HasForeignKeys
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the columns of the table or view the synonym names, empty for other objects.</remarks>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		ICatalogItem? target = await _GetTargetAsync(cancellationToken).ConfigureAwait(false);
		for(int i = 0; (i < 8) && (target is OracleSynonymItem synonym); i++) { target = await synonym._GetTargetAsync(cancellationToken).ConfigureAwait(false); }

		return ((target is ITableItem table) ? await table.GetColumnsAsync(cancellationToken).ConfigureAwait(false) : []);
	}


	/// <inheritdoc/>
	/// <remarks>Returns an empty list.</remarks>
	public ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult<IReadOnlyList<string>>([]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Private synonyms of the schema of the session user can be renamed (<c>RENAME</c>); public synonyms cannot.</remarks>
	public bool CanRename
	{
		get { return ((!IsPublic) && Schema.IsSessionUser && (!Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISynonymItem                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns NULL for remote objects.</remarks>
	public ValueTask<ICatalogItem?> GetTargetAsync(CancellationToken cancellationToken = default)
	{
		return _GetTargetAsync(cancellationToken);
	}
}
