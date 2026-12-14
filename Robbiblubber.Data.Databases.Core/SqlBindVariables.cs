namespace Robbiblubber.Data.Databases;



/// <summary>This class implements a set of bind variables, for example the variables of a SQL window that all its interpreters
///          share.</summary>
/// <remarks><para>Names are compared ignoring case. The set can be used on any thread; <see cref="Changed"/> is raised on the
///          thread that has changed it.</para>
///          <para><see cref="Prefixes"/> selects the prefixes that refer to the variables, among those that the language
///          allows (<see cref="ISqlLanguage.BindPrefixes"/>).</para></remarks>
public sealed class SqlBindVariables
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Variables by name.</summary>
	private readonly Dictionary<string, SqlBindVariable> _Variables = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Lock.</summary>
	private readonly object _Lock = new();

	/// <summary>Prefixes, NULL for the default prefixes of the language.</summary>
	private volatile string? _Prefixes = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a variable or the prefixes have changed.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the prefixes that refer to the variables, for example <c>":@"</c>; NULL for the default prefixes of
	///          the language (<see cref="ISqlLanguage.DefaultBindPrefixes"/>).</summary>
	/// <remarks>Prefixes that the language does not allow are ignored (<see cref="GetPrefixes"/>).</remarks>
	public string? Prefixes
	{
		get { return _Prefixes; }
		set
		{
			if(value == _Prefixes) return;

			_Prefixes = value;
			_OnChanged();
		}
	}


	/// <summary>Gets the number of variables.</summary>
	public int Count
	{
		get { lock(_Lock) { return _Variables.Count; } }
	}


	/// <summary>Gets a variable.</summary>
	/// <param name="name">Name, without a prefix.</param>
	/// <returns>Returns the variable, NULL if it is not set.</returns>
	public SqlBindVariable? this[string name]
	{
		get
		{
			ArgumentNullException.ThrowIfNull(name);
			lock(_Lock) { return (_Variables.TryGetValue(name, out SqlBindVariable? rval) ? rval : null); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefixes that refer to the variables for a language.</summary>
	/// <param name="language">Language.</param>
	/// <returns>Returns the prefixes of <see cref="Prefixes"/> that the language allows, or its default prefixes.</returns>
	public string GetPrefixes(ISqlLanguage language)
	{
		ArgumentNullException.ThrowIfNull(language);

		string? prefixes = _Prefixes;
		if(prefixes is null) { return language.DefaultBindPrefixes; }

		return string.Concat(prefixes.Distinct().Where(m => language.BindPrefixes.Contains(m)));
	}


	/// <summary>Gets if a variable is set.</summary>
	/// <param name="name">Name, without a prefix.</param>
	/// <returns>Returns TRUE if the variable is set, otherwise FALSE.</returns>
	public bool Contains(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		lock(_Lock) { return _Variables.ContainsKey(name); }
	}


	/// <summary>Sets variables, replacing variables with the same names.</summary>
	/// <param name="variables">Variables.</param>
	public void Set(params SqlBindVariable[] variables)
	{
		Set((IEnumerable<SqlBindVariable>) variables);
	}


	/// <summary>Sets variables, replacing variables with the same names.</summary>
	/// <param name="variables">Variables.</param>
	public void Set(IEnumerable<SqlBindVariable> variables)
	{
		ArgumentNullException.ThrowIfNull(variables);

		bool changed = false;
		lock(_Lock)
		{
			foreach(SqlBindVariable i in variables)
			{
				ArgumentNullException.ThrowIfNull(i);

				if(_Variables.TryGetValue(i.Name, out SqlBindVariable? old)) { _Variables.Remove(old.Name); }
				_Variables.Add(i.Name, i);
				changed = true;
			}
		}
		if(changed) { _OnChanged(); }
	}


	/// <summary>Removes variables.</summary>
	/// <param name="names">Names, without prefixes.</param>
	/// <returns>Returns the number of variables removed.</returns>
	public int Remove(params string[] names)
	{
		return Remove((IEnumerable<string>) names);
	}


	/// <summary>Removes variables.</summary>
	/// <param name="names">Names, without prefixes.</param>
	/// <returns>Returns the number of variables removed.</returns>
	public int Remove(IEnumerable<string> names)
	{
		ArgumentNullException.ThrowIfNull(names);

		int rval = 0;
		lock(_Lock)
		{
			foreach(string i in names)
			{
				if(_Variables.Remove(i)) { rval++; }
			}
		}
		if(rval > 0) { _OnChanged(); }
		return rval;
	}


	/// <summary>Removes all variables.</summary>
	public void Clear()
	{
		lock(_Lock)
		{
			if(_Variables.Count == 0) return;
			_Variables.Clear();
		}
		_OnChanged();
	}


	/// <summary>Gets the variables.</summary>
	/// <returns>Returns the variables, sorted by name.</returns>
	public IReadOnlyList<SqlBindVariable> ToList()
	{
		lock(_Lock) { return _Variables.Values.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	private void _OnChanged()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}
}
