namespace Robbiblubber.Data.Databases.Remote;



/// <summary>This class implements the SQL language of remote connections without guest.</summary>
/// <remarks><para>The language knows the ANSI keywords and data types; the identifier quote and the data types of the database
///          are added from the profile of the connection (see <see cref="RemoteProviderBase.Language"/>). ANSI quotes
///          (<c>"</c>) are always accepted.</para>
///          <para>Parameters are written as <c>:name</c>; <c>@name</c>, <c>$name</c> and <c>?</c> are recognized as well. The
///          connections of the provider translate named markers to positional markers before a statement is sent to the
///          host.</para></remarks>
public sealed class RemoteLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Language without profile: ANSI quotes and data types.</summary>
	public static readonly RemoteLanguage Default = new("\"", "\"", []);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Identifier quotes.</summary>
	private readonly (char Open, char Close)[] _Quotes;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="quotePrefix">Opening identifier quote; empty or white space for <c>"</c>.</param>
	/// <param name="quoteSuffix">Closing identifier quote; empty or white space for the opening quote.</param>
	/// <param name="dataTypes">Data types of the database.</param>
	public RemoteLanguage(string quotePrefix, string quoteSuffix, IEnumerable<string> dataTypes):
		   base("remote", _AnsiKeywords, _AnsiDataTypes.Concat(dataTypes ?? []))
	{
		char open = (string.IsNullOrWhiteSpace(quotePrefix) ? '"' : quotePrefix.Trim()[0]);
		char close = (string.IsNullOrWhiteSpace(quoteSuffix) ? open : quoteSuffix.Trim()[0]);

		_Quotes = (((open == '"') && (close == '"')) ? [('"', '"')] : [(open, close), ('"', '"')]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The quote of the database first, then ANSI quotes.</remarks>
	protected override IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return _Quotes; }
	}


	/// <inheritdoc/>
	protected override string _ParameterPrefixes
	{
		get { return "?:@$"; }
	}


	/// <inheritdoc/>
	public override string BindPrefixes
	{
		get { return ":$"; }
	}


	/// <inheritdoc/>
	public override string DefaultBindPrefixes
	{
		get { return ":"; }
	}
}
