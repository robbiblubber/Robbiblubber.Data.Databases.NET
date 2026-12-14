namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class provides methods for the definitions of collections, indexes and views.</summary>
internal static class _MongoDbDefinitions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog of MongoDB.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the catalog.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no MongoDB catalog.</exception>
	internal static MongoDbCatalog _Catalog(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		return ((catalog as MongoDbCatalog) ?? throw new ArgumentException("The catalog is no MongoDB catalog.", nameof(catalog)));
	}


	/// <summary>Gets the expression of a database, with the database named, so that it does not depend on <c>use</c>.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns the expression, for example <c>db.getSiblingDB("shop")</c>.</returns>
	internal static string _Database(string database)
	{
		return ("db.getSiblingDB(" + MongoDbLanguage._Quote(database) + ")");
	}


	/// <summary>Gets the expression of a collection or view.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of the collection or view.</param>
	/// <returns>Returns the expression, for example <c>db.getSiblingDB("shop").people</c>.</returns>
	internal static string _Collection(string database, string name)
	{
		return (_Database(database) + MongoDbCatalog._GetCollectionAccess(name));
	}


	/// <summary>Writes a value in the shell syntax.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	internal static string _Write(BsonValue value)
	{
		return _MongoDbShellWriter.Write(value);
	}


	/// <summary>Writes a value in the shell syntax, long documents in several lines, for the editors.</summary>
	/// <param name="value">Value, NULL for none.</param>
	/// <returns>Returns the text, NULL for NULL.</returns>
	internal static string? _WriteIndented(BsonValue? value)
	{
		return ((value is null) ? null : _MongoDbShellWriter.Write(value, true));
	}


	/// <summary>Reads a document in the shell syntax.</summary>
	/// <param name="text">Text, NULL or empty for none.</param>
	/// <param name="field">Name of the field for the error text.</param>
	/// <param name="error">Error text, NULL if the text is a document or empty.</param>
	/// <returns>Returns the document, NULL if the text is empty or no document.</returns>
	internal static BsonDocument? _ParseDocument(string? text, string field, ref string? error)
	{
		if(string.IsNullOrWhiteSpace(text)) { return null; }
		try
		{
			if(_MongoDbEditing._ParseBson(text) is BsonDocument rval) { return rval; }
		}
		catch(FormatException) {}

		error ??= "mongodb:editor.error.document".LookUp("$field is no document in the shell syntax, for example { a: 1 }.", ("field", field));
		return null;
	}


	/// <summary>Reads an array in the shell syntax.</summary>
	/// <param name="text">Text, NULL or empty for none.</param>
	/// <param name="field">Name of the field for the error text.</param>
	/// <param name="error">Error text, NULL if the text is an array or empty.</param>
	/// <returns>Returns the array, NULL if the text is empty or no array.</returns>
	internal static BsonArray? _ParseArray(string? text, string field, ref string? error)
	{
		if(string.IsNullOrWhiteSpace(text)) { return null; }
		try
		{
			if(_MongoDbEditing._ParseBson(text) is BsonArray rval) { return rval; }
		}
		catch(FormatException) {}

		error ??= "mongodb:editor.error.array".LookUp("$field is no array in the shell syntax, for example [{ $match: { a: 1 } }].", ("field", field));
		return null;
	}


	/// <summary>Determines if two texts in the shell syntax mean the same value.</summary>
	/// <param name="a">First text, NULL or empty for none.</param>
	/// <param name="b">Second text, NULL or empty for none.</param>
	/// <returns>Returns TRUE if both are empty or both are the same value; texts that cannot be read are compared as they are.</returns>
	internal static bool _SameValue(string? a, string? b)
	{
		bool emptyA = string.IsNullOrWhiteSpace(a), emptyB = string.IsNullOrWhiteSpace(b);
		if(emptyA || emptyB) { return (emptyA == emptyB); }

		try
		{
			return _MongoDbEditing._ParseBson(a!).Equals(_MongoDbEditing._ParseBson(b!));
		}
		catch(FormatException) { return string.Equals(a!.Trim(), b!.Trim(), StringComparison.Ordinal); }
	}


	/// <summary>Gets why a name of a collection or view cannot be used.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the error text, NULL if the name can be used.</returns>
	internal static string? _GetNameError(string name)
	{
		if(string.IsNullOrWhiteSpace(name)) { return "mongodb:editor.error.name".LookUp("Enter a name."); }
		if((name.Trim() != name) || name.Contains('$') || name.Contains('\0')) { return "mongodb:editor.error.namechars".LookUp("The name must not contain $ and must not begin or end with spaces."); }
		if(name.StartsWith("system.", StringComparison.Ordinal)) { return "mongodb:editor.error.system".LookUp("Names beginning with system. are reserved for MongoDB."); }
		return null;
	}


	/// <summary>Gets a whole number as a BSON value: an int if it fits in 32 bits, otherwise a long, so the statements read
	///          <c>size: 100000</c> instead of <c>NumberLong("100000")</c>.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the BSON value.</returns>
	internal static BsonValue _Number(long value)
	{
		return (((value >= int.MinValue) && (value <= int.MaxValue)) ? new BsonInt32((int) value) : new BsonInt64(value));
	}


	/// <summary>Gets a Boolean field.</summary>
	/// <param name="document">Document, NULL for none.</param>
	/// <param name="name">Name of the field.</param>
	/// <returns>Returns TRUE if the field is set and true.</returns>
	internal static bool _Bool(BsonDocument? document, string name)
	{
		return ((document is not null) && document.TryGetValue(name, out BsonValue v) && (!v.IsBsonNull) && v.ToBoolean());
	}
}
