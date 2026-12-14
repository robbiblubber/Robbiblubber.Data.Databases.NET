namespace Robbiblubber.Data.Databases.H2;

using Robbiblubber.Localization;



/// <summary>This class provides helpers for the definitions of the designers.</summary>
internal static class _H2Sql
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name where needed.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name.</returns>
	internal static string _Quote(string name)
	{
		return H2Language.Instance.QuoteIdentifier(name);
	}


	/// <summary>Gets a qualified name.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <returns>Returns the name, quoted where needed.</returns>
	internal static string _Qualify(string schema, string name)
	{
		return (_Quote(schema) + "." + _Quote(name));
	}


	/// <summary>Gets a text as SQL string literal, NULL as <c>NULL</c>.</summary>
	/// <param name="text">Text, NULL for none.</param>
	/// <returns>Returns the literal.</returns>
	internal static string _Literal(string? text)
	{
		return ((text is null) ? "NULL" : H2Catalog._Literal(text));
	}


	/// <summary>Compares two expressions, ignoring surrounding white space.</summary>
	/// <param name="a">First text, NULL for none.</param>
	/// <param name="b">Second text, NULL for none.</param>
	/// <returns>Returns TRUE if they are equal, otherwise FALSE.</returns>
	internal static bool _Same(string? a, string? b)
	{
		return (a?.Trim() == b?.Trim());
	}


	/// <summary>Gets a localized error text of a designer.</summary>
	/// <param name="area">Area, for example <c>sequence</c>; the key is <c>h2:area.error.key</c>.</param>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>, NULL for none.</param>
	/// <returns>Returns the text.</returns>
	internal static string _Error(string area, string key, string text, string? name = null)
	{
		return ("h2:" + area + ".error." + key).LookUp(text, ("name", name ?? string.Empty));
	}


	/// <summary>Gets the catalog of an H2 connection.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the H2 catalog.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	internal static H2Catalog _Catalog(ICatalog catalog)
	{
		return ((catalog as H2Catalog) ?? throw new ArgumentException("The catalog is no H2 catalog.", nameof(catalog)));
	}
}
