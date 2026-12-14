namespace Robbiblubber.Data.Databases.History;



/// <summary>This class represents a favorite statement of a connection.</summary>
public sealed class SqlFavorite
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">Identifier in the store.</param>
	/// <param name="name">Name, NULL if the favorite has no name.</param>
	/// <param name="text">Statement text.</param>
	/// <param name="time">Time the favorite has been added.</param>
	internal SqlFavorite(long id, string? name, string text, DateTimeOffset time)
	{
		Id = id;
		Name = (string.IsNullOrWhiteSpace(name) ? null : name.Trim());
		Text = text;
		Time = time;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the identifier of the favorite in the store.</summary>
	public long Id
	{
		get;
	}


	/// <summary>Gets the name, NULL if the favorite has no name.</summary>
	public string? Name
	{
		get;
	}


	/// <summary>Gets the statement text.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the time the favorite has been added.</summary>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the name shown for the favorite: its name, or the first line of its statement if it has no name.</summary>
	public string DisplayName
	{
		get
		{
			if(Name is not null) { return Name; }

			string line = (Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty);
			return line;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return DisplayName;
	}
}
