namespace Robbiblubber.Data.Databases;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes a bind variable: its name, its type, the text it has been entered with and its value.</summary>
/// <remarks><para>Names are written without a prefix; they start with a letter or <c>_</c> and continue with letters, digits and
///          <c>_</c>. They are compared ignoring case. A statement refers to a variable with any of the prefixes that apply, for
///          example <c>:id</c> or <c>@id</c>.</para>
///          <para>A variable is entered as text with a type (<see cref="Parse"/>), or set from a value, for example from a query
///          (<see cref="FromValue"/>); the type is then derived from the value. Instances are immutable.</para></remarks>
public sealed class SqlBindVariable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	/// <param name="type">Type.</param>
	/// <param name="text">Text.</param>
	/// <param name="value">Value.</param>
	private SqlBindVariable(string name, SqlBindType type, string text, object? value)
	{
		Name = name;
		Type = type;
		Text = text;
		Value = value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name, without a prefix.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the type.</summary>
	/// <remarks>A variable set from a value has the type of the value; <see cref="SqlBindType.AUTO"/> for values that are not text,
	///          numbers, blobs or NULL, for example dates of other databases.</remarks>
	public SqlBindType Type
	{
		get;
	}


	/// <summary>Gets the text: as entered, or the value written as text (numbers in invariant format, blobs in hexadecimal
	///          digits, an empty string for NULL).</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the value that is bound: NULL, a <see cref="string"/>, a <see cref="long"/>, a <see cref="double"/>, a
	///          <see cref="byte"/> array or, for a variable set from a value, that value.</summary>
	public object? Value
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a name is a valid name of a variable.</summary>
	/// <param name="name">Name, without a prefix.</param>
	/// <returns>Returns TRUE if the name is valid, otherwise FALSE.</returns>
	public static bool IsValidName(string? name)
	{
		if(string.IsNullOrEmpty(name) || ((!char.IsLetter(name[0])) && (name[0] != '_'))) { return false; }

		return name.All(m => (char.IsLetterOrDigit(m) || (m == '_')));
	}


	/// <summary>Creates a variable from a text and a type.</summary>
	/// <param name="name">Name, without a prefix.</param>
	/// <param name="type">Type.</param>
	/// <param name="text">Text; ignored for <see cref="SqlBindType.NULL"/>.</param>
	/// <returns>Returns the variable.</returns>
	/// <exception cref="ArgumentException">Thrown when the name is invalid.</exception>
	/// <exception cref="FormatException">Thrown when the text is not a value of the type.</exception>
	/// <remarks><see cref="SqlBindType.AUTO"/> takes <c>NULL</c> (any case) as NULL, a whole number as integer, a number with
	///          <c>.</c> or an exponent as real, a text in single quotes as that text (<c>''</c> for a quote), <c>X'…'</c> as
	///          blob and everything else as text, unchanged. <see cref="SqlBindType.BLOB"/> takes hexadecimal digits, with or
	///          without <c>X'…'</c>; whitespace is ignored.</remarks>
	public static SqlBindVariable Parse(string name, SqlBindType type, string? text)
	{
		_CheckName(name);
		text ??= string.Empty;

		return new(name, type, ((type == SqlBindType.NULL) ? string.Empty : text), _ParseValue(type, text));
	}


	/// <summary>Creates a variable from a value, for example a value read from a query.</summary>
	/// <param name="name">Name, without a prefix.</param>
	/// <param name="value">Value; <see cref="DBNull"/> is taken as NULL.</param>
	/// <returns>Returns the variable.</returns>
	/// <exception cref="ArgumentException">Thrown when the name is invalid.</exception>
	/// <remarks>Whole numbers are bound as <see cref="long"/>, <see cref="float"/> as <see cref="double"/>; other values are bound
	///          as they are, with the text of <see cref="object.ToString"/> if they cannot be converted to a text otherwise (like
	///          documents of MongoDB, whose <see cref="IConvertible"/> refuses it).</remarks>
	public static SqlBindVariable FromValue(string name, object? value)
	{
		_CheckName(name);

		switch(value)
		{
			case null:
			case DBNull:
				return new(name, SqlBindType.NULL, string.Empty, null);
			case string s:
				return new(name, SqlBindType.TEXT, s, s);
			case byte[] b:
				return new(name, SqlBindType.BLOB, Convert.ToHexString(b), b);
			case sbyte or byte or short or ushort or int or uint or long:
				long l = Convert.ToInt64(value, CultureInfo.InvariantCulture);
				return new(name, SqlBindType.INTEGER, l.ToString(CultureInfo.InvariantCulture), l);
			case float or double:
				double d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
				return new(name, SqlBindType.REAL, d.ToString("R", CultureInfo.InvariantCulture), d);
			case decimal m:
				return new(name, SqlBindType.REAL, m.ToString(CultureInfo.InvariantCulture), m);
			default:
				string text;
				try
				{
					text = (Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
				}
				catch(InvalidCastException) { text = (value.ToString() ?? string.Empty); }
				return new(name, SqlBindType.AUTO, text, value);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks a name.</summary>
	/// <param name="name">Name.</param>
	/// <exception cref="ArgumentException">Thrown when the name is invalid.</exception>
	private static void _CheckName(string name)
	{
		if(!IsValidName(name)) { throw new ArgumentException("databases:error.bind.name".LookUp("Invalid name of a bind variable: $name", ("name", name)), nameof(name)); }
	}


	/// <summary>Gets the value of a text.</summary>
	/// <param name="type">Type.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="FormatException">Thrown when the text is not a value of the type.</exception>
	private static object? _ParseValue(SqlBindType type, string text)
	{
		string t = text.Trim();

		switch(type)
		{
			case SqlBindType.NULL:
				return null;
			case SqlBindType.TEXT:
				return text;
			case SqlBindType.INTEGER:
				if(long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l)) { return l; }
				break;
			case SqlBindType.REAL:
				if(double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) { return d; }
				break;
			case SqlBindType.BLOB:
				if(_TryParseBlob(t, out byte[]? b)) { return b; }
				break;
			default:
				return _ParseAuto(text, t);
		}

		throw new FormatException("databases:error.bind.value".LookUp("\"$text\" is not a value of the type $type.", ("text", text), ("type", type)));
	}


	/// <summary>Gets the value of a text of the type <see cref="SqlBindType.AUTO"/>.</summary>
	/// <param name="text">Text.</param>
	/// <param name="t">Text, trimmed.</param>
	/// <returns>Returns the value.</returns>
	private static object? _ParseAuto(string text, string t)
	{
		if(string.Equals(t, "NULL", StringComparison.OrdinalIgnoreCase)) { return null; }
		if((t.Length > 0) && (char.IsAsciiDigit(t[0]) || (((t[0] == '-') || (t[0] == '+') || (t[0] == '.')) && (t.Length > 1))))
		{
			if(long.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l)) { return l; }
			if(double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && double.IsFinite(d)) { return d; }
		}
		if((t.Length >= 2) && (t[0] == '\'') && (t[^1] == '\'')) { return t[1..^1].Replace("''", "'"); }
		if((t.Length >= 3) && ((t[0] == 'X') || (t[0] == 'x')) && (t[1] == '\'') && (t[^1] == '\'') && _TryParseBlob(t, out byte[]? b)) { return b; }

		return text;
	}


	/// <summary>Reads hexadecimal digits, with or without <c>X'…'</c>.</summary>
	/// <param name="text">Text, trimmed.</param>
	/// <param name="value">Receives the bytes.</param>
	/// <returns>Returns TRUE if the text is a blob, otherwise FALSE.</returns>
	private static bool _TryParseBlob(string text, out byte[]? value)
	{
		value = null;
		if((text.Length >= 3) && ((text[0] == 'X') || (text[0] == 'x')) && (text[1] == '\'') && (text[^1] == '\'')) { text = text[2..^1]; }

		string hex = string.Concat(text.Where(m => !char.IsWhiteSpace(m)));
		if(((hex.Length % 2) != 0) || (!hex.All(char.IsAsciiHexDigit))) { return false; }

		value = Convert.FromHexString(hex);
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return $"{Name} = {((Value is null) ? "NULL" : Text)}";
	}
}
