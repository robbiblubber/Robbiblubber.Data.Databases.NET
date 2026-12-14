namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class describes a file of a GridFS bucket (<see cref="MongoDbGridFSBucket"/>).</summary>
public sealed class MongoDbGridFSFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="document">Document of the file in <c>&lt;bucket&gt;.files</c>.</param>
	/// <exception cref="ArgumentNullException">Thrown when the document is NULL.</exception>
	public MongoDbGridFSFile(BsonDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		Document = document;
		Id = document.GetValue("_id", BsonNull.Value);
		Filename = (document.GetValue("filename", BsonNull.Value) is BsonString s ? s.Value : string.Empty);
		Length = (document.GetValue("length", BsonNull.Value) is BsonValue l && l.IsNumeric ? l.ToInt64() : 0);
		ChunkSize = (document.GetValue("chunkSize", BsonNull.Value) is BsonValue c && c.IsNumeric ? c.ToInt32() : 0);
		UploadDate = (document.GetValue("uploadDate", BsonNull.Value) is BsonDateTime d ? d.ToUniversalTime() : null);
		Metadata = (document.GetValue("metadata", BsonNull.Value) as BsonDocument);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the document of the file.</summary>
	public BsonDocument Document
	{
		get;
	}


	/// <summary>Gets the id, usually an object id.</summary>
	public BsonValue Id
	{
		get;
	}


	/// <summary>Gets the id in the shell syntax, for example <c>ObjectId("…")</c>.</summary>
	public string IdText
	{
		get { return _MongoDbDefinitions._Write(Id); }
	}


	/// <summary>Gets the file name; several revisions may have the same name.</summary>
	public string Filename
	{
		get;
	}


	/// <summary>Gets the length in bytes.</summary>
	public long Length
	{
		get;
	}


	/// <summary>Gets the size of the chunks in bytes.</summary>
	public int ChunkSize
	{
		get;
	}


	/// <summary>Gets the time of the upload in UTC, NULL if it is unknown.</summary>
	public DateTime? UploadDate
	{
		get;
	}


	/// <summary>Gets the metadata, NULL for none.</summary>
	public BsonDocument? Metadata
	{
		get;
	}


	/// <summary>Gets the metadata in the shell syntax, NULL for none.</summary>
	public string? MetadataText
	{
		get { return ((Metadata is null) ? null : _MongoDbDefinitions._Write(Metadata)); }
	}
}
