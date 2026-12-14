namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class is the base of the SQL Server object editors that edit a definition, such as
///          <see cref="SqlServerSequenceDefinition"/>.</summary>
/// <typeparam name="T">Type of the definition.</typeparam>
/// <remarks><para>The editor compares the input with the definition in the database and applies the statements of the
///          definition with <see cref="SqlServerDefinitions.ExecuteAsync"/>: each statement runs in its own batch, in the
///          database of the object. If a statement fails, the statements before it stay executed, so the definition is read
///          again from the database (by the new name, then by the old name). The next statements then start from what is
///          there.</para></remarks>
[SupportedOSPlatform("windows")]
internal abstract class _DefinitionEditor<T>: ICatalogObjectEditor where T: class
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kind of the object.</summary>
	private readonly CatalogKind _Kind;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private T? _Loaded = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected members                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	protected readonly ICatalog _Catalog;

	/// <summary>Item that holds the object, such as its folder, NULL if unknown.</summary>
	protected readonly ICatalogItem? _Parent;

	/// <summary>Database of the object, NULL for the database of the connection.</summary>
	protected readonly string? _Database;

	/// <summary>Definition in the database, NULL for a new object.</summary>
	protected T? _Original;

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	protected bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the SQL Server connection.</param>
	/// <param name="database">Database of the object, NULL for the database of the connection.</param>
	/// <param name="parent">Item that holds the object, such as its folder, NULL if unknown.</param>
	/// <param name="kind">Kind of the object.</param>
	/// <param name="original">Definition in the database, NULL for a new object.</param>
	protected _DefinitionEditor(ICatalog catalog, string? database, ICatalogItem? parent, CatalogKind kind, T? original)
	{
		_Catalog = catalog;
		_Database = database;
		_Parent = parent;
		_Kind = kind;
		_Original = original;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	protected abstract void _Fill(T definition);


	/// <summary>Gets the definition of the input.</summary>
	/// <param name="error">Error text of input that cannot be read, NULL if all input is valid.</param>
	/// <returns>Returns the definition.</returns>
	protected abstract T _GetDefinition(out string? error);


	/// <summary>Gets why a definition cannot be applied.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	protected abstract string? _GetError(T definition);


	/// <summary>Gets the statements of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the statements.</returns>
	protected abstract IReadOnlyList<string> _GetStatements(T definition);


	/// <summary>Reads a definition again from the database.</summary>
	/// <param name="definition">Definition with the schema and the name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the object does not exist.</returns>
	protected abstract Task<T?> _LoadAsync(T definition, CancellationToken cancellationToken);


	/// <summary>Gets the name of a definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the name.</returns>
	protected abstract string _GetName(T definition);


	/// <summary>Gets why a definition can only be viewed.</summary>
	/// <param name="definition">Definition in the database.</param>
	/// <returns>Returns the reason, NULL if the object can be changed.</returns>
	protected virtual string? _GetReadOnlyReason(T definition)
	{
		return null;
	}


	/// <summary>Is called when the definition has been read again after a failed change; <see cref="_Original"/> is the definition
	///          read again, the input stays as it was.</summary>
	protected virtual void _OnReloaded()
	{}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	protected void _OnInputChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}


	/// <summary>Reports the changes of input controls.</summary>
	/// <param name="controls">Text boxes, SQL editors, check boxes and combo boxes.</param>
	protected void _Watch(params Control[] controls)
	{
		foreach(Control i in controls)
		{
			switch(i)
			{
				case CheckBox c: c.CheckedChanged += _Input_Changed; break;
				case ComboBox c:
					c.SelectedIndexChanged += _Input_Changed;
					c.TextChanged += _Input_Changed;
					break;
				default: i.TextChanged += _Input_Changed; break;
			}
		}
	}


	/// <summary>Shows a definition, without reporting changes.</summary>
	/// <param name="definition">Definition.</param>
	protected void _Show(T definition)
	{
		_Filling = true;
		try { _Fill(definition); }
		finally { _Filling = false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get; protected set;
	} = string.Empty;


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get; protected set;
	} = [];


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return ((_Original is not null) && (_GetReadOnlyReason(_Original) is not null)); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			T definition = _GetDefinition(out string? error);
			return (error ?? _GetError(definition));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		T definition = _GetDefinition(out string? error);
		return ((IsReadOnly || (error is not null)) ? [] : _GetStatements(definition));
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed one by one in the database of the object; a leading <c>USE</c> is left out. Then the
	///          object is read again. If a statement fails, the object is read again before the error is passed on.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		T definition = _GetDefinition(out _);
		try
		{
			await SqlServerDefinitions.ExecuteAsync(_Catalog, _Database, statements, cancellationToken);
		}
		catch(Exception)
		{
			try
			{
				T? original = _Original;
				_Original = (await _LoadAsync(definition, CancellationToken.None) ?? ((original is null) ? null : await _LoadAsync(original, CancellationToken.None)));
				_OnReloaded();
			}
			catch(Exception) {}
			throw;
		}
		_Loaded = await _LoadAsync(definition, cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Loaded = null;
		_Show(_Original);
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public virtual CatalogCommandResult GetResult()
	{
		return new(true, _Parent, _Kind, ((_Original is null) ? null : _GetName(_Original)));
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}
}
