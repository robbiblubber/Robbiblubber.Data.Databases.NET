namespace Robbiblubber.Data.Databases;

using System.Text;



/// <summary>This class describes a signature of a function: its parameters, its return type and what it does.</summary>
/// <remarks><para>A function with overloads has several signatures. Signatures are written in a short text format, one per
///          line:</para>
///          <code>
///          name(parameter, parameter, last...) -> TYPE | Description.
///          </code>
///          <para>A parameter ending in <c>...</c> is variadic. The return type and the description are optional. Empty lines and
///          lines starting with <c>#</c> are ignored. Overloads are listed with the fewest parameters first.</para>
///          <para>A function that is called without parentheses, for example <c>SYSDATE</c> in Oracle, is written without them:
///          <c>sysdate -> DATE | Description.</c> (<see cref="HasParentheses"/>).</para></remarks>
public sealed class SqlFunctionSignature
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Function name.</param>
	/// <param name="parameters">Parameters.</param>
	/// <param name="returnType">Return type, NULL if unknown.</param>
	/// <param name="description">Description, NULL if there is none.</param>
	/// <param name="hasParentheses">Determines if the function is called with parentheses; FALSE for functions without parameters
	///                              that are written without them, for example <c>SYSDATE</c>.</param>
	/// <exception cref="ArgumentException">Thrown when the name is NULL or empty.</exception>
	public SqlFunctionSignature(string name, IEnumerable<SqlFunctionParameter>? parameters = null, string? returnType = null, string? description = null,
								bool hasParentheses = true)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);

		Name = name;
		HasParentheses = hasParentheses;
		Parameters = (parameters ?? []).ToArray();
		ReturnType = (string.IsNullOrWhiteSpace(returnType) ? null : returnType);
		Description = (string.IsNullOrWhiteSpace(description) ? null : description);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets if the function is called with parentheses.</summary>
	/// <remarks>Functions without parentheses have no parameters, for example <c>SYSDATE</c> in Oracle.</remarks>
	public bool HasParentheses
	{
		get;
	}


	/// <summary>Gets the parameters.</summary>
	public IReadOnlyList<SqlFunctionParameter> Parameters
	{
		get;
	}


	/// <summary>Gets the return type, NULL if it is unknown.</summary>
	public string? ReturnType
	{
		get;
	}


	/// <summary>Gets the description, NULL if there is none.</summary>
	public string? Description
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads signatures in the text format.</summary>
	/// <param name="text">Text with one signature per line.</param>
	/// <returns>Returns the signatures in their order.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the text is NULL.</exception>
	/// <exception cref="FormatException">Thrown when a line is not a signature.</exception>
	public static IReadOnlyList<SqlFunctionSignature> Parse(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<SqlFunctionSignature> rval = [];
		foreach(string i in text.Split('\n'))
		{
			string line = i.Trim();
			if((line.Length == 0) || line.StartsWith('#')) { continue; }

			rval.Add(_ParseLine(line));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a signature.</summary>
	/// <param name="line">Line.</param>
	/// <returns>Returns the signature.</returns>
	/// <exception cref="FormatException">Thrown when the line is not a signature.</exception>
	private static SqlFunctionSignature _ParseLine(string line)
	{
		int open = line.IndexOf('(');
		int stop = line.IndexOfAny(['-', '|']);
		bool parentheses = ((open >= 0) && ((stop < 0) || (open < stop)));
		int close = (parentheses ? line.IndexOf(')', open) : -1);

		if(!parentheses)
		{
			open = ((stop < 0) ? line.Length : stop);
			close = (open - 1);
			if(line[..open].Trim().Length == 0) { throw new FormatException("Invalid signature \"" + line + "\"."); }
		}
		else if((open < 1) || (close < 0)) { throw new FormatException("Invalid signature \"" + line + "\"."); }

		string name = line[..open].Trim();
		if(name.Any(char.IsWhiteSpace)) { throw new FormatException("Invalid signature \"" + line + "\"."); }
		string rest = line[(close + 1)..];
		string? description = null;
		string? returnType = null;

		int bar = rest.IndexOf('|');
		if(bar >= 0)
		{
			description = rest[(bar + 1)..].Trim();
			rest = rest[..bar];
		}

		rest = rest.Trim();
		if(rest.StartsWith("->", StringComparison.Ordinal)) { returnType = rest[2..].Trim(); }
		else if(rest.Length > 0) { throw new FormatException("Invalid signature \"" + line + "\"."); }

		List<SqlFunctionParameter> parameters = [];
		if(!parentheses) { return new(name, parameters, returnType, description, false); }

		foreach(string i in line[(open + 1)..close].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			bool variadic = i.EndsWith("...", StringComparison.Ordinal);
			parameters.Add(new(variadic ? i[..^3].Trim() : i, variadic));
		}
		return new(name, parameters, returnType, description);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the signature, for example <c>substr(string, start, length) -> TEXT</c> or <c>sysdate -> DATE</c>.</returns>
	public override string ToString()
	{
		StringBuilder rval = new(Name);

		if(HasParentheses) { rval.Append('(').AppendJoin(", ", Parameters.Select(m => m.Label)).Append(')'); }
		if(ReturnType is not null) { rval.Append(" -> ").Append(ReturnType); }

		return rval.ToString();
	}
}
