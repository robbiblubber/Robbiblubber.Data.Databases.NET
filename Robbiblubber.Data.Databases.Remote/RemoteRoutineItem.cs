namespace Robbiblubber.Data.Databases.Remote;

using System.Data;
using System.Text;

using Robbiblubber.Data.Remote;
using Robbiblubber.Localization;



/// <summary>This class represents a procedure or function of a remote connection in the catalog.</summary>
/// <remarks>The parameters come from the metadata of the host; the body of a routine is not part of the metadata.</remarks>
public sealed class RemoteRoutineItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Routine.</summary>
	private readonly _RemoteRoutine _Routine;

	/// <summary>Determines if qualified names contain the catalog.</summary>
	private readonly bool _QualifyCatalog;

	/// <summary>Determines if the host has reported the parameters.</summary>
	private bool _SignatureKnown = false;

	/// <summary>Parameters, NULL until they have been read.</summary>
	private IReadOnlyList<(string Name, string DataType, string Direction)>? _Parameters = null;

	/// <summary>Data type of the return value, NULL if there is none.</summary>
	private string? _Returns = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="routine">Routine.</param>
	/// <param name="qualifyCatalog">Determines if qualified names contain the catalog.</param>
	internal RemoteRoutineItem(RemoteCatalog catalog, ICatalogItem parent, _RemoteRoutine routine, bool qualifyCatalog):
			 base(catalog, parent, routine.Name, (routine.IsFunction ? CatalogKind.Function : CatalogKind.Procedure), false)
	{
		_Routine = routine;
		_QualifyCatalog = qualifyCatalog;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parameters; reads them on first access.</summary>
	/// <remarks>Functions use the collection <see cref="RemoteMetadata.FUNCTION_COLUMNS"/>, procedures
	///          <see cref="RemoteMetadata.PROCEDURE_COLUMNS"/>; the column types of the two differ.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the parameters.</returns>
	private async Task<IReadOnlyList<(string Name, string DataType, string Direction)>> _GetParametersAsync(CancellationToken cancellationToken)
	{
		if(_Parameters is not null) { return _Parameters; }

		string collection = (IsFunction ? RemoteMetadata.FUNCTION_COLUMNS : RemoteMetadata.PROCEDURE_COLUMNS);
		string nameColumn = (IsFunction ? "FUNCTION_NAME" : "PROCEDURE_NAME");
		DataTable rows = await ((RemoteCatalog) Catalog)._GetSchemaAsync(collection, [CatalogName, SchemaName, Name, null], cancellationToken).ConfigureAwait(false);

		List<DataRow> own = rows.Rows.Cast<DataRow>().Where(m => string.Equals(RemoteCatalog._Text(m, nameColumn), Name, StringComparison.Ordinal))
								.OrderBy(m => RemoteCatalog._Number(m, "ORDINAL_POSITION") ?? 0).ToList();
		List<(string, string, string)> rval = [];
		string? returns = null;
		foreach(DataRow i in own)
		{
			string type = RemoteColumnItem._GetDataType(i, "PRECISION", "SCALE");
			long kind = (RemoteCatalog._Number(i, "COLUMN_TYPE") ?? 0);

			// procedureColumnIn 1, InOut 2, Result 3, Out 4, Return 5; functionColumnIn 1, InOut 2, Out 3, Return 4, Result 5
			string? direction = (IsFunction ? kind switch { 1 => "IN", 2 => "INOUT", 3 => "OUT", 4 => "RETURN", _ => null }
											: kind switch { 1 => "IN", 2 => "INOUT", 4 => "OUT", 5 => "RETURN", _ => null });
			if(direction is null) { continue; }
			if(direction == "RETURN") { returns = type; continue; }

			rval.Add(((RemoteCatalog._Text(i, "COLUMN_NAME") ?? string.Empty), type, direction));
		}

		_Returns = returns;
		_SignatureKnown = (own.Count > 0);
		return (_Parameters = rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog name, NULL if the database has no catalogs.</summary>
	public string? CatalogName
	{
		get { return _Routine.Catalog; }
	}


	/// <summary>Gets the schema name, NULL if the database has no schemas.</summary>
	public string? SchemaName
	{
		get { return _Routine.Schema; }
	}


	/// <summary>Gets if the routine is a function.</summary>
	public bool IsFunction
	{
		get { return _Routine.IsFunction; }
	}


	/// <summary>Gets the remarks, NULL if there are none.</summary>
	public string? Remarks
	{
		get { return _Routine.Remarks; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return ((RemoteCatalog) Catalog)._Qualify((_QualifyCatalog ? CatalogName : null), SchemaName, Name); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Parameters = null;
		_Returns = null;
		_SignatureKnown = false;
	}


	/// <inheritdoc/>
	/// <remarks>The signature as comment, because the metadata does not contain the body.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<(string Name, string DataType, string Direction)> p = await _GetParametersAsync(cancellationToken).ConfigureAwait(false);
		ISqlLanguage lang = ((RemoteCatalog) Catalog)._Language;
		StringBuilder rval = new("-- ");

		rval.Append("remote:definition.routine".LookUp("The host does not report the body of routines.")).Append('\n');
		rval.Append("-- ").Append(IsFunction ? "FUNCTION " : "PROCEDURE ").Append(QualifiedName);
		if(!_SignatureKnown) { return rval.Append('\n').ToString(); }

		rval.Append('(').Append(string.Join(", ", p.Select(m => (((IsFunction || (m.Direction == "IN")) ? string.Empty : (m.Direction + " ")) +
																  ((m.Name.Length == 0) ? string.Empty : (lang.QuoteIdentifier(m.Name) + " ")) + m.DataType))))
			.Append(')');
		if(_Returns is not null) { rval.Append(" RETURNS ").Append(_Returns); }

		return rval.Append('\n').ToString();
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<(string Name, string DataType, string Direction)> p = await _GetParametersAsync(cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new("type", "databases:property.type".LookUp("Type"), (IsFunction ? "FUNCTION" : "PROCEDURE")),
									  new("parameters", "remote:property.parameters".LookUp("Parameters"),
										  ((!_SignatureKnown) ? null : string.Join(", ", p.Select(m => ((m.Name.Length == 0) ? m.DataType : (m.Name + " " + m.DataType))))))];

		if(_Returns is not null) { rval.Add(new("returns", "remote:property.returns".LookUp("Returns"), _Returns)); }
		if(Remarks is not null) { rval.Add(new("remarks", "remote:property.remarks".LookUp("Remarks"), Remarks)); }
		return rval;
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		string kw = (IsFunction ? "DROP FUNCTION " : "DROP PROCEDURE ");
		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => kw + m.QualifiedName)];
	}
}
