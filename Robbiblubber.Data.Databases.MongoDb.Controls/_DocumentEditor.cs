namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using MongoDB.Bson;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the editor of whole documents (Edit Document… and New Document… in the context menu of an
///          edited result of a collection).</summary>
/// <remarks><para>The page "Document" holds the document in the shell syntax; <c>_id</c> cannot be changed, and a new document
///          without <c>_id</c> gets an ObjectId. The SQL page shows the <c>replaceOne</c> or <c>insertOne</c>, see
///          <see cref="MongoDbDocumentTarget"/>.</para>
///          <para>A document that has been changed in the meantime is not overwritten: Apply fails with a message, and "Reload"
///          shows the document as it is now. After a new document has been inserted, the editor edits it.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DocumentEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Document target.</summary>
	private readonly MongoDbDocumentTarget _Target;

	/// <summary>Interpreter the document is written with.</summary>
	private readonly ISqlInterpreter _Interpreter;

	/// <summary>Document text.</summary>
	private readonly SqlEditor _Text;

	/// <summary>"Reload" button.</summary>
	private readonly Button _ButtonReload = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary><c>_id</c> of a new document without one.</summary>
	private readonly ObjectId _NewId = ObjectId.GenerateNewId();

	/// <summary>Document as it was read or last written, NULL for a new document that has not been inserted.</summary>
	private BsonDocument? _Original;

	/// <summary>Determines if the editor has inserted the document.</summary>
	private bool _Inserted = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="target">Document target.</param>
	/// <param name="interpreter">Interpreter the document is written with.</param>
	/// <param name="original">Document as it was read, NULL for a new document.</param>
	/// <param name="context">Context of the dialog; it configures the editor.</param>
	internal _DocumentEditor(MongoDbDocumentTarget target, ISqlInterpreter interpreter, BsonDocument? original, CatalogCommandContext context)
	{
		_Target = target;
		_Interpreter = interpreter;
		_Original = original;
		_Text = _MongoDbEditors._CreateShellEditor(context);

		Title = ((original is null) ? "mongodb:document.title.new".LookUp("New Document: $name", ("name", target.QualifiedName))
									: "mongodb:document.title.edit".LookUp("Edit Document: $name, _id $id", ("name", target.QualifiedName),
																		   ("id", MongoDbLanguage.Instance.FormatLiteral(_MongoDbEditing.FromBson(original["_id"])))));

		CatalogEditorPage page = new("mongodb:document.page".LookUp("Document"));
		page.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(520, 0),
												Text = ((original is null) ? "mongodb:document.newhint".LookUp("Document in the shell syntax. Without _id it gets a new ObjectId.")
																		   : "mongodb:document.edithint".LookUp("Document in the shell syntax; _id cannot be changed. The document is replaced as a whole, unless it has been changed in the meantime.")) });
		page.AddFill(_Text);
		_ButtonReload.Text = "mongodb:document.reload".LookUp("&Reload");
		_ButtonReload.Visible = (original is not null);
		_ButtonReload.Click += async (s, e) => await _ReloadAsync();
		page.AddFooter(_ButtonReload);
		Pages = [page];

		_Text.Text = ((original is null) ? _GetTemplate() : target.Format(original));
		_Text.TextChanged += (s, e) => InputChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result for the rows of the result view, <see cref="SqlRowCommandResult.None"/> if nothing has been written.</summary>
	internal SqlRowCommandResult _RowResult
	{
		get; private set;
	} = SqlRowCommandResult.None;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text a new document starts with: the fields of the columns of the result, with <c>null</c>.</summary>
	/// <returns>Returns the text.</returns>
	private string _GetTemplate()
	{
		BsonDocument rval = new();
		foreach(SqlEditColumn i in _Target.Target.Columns)
		{
			if((i.BaseColumn is string name) && (name != "_id") && (!rval.Contains(name))) { rval.Add(name, BsonNull.Value); }
		}
		return _Target.Format(rval);
	}


	/// <summary>Parses the text.</summary>
	/// <param name="error">Returns the error text, NULL if the text is a valid document.</param>
	/// <returns>Returns the document, NULL if the text is invalid.</returns>
	private BsonDocument? _Parse(out string? error)
	{
		return _Target.Parse(_Text.Text, _Original, out error, _NewId);
	}


	/// <summary>Reads the document again and shows it; changes in the editor are lost.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _ReloadAsync()
	{
		if(_Original is null) { return; }

		_ButtonReload.Enabled = false;
		try
		{
			BsonDocument? current = await _Target.LoadAsync(_Interpreter, _Original["_id"]);
			if(current is null)
			{
				_ShowMessage(_ButtonReload, "mongodb:document.error.deleted".LookUp("The document has been deleted in the meantime."));
				return;
			}
			_Original = current;
			_Text.Text = _Target.Format(current);
		}
		catch(Exception ex) { _ShowMessage(_ButtonReload, ex.Message); }
		finally { _ButtonReload.Enabled = true; }
	}


	/// <summary>Shows a message box.</summary>
	/// <param name="control">Control in the window.</param>
	/// <param name="text">Text.</param>
	private void _ShowMessage(Control control, string text)
	{
		ThemedMessageBox.Show(control.FindForm(), text, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			_Parse(out string? rval);
			return rval;
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		if(_Parse(out _) is not BsonDocument document) { return []; }
		if(_Original is null) { return [_Target.GetInsertStatement(document)]; }

		return (document.Equals(_Original) ? [] : [_Target.GetReplaceStatement(_Original, document)]);
	}


	/// <inheritdoc/>
	/// <remarks>The statements are not used: the document is written with <see cref="MongoDbDocumentTarget"/>, which also checks
	///          that it has not been changed in the meantime.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		if(_Parse(out string? error) is not BsonDocument document) { throw new InvalidOperationException(error); }

		BsonDocument? current;
		if(_Original is null)
		{
			current = (await _Target.InsertAsync(_Interpreter, document, cancellationToken) ?? document);
			_Inserted = true;
		}
		else
		{
			(bool written, current) = await _Target.ReplaceAsync(_Interpreter, _Original, document, cancellationToken);
			if(current is null)
			{
				_RowResult = (_Inserted ? SqlRowCommandResult.None : SqlRowCommandResult.Refresh(null));
				throw new InvalidOperationException("mongodb:document.error.deleted".LookUp("The document has been deleted in the meantime."));
			}
			if(!written)
			{
				throw new InvalidOperationException("mongodb:document.error.conflict".LookUp("The document has been changed in the meantime and has not been overwritten. Reload shows it as it is now."));
			}
		}

		_Original = current;
		object?[] values = _Target.GetRowValues(current);
		_RowResult = (_Inserted ? SqlRowCommandResult.Add(values) : SqlRowCommandResult.Refresh(values));
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_ButtonReload.Visible = true;
		if((_Original is not null) && (_Parse(out _) is BsonDocument document) && document.Equals(_Original)) { return; }
		if(_Original is not null) { _Text.Text = _Target.Format(_Original); }
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return CatalogCommandResult.None;
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}
}
