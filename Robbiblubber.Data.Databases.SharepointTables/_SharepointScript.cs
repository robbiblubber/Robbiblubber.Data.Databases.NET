namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Globalization;
using System.Text;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class writes the definitions of lists and columns as statements of the driver.</summary>
/// <remarks><para>The statements are <c>CREATE TABLE</c> and <c>ALTER TABLE … ADD COLUMN</c> as the driver reads them; running
///          them creates a list or column like the one they were written from. Columns that cannot be created with SQL
///          (calculated, managed metadata, location and others) and default values that are formulas are written as
///          comments.</para>
///          <para>The key column <c>ID</c> is never written: every list has it.</para></remarks>
internal static class _SharepointScript
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of text columns that SharePoint uses when none is given.</summary>
	private const int _DEFAULT_MAX_LENGTH = 255;

	/// <summary>Indentation of the columns.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name if necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	private static string _Quote(string name)
	{
		return SharepointLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Writes a text literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(string text)
	{
		return SharepointLanguage.Instance.FormatLiteral(text);
	}


	/// <summary>Writes the default value of a column as a literal.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the literal, NULL if the value cannot be written (formulas such as <c>[today]</c> or <c>=…</c>).</returns>
	private static string? _Default(SharepointColumn column)
	{
		string v = column.DefaultValue!;
		if(v.StartsWith('=')) { return null; }

		switch(column.Type)
		{
			case SharepointColumnType.TEXT: case SharepointColumnType.NOTE: case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
				return _Literal(v);
			case SharepointColumnType.NUMBER: case SharepointColumnType.CURRENCY:
				return (decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d) ? d.ToString(CultureInfo.InvariantCulture) : null);
			case SharepointColumnType.BOOLEAN:
				if((v == "1") || v.Equals("true", StringComparison.OrdinalIgnoreCase)) { return "TRUE"; }
				if((v == "0") || v.Equals("false", StringComparison.OrdinalIgnoreCase)) { return "FALSE"; }
				return null;
			case SharepointColumnType.DATE_TIME:
				return (DateTimeOffset.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _) ? _Literal(v) : null);
		}
		return null;
	}


	/// <summary>Writes the type of a column.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="column">Column.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the type, NULL if the list of a lookup column is not found.</returns>
	private static async Task<string?> _TypeAsync(SharepointCatalog catalog, SharepointColumn column, CancellationToken cancellationToken)
	{
		switch(column.Type)
		{
			case SharepointColumnType.TEXT:
				return (((column.MaxLength is int n) && (n != _DEFAULT_MAX_LENGTH)) ? ("TEXT(" + n.ToString(CultureInfo.InvariantCulture) + ")") : "TEXT");
			case SharepointColumnType.DATE_TIME:
				return (column.IsDateOnly ? "DATE" : "DATE_TIME");
			case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
				return (column.Type.ToString() + "(" + string.Join(", ", column.Choices.Select(_Literal)) + ")");
			case SharepointColumnType.LOOKUP: case SharepointColumnType.MULTI_LOOKUP:
				if(await catalog._GetListNameAsync(column.LookupListId, cancellationToken).ConfigureAwait(false) is not string list) { return null; }
				string target = _Quote(list);
				if((!string.IsNullOrEmpty(column.LookupColumnName)) && (!column.LookupColumnName.Equals("Title", StringComparison.OrdinalIgnoreCase)))
				{
					target += "." + _Quote(column.LookupColumnName);
				}
				return (column.Type.ToString() + "(" + target + ")");
		}
		return column.Type.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a column can be created with SQL.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column can be created, otherwise returns FALSE.</returns>
	internal static bool _IsCreatable(SharepointColumn column)
	{
		if(column.IsKey || column.IsReadOnly) { return false; }

		return (column.Type is SharepointColumnType.TEXT or SharepointColumnType.NOTE or SharepointColumnType.NUMBER or SharepointColumnType.CURRENCY
							or SharepointColumnType.DATE_TIME or SharepointColumnType.BOOLEAN or SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE
							or SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP or SharepointColumnType.PERSON or SharepointColumnType.MULTI_PERSON
							or SharepointColumnType.HYPERLINK or SharepointColumnType.PICTURE);
	}


	/// <summary>Writes a column definition: <c>name type [options]</c>.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="column">Column.</param>
	/// <param name="notes">Receives the comments for what cannot be written, NULL to discard them.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the column cannot be created with SQL.</returns>
	internal static async Task<string?> _ColumnAsync(SharepointCatalog catalog, SharepointColumn column, List<string>? notes, CancellationToken cancellationToken)
	{
		string name = _Quote(column.Name);
		if(column.IsKey) { return null; }

		string? type = (_IsCreatable(column) ? await _TypeAsync(catalog, column, cancellationToken).ConfigureAwait(false) : null);
		if(type is null)
		{
			string reason = ((column.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP) && (!column.IsReadOnly)) ? "list not found" : "cannot be created with SQL";
			notes?.Add("-- " + name + " " + column.DataTypeName + ": " + reason);
			return null;
		}

		StringBuilder rval = new(name + " " + type);
		if(column.IsRequired) { rval.Append(" NOT NULL"); }
		if(!string.IsNullOrEmpty(column.DefaultValue))
		{
			if(_Default(column) is string d) { rval.Append(" DEFAULT ").Append(d); }
			else { notes?.Add("-- " + name + ": default " + _Literal(column.DefaultValue) + " cannot be written with SQL"); }
		}
		if(column.IsUnique) { rval.Append(" UNIQUE"); }
		else if(column.IsIndexed) { rval.Append(" INDEXED"); }
		if(!string.Equals(column.DisplayName, column.Name, StringComparison.Ordinal)) { rval.Append(" DISPLAY ").Append(_Literal(column.DisplayName)); }
		if(!string.IsNullOrEmpty(column.Description)) { rval.Append(" DESCRIPTION ").Append(_Literal(column.Description)); }

		return rval.ToString();
	}


	/// <summary>Writes the <c>CREATE TABLE</c> statement of a list.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="list">List.</param>
	/// <param name="columns">Columns of the list.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement.</returns>
	/// <remarks>The columns are <c>Title</c> and the columns that are not system columns. Document libraries cannot be created
	///          with SQL; their statement starts with a comment that says so.</remarks>
	internal static async Task<string> _CreateTableAsync(SharepointCatalog catalog, SharepointList list, IReadOnlyList<SharepointColumn> columns, CancellationToken cancellationToken)
	{
		List<string> definitions = [], notes = [];
		foreach(SharepointColumn i in columns.Where(m => !SharepointListItem._IsSystem(m)))
		{
			if(await _ColumnAsync(catalog, i, notes, cancellationToken).ConfigureAwait(false) is string d) { definitions.Add(d); }
		}

		StringBuilder rval = new();
		if(list.IsDocumentLibrary) { rval.AppendLine("-- Document library: CREATE TABLE creates a list"); }
		rval.AppendLine("CREATE TABLE " + _Quote(list.Name));
		rval.AppendLine("(");
		for(int i = 0; i < definitions.Count; i++)
		{
			rval.AppendLine(_INDENT + definitions[i] + ((i < (definitions.Count - 1)) ? "," : string.Empty));
		}
		foreach(string i in notes) { rval.AppendLine(_INDENT + i); }
		rval.Append(')');
		if(!string.IsNullOrEmpty(list.Description)) { rval.AppendLine().Append("DESCRIPTION " + _Literal(list.Description)); }

		return rval.ToString();
	}


	/// <summary>Writes the <c>ALTER TABLE … ADD COLUMN</c> statement of a column.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="list">List.</param>
	/// <param name="column">Column.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement, or a comment if the column cannot be created with SQL; NULL for the key column.</returns>
	internal static async Task<string?> _AddColumnAsync(SharepointCatalog catalog, SharepointList list, SharepointColumn column, CancellationToken cancellationToken)
	{
		if(column.IsKey) { return null; }

		List<string> notes = [];
		string? definition = await _ColumnAsync(catalog, column, notes, cancellationToken).ConfigureAwait(false);
		StringBuilder rval = new();
		if(definition is not null) { rval.Append("ALTER TABLE " + _Quote(list.Name) + " ADD COLUMN " + definition); }
		foreach(string i in notes)
		{
			if(rval.Length > 0) { rval.AppendLine(); }
			rval.Append(i);
		}
		return rval.ToString();
	}
}
