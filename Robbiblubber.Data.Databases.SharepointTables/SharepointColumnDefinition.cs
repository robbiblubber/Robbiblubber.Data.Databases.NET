namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Globalization;
using System.Text;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class describes a column of a SharePoint list as <c>CREATE TABLE</c> and <c>ALTER TABLE</c> write it.</summary>
/// <remarks><para>The definition is written as <c>name type [NOT NULL] [DEFAULT value] [UNIQUE | INDEXED] [DISPLAY 'name']
///          [DESCRIPTION 'text']</c>, as the driver reads it.</para>
///          <para>Columns that cannot be created with SQL (calculated, managed metadata, location and others) are locked
///          (<see cref="IsLocked"/>): they are kept as they are and left out of executable statements; the
///          Definition tab shows them with a comment.</para>
///          <para>The default value is kept as SharePoint stores it, for example <c>0</c> for a check box or <c>[today]</c>;
///          values that are formulas cannot be written with SQL.</para></remarks>
public sealed class SharepointColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of text columns that SharePoint uses when none is given.</summary>
	private const int _DEFAULT_MAX_LENGTH = 255;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column types that can be created with SQL.</summary>
	private static readonly SharepointColumnType[] _CreatableTypes =
	[
		SharepointColumnType.TEXT, SharepointColumnType.NOTE, SharepointColumnType.NUMBER, SharepointColumnType.CURRENCY, SharepointColumnType.DATE_TIME,
		SharepointColumnType.BOOLEAN, SharepointColumnType.CHOICE, SharepointColumnType.MULTI_CHOICE, SharepointColumnType.LOOKUP, SharepointColumnType.MULTI_LOOKUP,
		SharepointColumnType.PERSON, SharepointColumnType.MULTI_PERSON, SharepointColumnType.HYPERLINK, SharepointColumnType.PICTURE
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name (internal name).</param>
	/// <param name="type">Type.</param>
	public SharepointColumnDefinition(string name, SharepointColumnType type)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column types that can be created with SQL.</summary>
	public static IReadOnlyList<SharepointColumnType> CreatableTypes
	{
		get { return _CreatableTypes; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name if necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	internal static string _Quote(string name)
	{
		return SharepointLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Writes a text literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal.</returns>
	internal static string _Literal(string text)
	{
		return SharepointLanguage.Instance.FormatLiteral(text);
	}


	/// <summary>Creates the definition of an existing column.</summary>
	/// <param name="column">Column.</param>
	/// <param name="lookupList">Name of the list of a lookup column, NULL if it is not found.</param>
	/// <returns>Returns the definition.</returns>
	internal static SharepointColumnDefinition _FromColumn(SharepointColumn column, string? lookupList)
	{
		SharepointColumnDefinition rval = new(column.Name, column.Type)
		{
			Id = column.Id,
			DisplayName = (string.Equals(column.DisplayName, column.Name, StringComparison.Ordinal) ? null : column.DisplayName),
			IsDateOnly = column.IsDateOnly,
			MaxLength = (((column.Type == SharepointColumnType.TEXT) && (column.MaxLength is int n) && (n != _DEFAULT_MAX_LENGTH)) ? n : null),
			LookupList = lookupList,
			LookupColumn = ((string.IsNullOrEmpty(column.LookupColumnName) || column.LookupColumnName.Equals("Title", StringComparison.OrdinalIgnoreCase)) ? null : column.LookupColumnName),
			IsRequired = column.IsRequired,
			IsUnique = column.IsUnique,
			IsIndexed = (column.IsIndexed || column.IsUnique),
			Default = (string.IsNullOrEmpty(column.DefaultValue) ? null : column.DefaultValue),
			Description = (string.IsNullOrEmpty(column.Description) ? null : column.Description)
		};
		rval.Choices.AddRange(column.Choices);

		if(column.IsKey || column.IsReadOnly || (!_CreatableTypes.Contains(column.Type))) { rval._LockReason = "cannot be created with SQL"; }
		else if((column.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP) && (lookupList is null)) { rval._LockReason = "list not found"; }
		rval._TypeName = column.DataTypeName;

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Why the column is locked, NULL if it is not.</summary>
	private string? _LockReason = null;

	/// <summary>Type name of the driver of an existing column.</summary>
	private string? _TypeName = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the ID of an existing column, NULL for a new column.</summary>
	public string? Id
	{
		get; private set;
	}


	/// <summary>Gets or sets the name (internal name), which SQL uses.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the display name, NULL if it is the name.</summary>
	public string? DisplayName
	{
		get; set;
	}


	/// <summary>Gets or sets the type.</summary>
	public SharepointColumnType Type
	{
		get; set;
	}


	/// <summary>Gets or sets if a date column has no time (<c>DATE</c>).</summary>
	public bool IsDateOnly
	{
		get; set;
	}


	/// <summary>Gets or sets the maximum length of a text column, NULL for the default (255).</summary>
	public int? MaxLength
	{
		get; set;
	}


	/// <summary>Gets the choices of a choice column.</summary>
	public List<string> Choices
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the list of a lookup column.</summary>
	public string? LookupList
	{
		get; set;
	}


	/// <summary>Gets or sets the column of the list of a lookup column, NULL for <c>Title</c>.</summary>
	public string? LookupColumn
	{
		get; set;
	}


	/// <summary>Gets or sets if a value is required (<c>NOT NULL</c>).</summary>
	public bool IsRequired
	{
		get; set;
	}


	/// <summary>Gets or sets if the values are unique; unique columns are indexed.</summary>
	public bool IsUnique
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is indexed.</summary>
	public bool IsIndexed
	{
		get; set;
	}


	/// <summary>Gets or sets the default value as SharePoint stores it, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets the description, NULL for none.</summary>
	public string? Description
	{
		get; set;
	}


	/// <summary>Gets if the column cannot be created or changed with SQL; it can only be dropped.</summary>
	public bool IsLocked
	{
		get { return (_LockReason is not null); }
	}


	/// <summary>Gets if the column is the column <c>Title</c>, which every list has.</summary>
	public bool IsTitle
	{
		get { return Name.Equals("Title", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets the type as SQL writes it, for example <c>TEXT(100)</c>, <c>DATE</c> or <c>CHOICE('A', 'B')</c>; for locked
	///          columns the type name of the driver, for example <c>calculated</c>.</summary>
	public string TypeText
	{
		get
		{
			if(IsLocked) { return (_TypeName ?? Type.ToString().ToLowerInvariant()); }

			switch(Type)
			{
				case SharepointColumnType.TEXT:
					return ((MaxLength is int n) ? ("TEXT(" + n.ToString(CultureInfo.InvariantCulture) + ")") : "TEXT");
				case SharepointColumnType.DATE_TIME:
					return (IsDateOnly ? "DATE" : "DATE_TIME");
				case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
					return (Type.ToString() + "(" + string.Join(", ", Choices.Select(_Literal)) + ")");
				case SharepointColumnType.LOOKUP: case SharepointColumnType.MULTI_LOOKUP:
					return (Type.ToString() + "(" + _Quote(LookupList ?? string.Empty) + (string.IsNullOrEmpty(LookupColumn) ? string.Empty : ("." + _Quote(LookupColumn))) + ")");
			}
			return Type.ToString();
		}
	}


	/// <summary>Gets the default value as a literal, NULL if the column has none or it cannot be written with SQL.</summary>
	public string? DefaultLiteral
	{
		get
		{
			if(string.IsNullOrEmpty(Default)) { return null; }

			string v = Default.Trim();
			if(v.StartsWith('=')) { return null; }

			switch(Type)
			{
				case SharepointColumnType.TEXT: case SharepointColumnType.NOTE: case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
					return _Literal(Default);
				case SharepointColumnType.NUMBER: case SharepointColumnType.CURRENCY:
					if(decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d) || decimal.TryParse(v, NumberStyles.Float, CultureInfo.CurrentCulture, out d))
					{
						return d.ToString(CultureInfo.InvariantCulture);
					}
					return null;
				case SharepointColumnType.BOOLEAN:
					if((v == "1") || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase)) { return "TRUE"; }
					if((v == "0") || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v.Equals("no", StringComparison.OrdinalIgnoreCase)) { return "FALSE"; }
					return null;
				case SharepointColumnType.DATE_TIME:
					if(!DateTimeOffset.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset dt)) { return null; }
					return _Literal(IsDateOnly ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
			}
			return null;
		}
	}


	/// <summary>Gets why the definition cannot be written, NULL if it is valid; the text is localized.</summary>
	public string? Error
	{
		get { return _GetError(true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets why the definition cannot be written.</summary>
	/// <param name="checkDefault">Determines if the default value is checked; an unchanged default value of an existing column is
	///                            kept even if SQL cannot write it.</param>
	/// <returns>Returns the error, NULL if the definition is valid; the text is localized.</returns>
	internal string? _GetError(bool checkDefault)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return "sharepoint:column.error.name".LookUp("A column has no name."); }
		if(IsLocked) { return null; }

		if((Type == SharepointColumnType.TEXT) && (MaxLength is int n) && ((n < 1) || (n > _DEFAULT_MAX_LENGTH)))
		{
			return "sharepoint:column.error.length".LookUp("The maximum length of $NAME has to be between 1 and 255.", ("NAME", Name));
		}
		if((Type is SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE) && (Choices.Count == 0))
		{
			return "sharepoint:column.error.choices".LookUp("The column $NAME needs at least one choice.", ("NAME", Name));
		}
		if((Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP) && string.IsNullOrWhiteSpace(LookupList))
		{
			return "sharepoint:column.error.lookup".LookUp("The column $NAME needs a list.", ("NAME", Name));
		}
		if(checkDefault && (!string.IsNullOrEmpty(Default)) && (DefaultLiteral is null))
		{
			return "sharepoint:column.error.default".LookUp("The column $NAME cannot have the default value $VALUE.", ("NAME", Name), ("VALUE", Default));
		}
		return null;
	}


	/// <summary>Takes the ID of an existing column, so the definition describes it.</summary>
	/// <param name="column">Definition of the existing column.</param>
	internal void _Adopt(SharepointColumnDefinition column)
	{
		Id = column.Id;
		_LockReason = column._LockReason;
		_TypeName = column._TypeName;
	}


	/// <summary>Writes the definition as the Definition tab shows it: also locked columns and default values that cannot be
	///          written, each with a comment that says so.</summary>
	/// <returns>Returns the definition and the comment, for example <c>Total CALCULATED</c> and <c>cannot be created with SQL</c>;
	///          the comment is NULL if the definition can be executed.</returns>
	internal (string Sql, string? Note) _ToDefinition()
	{
		List<string> notes = [];
		if(_LockReason is not null) { notes.Add(_LockReason); }

		string? d = DefaultLiteral;
		if((d is null) && (!string.IsNullOrEmpty(Default)))
		{
			d = _Literal(Default);
			if(!IsLocked) { notes.Add("default cannot be written with SQL"); }
		}

		string sql = _Write(IsLocked ? TypeText.ToUpperInvariant() : TypeText, d);
		return (sql, ((notes.Count == 0) ? null : string.Join("; ", notes)));
	}


	/// <summary>Writes the column definition.</summary>
	/// <param name="type">Type.</param>
	/// <param name="defaultValue">Default value as a literal, NULL for none.</param>
	/// <returns>Returns <c>name type [options]</c>.</returns>
	private string _Write(string type, string? defaultValue)
	{
		StringBuilder rval = new(_Quote(Name) + " " + type);

		if(IsRequired) { rval.Append(" NOT NULL"); }
		if(defaultValue is not null) { rval.Append(" DEFAULT ").Append(defaultValue); }
		if(IsUnique) { rval.Append(" UNIQUE"); }
		else if(IsIndexed) { rval.Append(" INDEXED"); }
		if((!string.IsNullOrEmpty(DisplayName)) && (!string.Equals(DisplayName, Name, StringComparison.Ordinal))) { rval.Append(" DISPLAY ").Append(_Literal(DisplayName)); }
		if(!string.IsNullOrEmpty(Description)) { rval.Append(" DESCRIPTION ").Append(_Literal(Description)); }

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the column definition.</summary>
	/// <returns>Returns <c>name type [options]</c>; a default value that cannot be written is left out.</returns>
	public string ToSql()
	{
		return _Write(TypeText, DefaultLiteral);
	}


	/// <summary>Gets the changes of <c>ALTER TABLE … ALTER COLUMN</c> that change an existing column into this one.</summary>
	/// <param name="original">Definition of the existing column.</param>
	/// <returns>Returns the changes, for example <c>SET NOT NULL</c>; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetChanges(SharepointColumnDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);

		List<string> rval = [];
		if(IsRequired != original.IsRequired) { rval.Add(IsRequired ? "SET NOT NULL" : "DROP NOT NULL"); }
		if(!string.Equals(_Normalize(Default), _Normalize(original.Default), StringComparison.Ordinal))
		{
			rval.Add((DefaultLiteral is string d) ? ("SET DEFAULT " + d) : "DROP DEFAULT");
		}
		if(IsUnique != original.IsUnique) { rval.Add(IsUnique ? "SET UNIQUE" : "DROP UNIQUE"); }
		bool indexed = (IsIndexed || IsUnique), was = (original.IsIndexed || original.IsUnique);
		if((indexed != was) && (!IsUnique)) { rval.Add(indexed ? "SET INDEXED" : "DROP INDEXED"); }
		if(!string.Equals(_Normalize(DisplayName) ?? Name, _Normalize(original.DisplayName) ?? original.Name, StringComparison.Ordinal))
		{
			rval.Add("SET DISPLAY " + _Literal(_Normalize(DisplayName) ?? Name));
		}
		if(!string.Equals(_Normalize(Description), _Normalize(original.Description), StringComparison.Ordinal))
		{
			rval.Add("SET DESCRIPTION " + _Literal(Description ?? string.Empty));
		}
		if((Type is SharepointColumnType.CHOICE or SharepointColumnType.MULTI_CHOICE) && (!Choices.SequenceEqual(original.Choices, StringComparer.Ordinal)))
		{
			rval.Add("SET CHOICES (" + string.Join(", ", Choices.Select(_Literal)) + ")");
		}
		return rval;

		static string? _Normalize(string? text) => (string.IsNullOrEmpty(text) ? null : text);
	}


	/// <summary>Gets if an existing column has been changed in a way that SQL cannot do: name, type, length or lookup.</summary>
	/// <param name="original">Definition of the existing column.</param>
	/// <returns>Returns TRUE if the column cannot be changed into this one, otherwise returns FALSE.</returns>
	public bool IsRedefinedFrom(SharepointColumnDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);

		return ((!string.Equals(Name, original.Name, StringComparison.OrdinalIgnoreCase)) || (Type != original.Type) || (IsDateOnly != original.IsDateOnly) ||
				(MaxLength != original.MaxLength) || (!string.Equals(LookupList, original.LookupList, StringComparison.OrdinalIgnoreCase)) ||
				(!string.Equals(LookupColumn, original.LookupColumn, StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy; it has the ID of this definition, so it describes the same existing column.</returns>
	public SharepointColumnDefinition Clone()
	{
		SharepointColumnDefinition rval = (SharepointColumnDefinition) MemberwiseClone();
		rval.Choices = [.. Choices];

		return rval;
	}
}
