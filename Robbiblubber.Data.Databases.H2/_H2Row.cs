namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Globalization;



/// <summary>This class holds a row of a catalog query.</summary>
internal sealed class _H2Row
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Values by column name.</summary>
	private readonly Dictionary<string, object?> _Values = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Reader positioned on the row.</param>
	internal _H2Row(DbDataReader reader)
	{
		for(int i = 0; i < reader.FieldCount; i++) { _Values[reader.GetName(i)] = (reader.IsDBNull(i) ? null : reader.GetValue(i)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of a query.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal static async Task<List<_H2Row>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		List<_H2Row> rval = [];

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { rval.Add(new(reader)); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a text value.</summary>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value, NULL if the column does not exist or the value is NULL or empty.</returns>
	internal string? _Text(string column)
	{
		if((!_Values.TryGetValue(column, out object? v)) || (v is null)) { return null; }

		string? rval = Convert.ToString(v, CultureInfo.InvariantCulture);
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}


	/// <summary>Gets a number value.</summary>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value, NULL if the column does not exist or the value is NULL or no number.</returns>
	internal long? _Number(string column)
	{
		if((!_Values.TryGetValue(column, out object? v)) || (v is null)) { return null; }

		try
		{
			return Convert.ToInt64(v, CultureInfo.InvariantCulture);
		}
		catch(Exception ex) when (ex is FormatException or InvalidCastException or OverflowException) { return null; }
	}


	/// <summary>Gets a Boolean value.</summary>
	/// <param name="column">Column name.</param>
	/// <returns>Returns TRUE for <c>TRUE</c>, <c>YES</c> and numbers other than 0, otherwise FALSE.</returns>
	internal bool _Bool(string column)
	{
		if((!_Values.TryGetValue(column, out object? v)) || (v is null)) { return false; }

		return v switch
		{
			bool b => b,
			string s => (s.Trim().Equals("TRUE", StringComparison.OrdinalIgnoreCase) || s.Trim().Equals("YES", StringComparison.OrdinalIgnoreCase)),
			_ => ((_Number(column) ?? 0) != 0)
		};
	}
}
