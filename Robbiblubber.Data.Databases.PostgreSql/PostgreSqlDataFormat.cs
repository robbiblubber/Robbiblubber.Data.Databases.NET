namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This enumeration defines how <see cref="PostgreSqlExporter"/> writes the rows of tables.</summary>
public enum PostgreSqlDataFormat
{
	/// <summary>The rows are written as <c>COPY … FROM stdin</c> with the data in the text format of COPY, ending with
	///          <c>\.</c>; psql and the editor execute it.</summary>
	COPY = 0,

	/// <summary>The rows are written as INSERT statements.</summary>
	INSERT = 1
}
