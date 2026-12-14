namespace Robbiblubber.Data.Databases.MongoDb;

using System.Text;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class edits whole documents of a result of <c>find()</c> on a collection, for the document editor.</summary>
/// <remarks><para>A document is read by its <c>_id</c> in the session of the interpreter and shown in the shell syntax. It is
///          written back with <c>replaceOne</c>; the filter holds <c>_id</c> and the document as it was read
///          (<c>$expr</c> with <c>$$ROOT</c>), so a document that has been changed in the meantime is a conflict and is not
///          overwritten. New documents are written with <c>insertOne</c>; a document without <c>_id</c> gets a new ObjectId,
///          so that it can be read back.</para>
///          <para>The statements run on the interpreter like a script: in manual mode they belong to the open transaction, and
///          they are recorded in the transaction log and the history. Afterwards the row of the result receives the values of
///          the document as written (<see cref="GetRowValues"/>).</para></remarks>
public sealed class MongoDbDocumentTarget
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="target">Edit target.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="keyOrdinal">Position of the column <c>_id</c>.</param>
	private MongoDbDocumentTarget(SqlEditTarget target, MongoDbCollectionItem collection, int keyOrdinal)
	{
		Target = target;
		Collection = collection;
		KeyOrdinal = keyOrdinal;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the document target of an edit target.</summary>
	/// <param name="target">Edit target.</param>
	/// <returns>Returns the document target, NULL if the result is no editable result of a collection of MongoDB with the column
	///          <c>_id</c>.</returns>
	public static MongoDbDocumentTarget? FromTarget(SqlEditTarget? target)
	{
		if((target?.InsertTable is not SqlEditTable table) || (table.Item is not MongoDbCollectionItem collection) || collection.IsView ||
		   collection.Flags.HasFlag(CatalogItemFlag.SYSTEM) || (table.KeyOrdinals.Count != 1))
		{
			return null;
		}
		return new MongoDbDocumentTarget(target, collection, table.KeyOrdinals[0]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the edit target.</summary>
	public SqlEditTarget Target
	{
		get;
	}


	/// <summary>Gets the collection.</summary>
	public MongoDbCollectionItem Collection
	{
		get;
	}


	/// <summary>Gets the position of the column <c>_id</c> in the result.</summary>
	public int KeyOrdinal
	{
		get;
	}


	/// <summary>Gets the name of the collection with its database, for titles.</summary>
	public string QualifiedName
	{
		get { return (Collection.Database + "." + Collection.Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the expression of the collection, for example <c>db.getSiblingDB("shop").people</c>.</summary>
	/// <returns>Returns the expression.</returns>
	private string _GetCollection()
	{
		return ("db.getSiblingDB(" + MongoDbLanguage._Quote(Collection.Database) + ")" + MongoDbCatalog._GetCollectionAccess(Collection.Name));
	}


	/// <summary>Reads a document by a key literal.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="key">Key in the shell syntax.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the document, NULL if there is none.</returns>
	private async Task<BsonDocument?> _ReadAsync(ISqlInterpreter interpreter, string key, CancellationToken cancellationToken)
	{
		string query = (_GetCollection() + ".aggregate([{ $match: { _id: " + key + " } }, { $replaceWith: { d: \"$$ROOT\" } }])");
		await using ISqlRowReader reader = await interpreter.OpenReaderAsync(query, cancellationToken).ConfigureAwait(false);
		object?[]? row = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
		return (row?.FirstOrDefault() as BsonDocument);
	}


	/// <summary>Runs a statement on the interpreter.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of documents written, NULL if the interpreter did not report it.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the statement fails; the message is the error of the server.</exception>
	private static async Task<int?> _RunAsync(ISqlInterpreter interpreter, string statement, CancellationToken cancellationToken)
	{
		int? rval = null;
		string? error = null;
		await foreach(SqlResult i in interpreter.ExecuteAsync(statement, null, cancellationToken).ConfigureAwait(false))
		{
			if(i is SqlError e) { error ??= e.Message; }
			else if(i is SqlRowsAffected a) { rval = ((rval ?? 0) + a.Count); }
		}
		if(error is not null) { throw new InvalidOperationException(error); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the document of a row of the result by its <c>_id</c>.</summary>
	/// <param name="interpreter">Interpreter; the document is read in its session.</param>
	/// <param name="row">Row; its original key is used.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the document, NULL if the row is new or the document does not exist anymore.</returns>
	public Task<BsonDocument?> LoadAsync(ISqlInterpreter interpreter, SqlEditRow row, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(row);

		if(row.Original is not IReadOnlyList<object?> original) { return Task.FromResult<BsonDocument?>(null); }
		return _ReadAsync(interpreter, MongoDbLanguage.Instance.FormatLiteral(original[KeyOrdinal]), cancellationToken);
	}


	/// <summary>Reads a document by its <c>_id</c>.</summary>
	/// <param name="interpreter">Interpreter; the document is read in its session.</param>
	/// <param name="id"><c>_id</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the document, NULL if it does not exist.</returns>
	public Task<BsonDocument?> LoadAsync(ISqlInterpreter interpreter, BsonValue id, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(id);

		return _ReadAsync(interpreter, _MongoDbShellWriter.Write(id), cancellationToken);
	}


	/// <summary>Writes a document in the shell syntax, one field in each line; long documents and arrays in the fields are written
	///          in several lines as well.</summary>
	/// <param name="document">Document.</param>
	/// <returns>Returns the text.</returns>
	public string Format(BsonDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);
		if(document.ElementCount == 0) { return "{}"; }

		StringBuilder rval = new("{\n");
		int n = 0;
		foreach(BsonElement i in document)
		{
			rval.Append("  ").Append(_MongoDbShellWriter.WriteName(i.Name)).Append(": ").Append(_MongoDbShellWriter.Write(i.Value, true, 1));
			rval.Append((++n < document.ElementCount) ? ",\n" : "\n");
		}
		return rval.Append('}').ToString();
	}


	/// <summary>Reads an edited document.</summary>
	/// <param name="text">Text in the shell syntax.</param>
	/// <param name="original">Document as it was read, NULL for a new document.</param>
	/// <param name="error">Returns the error text, NULL if the text is a valid document.</param>
	/// <param name="newId"><c>_id</c> of a new document without one, NULL for a new ObjectId; an editor passes the same value each
	///                     time, so that the statement it shows is the one it executes.</param>
	/// <returns>Returns the document, NULL if the text is invalid. It always has <c>_id</c> as first field: the one of the original
	///          document if the text has none, <paramref name="newId"/> for a new document without <c>_id</c>.</returns>
	public BsonDocument? Parse(string? text, BsonDocument? original, out string? error, BsonValue? newId = null)
	{
		error = null;
		BsonDocument? rval = _MongoDbDefinitions._ParseDocument(text, "mongodb:document.name".LookUp("The text"), ref error);
		if(rval is null)
		{
			error ??= "mongodb:document.error.empty".LookUp("Enter the document, for example { name: \"Ann\" }.");
			return null;
		}

		BsonValue? id = (rval.TryGetValue("_id", out BsonValue v) ? v : null);
		if((original is not null) && original.TryGetValue("_id", out BsonValue o))
		{
			if((id is not null) && (!id.Equals(o)))
			{
				error = "mongodb:document.error.id".LookUp("_id cannot be changed. Create a new document for another _id.");
				return null;
			}
			id = o;
		}
		if(id is BsonArray)
		{
			error = "mongodb:document.error.idarray".LookUp("_id cannot be an array.");
			return null;
		}

		rval.Remove("_id");
		rval.InsertAt(0, new BsonElement("_id", id ?? newId ?? ObjectId.GenerateNewId()));
		return rval;
	}


	/// <summary>Gets the statement that replaces a document.</summary>
	/// <param name="original">Document as it was read.</param>
	/// <param name="document">New document, as returned by <see cref="Parse"/>.</param>
	/// <returns>Returns the statement, for example
	///          <c>db.getSiblingDB("shop").people.replaceOne({ _id: 1, $expr: { $eq: ["$$ROOT", { $literal: { … } }] } }, { … })</c>.</returns>
	public string GetReplaceStatement(BsonDocument original, BsonDocument document)
	{
		ArgumentNullException.ThrowIfNull(original);
		ArgumentNullException.ThrowIfNull(document);

		return (_GetCollection() + ".replaceOne({ _id: " + _MongoDbShellWriter.Write(original["_id"]) + ", $expr: { $eq: [\"$$ROOT\", { $literal: " +
				_MongoDbShellWriter.Write(original) + " }] } }, " + _MongoDbShellWriter.Write(document) + ")");
	}


	/// <summary>Gets the statement that inserts a document.</summary>
	/// <param name="document">Document, as returned by <see cref="Parse"/>.</param>
	/// <returns>Returns the statement.</returns>
	public string GetInsertStatement(BsonDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);
		return (_GetCollection() + ".insertOne(" + _MongoDbShellWriter.Write(document) + ")");
	}


	/// <summary>Replaces a document, unless it has been changed in the meantime.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="original">Document as it was read.</param>
	/// <param name="document">New document, as returned by <see cref="Parse"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns if the document has been written and the document as it is now, NULL if it does not exist anymore. If it has
	///          not been written, it was changed or deleted in the meantime.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the server refuses the statement, for example because of the
	///                                              validator.</exception>
	public async Task<(bool Written, BsonDocument? Current)> ReplaceAsync(ISqlInterpreter interpreter, BsonDocument original, BsonDocument document,
																		 CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);

		int? n = await _RunAsync(interpreter, GetReplaceStatement(original, document), cancellationToken).ConfigureAwait(false);
		BsonDocument? current = await _ReadAsync(interpreter, _MongoDbShellWriter.Write(original["_id"]), cancellationToken).ConfigureAwait(false);
		bool written = ((n > 0) || document.Equals(current));
		return (written, current);
	}


	/// <summary>Inserts a document.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="document">Document, as returned by <see cref="Parse"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the document as it has been written, NULL if it cannot be read back.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the server refuses the statement, for example because the
	///                                              <c>_id</c> exists already.</exception>
	public async Task<BsonDocument?> InsertAsync(ISqlInterpreter interpreter, BsonDocument document, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);

		await _RunAsync(interpreter, GetInsertStatement(document), cancellationToken).ConfigureAwait(false);
		return await _ReadAsync(interpreter, _MongoDbShellWriter.Write(document["_id"]), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the values of a document for a row of the result.</summary>
	/// <param name="document">Document.</param>
	/// <returns>Returns the values by the positions of the result: the fields as the data reader returns them, NULL for missing
	///          fields; the column <c>$more</c> holds the fields that have no column, NULL if there are none.</returns>
	public object?[] GetRowValues(BsonDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		IReadOnlyList<SqlEditColumn> columns = Target.Columns;
		object?[] rval = new object?[columns.Count];
		HashSet<string> names = new(StringComparer.Ordinal);
		int more = -1;

		for(int i = 0; i < columns.Count; i++)
		{
			SqlColumn c = columns[i].Column;
			if((c.BaseColumn is null) && c.Name.StartsWith("$more", StringComparison.Ordinal) && (c.Type == typeof(BsonDocument)))
			{
				more = i;
				continue;
			}

			string name = (c.BaseColumn ?? c.Name);
			names.Add(name);
			rval[i] = (document.TryGetValue(name, out BsonValue v) ? _MongoDbEditing.FromBson(v) : null);
		}

		if(more >= 0)
		{
			BsonDocument rest = new(document.Where(m => !names.Contains(m.Name)));
			rval[more] = ((rest.ElementCount > 0) ? rest : null);
		}
		return rval;
	}
}
