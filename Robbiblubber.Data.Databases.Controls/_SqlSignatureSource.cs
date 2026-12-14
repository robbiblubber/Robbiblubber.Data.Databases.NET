namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Spellbook.Controls;



/// <summary>This class finds the calls and provides the signatures for the parameter help of a <see cref="SqlEditor"/>.</summary>
/// <remarks><para>Calls are found with <see cref="SqlCallAnalyzer"/> on the tokens of the editor document, so parsing on every
///          keystroke stays cheap.</para>
///          <para>Functions show the signatures of the language (<see cref="ISqlLanguage.GetSignatures"/>), <c>CAST</c> shows
///          <c>CAST(expression AS type)</c>, and a row of <c>INSERT … VALUES</c> shows the columns of the statement, or all
///          columns of the table if the statement has no column list, with their data types from the catalog.</para>
///          <para>Calls of qualified names show no signatures, unless the language calls its functions as methods
///          (<see cref="ISqlLanguage.HasMethodCalls"/>), for example <c>db.people.find(</c>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SqlSignatureSource: ISignatureCallParser, ISignatureHelpSource
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Editor.</summary>
	private readonly SqlEditor _Editor;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="editor">Editor.</param>
	internal _SqlSignatureSource(SqlEditor editor)
	{
		_Editor = editor;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the signature of a function signature.</summary>
	/// <param name="name">Name as written in the call.</param>
	/// <param name="signature">Function signature.</param>
	/// <returns>Returns the signature.</returns>
	private static SignatureInfo _GetSignature(string name, SqlFunctionSignature signature)
	{
		return new(name, signature.Parameters.Select(m => new SignatureParameter(m.Label) { IsVariadic = m.IsVariadic }))
		{
			Suffix = ((signature.ReturnType is null) ? null : ("→ " + signature.ReturnType)),
			Description = signature.Description
		};
	}


	/// <summary>Gets the signature of a row of <c>INSERT … VALUES</c>.</summary>
	/// <param name="call">Call.</param>
	/// <param name="cache">Catalog cache, NULL if there is none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the signature, none if the columns are unknown.</returns>
	private static async Task<IReadOnlyList<SignatureInfo>> _GetRowSignaturesAsync(SqlCallContext call, SqlCatalogCache? cache, CancellationToken cancellationToken)
	{
		string table = string.Join(".", call.Qualifier.Append(call.Name));
		IReadOnlyList<IColumnItem> columns = [];

		if(cache is not null)
		{
			ICatalogItem? item = await cache.FindObjectAsync([.. call.Qualifier, call.Name], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false);
			if(item is not null) { columns = await cache.GetColumnsAsync(item, cancellationToken).ConfigureAwait(false); }
		}

		List<SignatureParameter> parameters = [];
		if(call.Columns is null)
		{
			parameters.AddRange(columns.Select(m => _GetColumnParameter(m.Name, m, call.Name)));
		}
		else
		{
			foreach(string i in call.Columns)
			{
				IColumnItem? column = columns.FirstOrDefault(m => string.Equals(m.Name, i, StringComparison.OrdinalIgnoreCase));
				parameters.Add(_GetColumnParameter((i.Length == 0) ? "?" : i, column, call.Name));
			}
		}

		if(parameters.Count == 0) { return []; }
		return [new(table, parameters)];
	}


	/// <summary>Creates the parameter of a column.</summary>
	/// <param name="name">Column name.</param>
	/// <param name="column">Column of the catalog, NULL if it is unknown.</param>
	/// <param name="table">Table name.</param>
	/// <returns>Returns the parameter.</returns>
	private static SignatureParameter _GetColumnParameter(string name, IColumnItem? column, string table)
	{
		if(column is null) { return new(name); }

		string label = ((column.DataType.Length == 0) ? name : (name + " " + column.DataType));
		return new(label, _SqlCompletionSource._DescribeColumn(table, column));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the call at a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the call, NULL if there is none.</returns>
	private SqlCallContext? _Analyze(string text, int position)
	{
		ISqlLanguage? language = _Editor.Language;
		if(language is null) { return null; }

		SqlDocument doc = ((_Editor.Document is SqlDocument d) && string.Equals(d.Text, text, StringComparison.Ordinal)) ? d : new(language, text);
		return SqlCallAnalyzer.Analyze(doc, position);
	}


	/// <summary>Gets the signatures of a call.</summary>
	/// <param name="call">Call.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the signatures, empty if there are none.</returns>
	internal async Task<IReadOnlyList<SignatureInfo>> _GetSignaturesAsync(SqlCallContext call, CancellationToken cancellationToken)
	{
		ISqlLanguage? language = _Editor.Language;
		if(language is null) { return []; }

		switch(call.Kind)
		{
			case SqlCallKind.CAST:
				SqlFunctionSignature? cast = language.GetSignatures("cast").FirstOrDefault();
				return [new(call.Name, new SignatureParameter("expression"), new SignatureParameter("type")) { SeparatorText = " AS ", Description = cast?.Description }];

			case SqlCallKind.VALUES:
				return await _GetRowSignaturesAsync(call, _Editor.CatalogCache, cancellationToken);
		}

		if((call.Qualifier.Count > 0) && (!language.HasMethodCalls)) { return []; }
		return language.GetSignatures(call.Name).Select(m => _GetSignature(call.Name, m)).ToArray();
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISignatureCallParser                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public SignatureCall? Parse(string text, int caretIndex)
	{
		SqlCallContext? call = _Analyze(text, caretIndex);
		if(call is null) { return null; }

		return new(call.Name, string.Join(".", call.Qualifier), call.NameStart, call.OpenIndex, call.ArgumentIndex, call.ArgumentStart);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISignatureHelpSource                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask<SignatureHelpResult?> GetSignaturesAsync(SignatureHelpContext context, CancellationToken cancellationToken)
	{
		SqlCallContext? call = _Analyze(context.Text, context.CaretIndex);
		if(call is null) { return null; }

		IReadOnlyList<SignatureInfo> signatures = await _GetSignaturesAsync(call, cancellationToken);
		return ((signatures.Count == 0) ? null : new SignatureHelpResult(signatures));
	}
}
