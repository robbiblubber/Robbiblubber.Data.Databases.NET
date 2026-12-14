namespace Robbiblubber.Data.Databases.MongoDb;

using System.Collections;
using System.Globalization;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;



/// <summary>This class implements the bulk insert for MongoDB: each row becomes a document, and each batch is sent with
///          <c>insertMany</c>.</summary>
/// <remarks><para>The columns are fields of the documents; a name with dots (<c>address.city</c>) is a field of a nested document.
///          NULL values are left out, so a document without <c>_id</c> gets an id of the server. Texts become object ids if the
///          sample of the collection holds object ids in the column (<see cref="SqlColumn.DataTypeName"/> <c>objectId</c>)
///          and the text is a valid id.</para>
///          <para>The documents are inserted in the session of the connection, so they belong to its transaction if one is open.
///          The batch is ordered: an error stops it, and the documents before the error have been inserted. The default batch
///          size is 1,000 documents.</para>
///          <para>The transaction log records <c>insertMany([...])</c> on the collection.</para></remarks>
public class MongoDbBulkInsert: SqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Paths of the columns, split at the dots.</summary>
	private readonly string[][] _Paths;

	/// <summary>Determines for each column if texts are converted into object ids.</summary>
	private readonly bool[] _ObjectIds;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="table">Expression of the collection, for example <c>db.people</c>.</param>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	protected internal MongoDbBulkInsert(MongoDbInterpreter interpreter, string table, string database, string collection, IReadOnlyList<SqlColumn> columns,
										 SqlBulkOptions options, bool ownsTransaction): base(interpreter, table, columns, options, ownsTransaction)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(collection);

		Database = database;
		Collection = collection;
		_Paths = columns.Select(m => m.Name.Split('.')).ToArray();
		_ObjectIds = columns.Select(m => string.Equals(m.DataTypeName, "objectId", StringComparison.Ordinal)).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the collection.</summary>
	public string Collection
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Converts a value into a BSON value.</summary>
	/// <param name="value">Value, not NULL.</param>
	/// <param name="objectId">Determines if a text that is a valid object id becomes an object id.</param>
	/// <returns>Returns the BSON value.</returns>
	/// <exception cref="InvalidCastException">Thrown when the value cannot be converted.</exception>
	internal static BsonValue _ToBson(object value, bool objectId)
	{
		switch(value)
		{
			case BsonValue v: return v;
			case string s: return ((objectId && ObjectId.TryParse(s.Trim(), out ObjectId id)) ? new BsonObjectId(id) : new BsonString(s));
			case char c: return new BsonString(c.ToString());
			case bool b: return (b ? BsonBoolean.True : BsonBoolean.False);
			case int or short or byte or sbyte or ushort: return new BsonInt32(Convert.ToInt32(value, CultureInfo.InvariantCulture));
			case long or uint: return new BsonInt64(Convert.ToInt64(value, CultureInfo.InvariantCulture));
			case ulong u: return ((u <= long.MaxValue) ? new BsonInt64((long) u) : new BsonDecimal128(new Decimal128((decimal) u)));
			case double or float: return new BsonDouble(Convert.ToDouble(value, CultureInfo.InvariantCulture));
			case decimal d: return new BsonDecimal128(new Decimal128(d));
			case Decimal128 d: return new BsonDecimal128(d);
			case DateTime d: return new BsonDateTime((d.Kind == DateTimeKind.Local) ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc));
			case DateTimeOffset d: return new BsonDateTime(d.UtcDateTime);
			case DateOnly d: return new BsonDateTime(d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
			case TimeSpan t: return new BsonString(t.ToString("c", CultureInfo.InvariantCulture));
			case Guid g: return new BsonBinaryData(g, GuidRepresentation.Standard);
			case byte[] a: return new BsonBinaryData(a);
			case ObjectId o: return new BsonObjectId(o);
			case IEnumerable l:
				BsonArray arr = [];
				foreach(object? i in l) { arr.Add(((i is null) || (i is DBNull)) ? BsonNull.Value : _ToBson(i, false)); }
				return arr;
		}
		throw new InvalidCastException("A value of the type " + value.GetType().Name + " cannot be inserted into MongoDB.");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the document of a row.</summary>
	/// <param name="row">Values of the row.</param>
	/// <returns>Returns the document.</returns>
	private BsonDocument _CreateDocument(object?[] row)
	{
		BsonDocument rval = [];
		for(int i = 0; i < row.Length; i++)
		{
			if((row[i] is null) || (row[i] is DBNull)) continue;

			BsonDocument doc = rval;
			string[] path = _Paths[i];
			for(int j = 0; j < (path.Length - 1); j++)
			{
				if(!(doc.TryGetValue(path[j], out BsonValue v) && (v is BsonDocument sub)))
				{
					sub = [];
					doc[path[j]] = sub;
				}
				doc = sub;
			}
			doc[path[^1]] = _ToBson(row[i]!, _ObjectIds[i]);
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 1,000.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return 1000; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="int.MaxValue"/>: documents have no parameters.</remarks>
	protected override int _MaxParameters
	{
		get { return int.MaxValue; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>insertMany([...])</c> on the collection.</remarks>
	protected override string _GetRecordText()
	{
		return (Table + ".insertMany([...])");
	}


	/// <inheritdoc/>
	/// <remarks>Inserts the documents of the rows with <c>insertMany</c> in the session of the connection.</remarks>
	protected override async Task _ExecuteBatchAsync(IReadOnlyList<object?[]> rows, CancellationToken cancellationToken)
	{
		List<BsonDocument> docs = rows.Select(_CreateDocument).ToList();
		MongoDbConnection cn = (MongoDbConnection) _Provider.Connection;
		IMongoCollection<BsonDocument> coll = cn.Client.GetDatabase(Database).GetCollection<BsonDocument>(Collection);

		await coll.InsertManyAsync(cn.Session, docs, new InsertManyOptions { IsOrdered = true }, cancellationToken).ConfigureAwait(false);
	}
}
