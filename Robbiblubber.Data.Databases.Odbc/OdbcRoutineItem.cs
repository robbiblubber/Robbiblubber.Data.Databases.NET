namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class implements a function or procedure of an ODBC catalog.</summary>
/// <remarks>Routines come from the catalog function <c>SQLProcedures</c>, their parameters from <c>SQLProcedureColumns</c>; the
///          driver does not report the body, so the definition shows the signature only, and only if the driver reports it (the
///          MariaDB driver, for example, does not).</remarks>
public sealed class OdbcRoutineItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if names are qualified with the catalog.</summary>
	private readonly bool _QualifyCatalog;

	/// <summary>Determines if the driver reported the signature.</summary>
	private bool _SignatureKnown = false;


	/// <summary>Parameters, NULL if they have not been read.</summary>
	private IReadOnlyList<(string Name, string DataType, string Direction)>? _Parameters = null;

	/// <summary>Return type, NULL for none.</summary>
	private string? _Returns = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item (the folder).</param>
	/// <param name="catalogName">Name of the ODBC catalog, NULL for none.</param>
	/// <param name="schemaName">Name of the schema, NULL for none.</param>
	/// <param name="name">Name.</param>
	/// <param name="function">Determines if the routine is a function.</param>
	/// <param name="qualifyCatalog">Determines if names are qualified with the catalog.</param>
	/// <param name="remarks">Remarks, NULL for none.</param>
	internal OdbcRoutineItem(OdbcCatalog catalog, ICatalogItem parent, string? catalogName, string? schemaName, string name, bool function, bool qualifyCatalog,
							 string? remarks): base(catalog, parent, name, (function ? CatalogKind.Function : CatalogKind.Procedure), false)
	{
		CatalogName = catalogName;
		SchemaName = schemaName;
		IsFunction = function;
		Remarks = remarks;
		_QualifyCatalog = qualifyCatalog;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the parameters.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the parameters in their order.</returns>
	private async Task<IReadOnlyList<(string Name, string DataType, string Direction)>> _GetParametersAsync(CancellationToken cancellationToken)
	{
		if(_Parameters is not null) { return _Parameters; }

		DataTable rows = await ((OdbcCatalog) Catalog)._GetSchemaAsync("ProcedureParameters", [CatalogName, SchemaName, Name, null], cancellationToken).ConfigureAwait(false);
		List<(string, string, string)> rval = [];
		string? returns = null;
		foreach(DataRow i in rows.Rows.Cast<DataRow>().OrderBy(m => OdbcCatalog._Number(m, "ORDINAL_POSITION") ?? 0))
		{
			string type = OdbcColumnItem._GetDataType(i);
			switch(OdbcCatalog._Number(i, "COLUMN_TYPE"))
			{
				case 5: returns = type; continue;                                              // SQL_RETURN_VALUE
				case 3: continue;                                                              // SQL_RESULT_COL
			}

			string direction = OdbcCatalog._Number(i, "COLUMN_TYPE") switch { 2 => "INOUT", 4 => "OUT", _ => "IN" };
			rval.Add(((OdbcCatalog._Text(i, "COLUMN_NAME") ?? string.Empty), type, direction));
		}
		_Returns = returns;
		_SignatureKnown = (rows.Rows.Count > 0);
		return (_Parameters = rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the ODBC catalog, NULL if the driver reports none.</summary>
	public string? CatalogName
	{
		get;
	}


	/// <summary>Gets the name of the schema, NULL if the driver reports none.</summary>
	public string? SchemaName
	{
		get;
	}


	/// <summary>Gets if the routine is a function.</summary>
	public bool IsFunction
	{
		get;
	}


	/// <summary>Gets the remarks, NULL if there are none.</summary>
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
		get { return ((OdbcCatalog) Catalog)._Qualify((_QualifyCatalog ? CatalogName : null), SchemaName, Name); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Parameters = null;
		_Returns = null;
	}


	/// <inheritdoc/>
	/// <remarks>A comment with the signature; the driver does not report the body.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<(string Name, string DataType, string Direction)> p = await _GetParametersAsync(cancellationToken).ConfigureAwait(false);
		ISqlLanguage lang = ((OdbcCatalog) Catalog)._Language;

		StringBuilder rval = new("-- ");
		rval.Append("odbc:definition.routine".LookUp("The driver does not report the body of routines.")).Append('\n');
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
									  new("parameters", "databases:property.parameters".LookUp("Parameters"),
										  ((!_SignatureKnown) ? null : string.Join(", ", p.Select(m => ((m.Name.Length == 0) ? m.DataType : (m.Name + " " + m.DataType))))))];
		if(_Returns is not null) { rval.Add(new("returns", "databases:property.returns".LookUp("Returns"), _Returns)); }
		if(Remarks is not null) { rval.Add(new("remarks", "odbc:property.remarks".LookUp("Remarks"), Remarks)); }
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
