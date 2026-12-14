namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class provides methods for the definitions of the object editors, such as
///          <see cref="OracleSequenceDefinition"/>.</summary>
internal static class _OracleDefinitions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a name as it is written in SQL.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the name, quoted where needed.</returns>
	internal static string _Quote(string name)
	{
		return OracleLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Gets a qualified name as it is written in SQL.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the name, quoted where needed.</returns>
	internal static string _Qualify(string owner, string name)
	{
		return (_Quote(owner) + "." + _Quote(name));
	}


	/// <summary>Formats a number for SQL.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the number.</returns>
	internal static string _Number(decimal value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Reads a number from the data dictionary.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL.</returns>
	internal static decimal? _Decimal(object? value)
	{
		return ((value is null or DBNull) ? null : Convert.ToDecimal(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets a localized error text.</summary>
	/// <param name="prefix">Prefix of the key, for example <c>sequence</c>; the text is looked up with
	///                      <c>oracle:&lt;prefix&gt;.error.&lt;key&gt;</c>.</param>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables of the text.</param>
	/// <returns>Returns the text.</returns>
	internal static string _Error(string prefix, string key, string text, params (string Name, object? Value)[] variables)
	{
		return ("oracle:" + prefix + ".error." + key).LookUp(text, variables);
	}


	/// <summary>Gets the statement of a comment.</summary>
	/// <param name="target">Target, for example <c>TABLE "HR"."EMP"</c>.</param>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <returns>Returns the statement; an empty comment removes it.</returns>
	internal static string _Comment(string target, string? comment)
	{
		return ("COMMENT ON " + target + " IS " + OracleCatalog._Literal(comment ?? string.Empty));
	}


	/// <summary>Gets if a name is a valid name of a new object: not empty and at most 128 bytes.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns TRUE if the name can be used, otherwise returns FALSE.</returns>
	internal static bool _IsValidName(string? name)
	{
		return ((!string.IsNullOrWhiteSpace(name)) && (System.Text.Encoding.UTF8.GetByteCount(name) <= 128) && (!name.Contains('"')));
	}


	/// <summary>Reads the session user and the current schema.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the user.</returns>
	internal static async Task<string> _GetUserAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
	{
		return (OracleCatalog._String((await OracleCatalog._ReadAsync(connection, "SELECT SYS_CONTEXT('USERENV', 'SESSION_USER') FROM DUAL", cancellationToken).ConfigureAwait(false))[0][0])
				?? string.Empty);
	}
}
