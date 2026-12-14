namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows a message of the chat: a heading with the sender, then the text and code blocks of the message.</summary>
/// <remarks><para>A view either shows a message (<see cref="_Entry"/>) or a notice of rqoon, for example an error; notices are
///          not part of the chat and are not saved.</para>
///          <para>Messages are separated by a line. The heading names the sender: "Joey" in the accent color, "You" in the text
///          color; questions of the user have a bar in the accent color on their left, notices are gray. The heading, the line
///          and the bar are painted with the colors of the theme.</para>
///          <para>A notice can have a link below its text (<see cref="_Link"/>), for example to ask Joey about an error.</para>
///          <para>While an answer is received, <see cref="_Render"/> updates the blocks that have changed. The view takes the
///          height of its blocks and raises <see cref="_HeightChanged"/>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _MessageView: Panel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Space above the heading, below the separator line.</summary>
	private const int _TOP = 10;

	/// <summary>Indentation of the content of questions, right of the bar.</summary>
	private const int _INDENT = 12;

	/// <summary>Width of the bar of questions.</summary>
	private const int _BAR_WIDTH = 3;

	/// <summary>Space between blocks.</summary>
	private const int _SPACING = 6;

	/// <summary>Space below the message.</summary>
	private const int _BOTTOM = 10;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Status, for example "Stopped".</summary>
	private readonly Label _LabelStatus = new() { AutoSize = false, Margin = new Padding(0), Visible = false };

	/// <summary>Link of a notice, for example "Ask Joey about this error".</summary>
	private readonly LinkLabel _LinkAction = new() { AutoSize = true, Margin = new Padding(0), Visible = false, TabStop = true };

	/// <summary>Links of documentation: copy as Markdown, save.</summary>
	private readonly FlowLayoutPanel _DocumentLinks = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0),
															  Padding = new Padding(0, 2, 0, 2), Visible = false };

	/// <summary>Context menu of a message.</summary>
	private readonly ContextMenuStrip _Menu = new();

	/// <summary>Menu item "Copy".</summary>
	private readonly ToolStripMenuItem _MenuCopy = new();

	/// <summary>Blocks.</summary>
	private readonly List<Control> _Blocks = [];

	/// <summary>SQL language for the code blocks.</summary>
	private readonly ISqlLanguage? _Language;

	/// <summary>Text of a notice, NULL for a message.</summary>
	private readonly string? _Notice;

	/// <summary>Determines if the text is Markdown with code blocks; the text of a plain notice is shown as it is.</summary>
	private readonly bool _Formatted;

	/// <summary>Heading.</summary>
	private readonly string _Heading;

	/// <summary>Font of the heading.</summary>
	private Font _HeadingFont;

	/// <summary>Determines if arranging is put off (<see cref="_BeginUpdate"/>).</summary>
	private bool _Updating = false;

	/// <summary>Determines if the blocks are being arranged.</summary>
	private bool _Arranging = false;

	/// <summary>Determines if the blocks are arranged again, because a height has changed while they have been arranged.</summary>
	private bool _Rearrange = false;

	/// <summary>Determines if the message is complete.</summary>
	private bool _CompleteValue = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a view for a message.</summary>
	/// <param name="entry">Message.</param>
	/// <param name="language">SQL language for the code blocks, NULL if not connected.</param>
	internal _MessageView(_ChatEntry entry, ISqlLanguage? language): this(entry, null, language, true)
	{}


	/// <summary>Creates a view for a notice.</summary>
	/// <param name="notice">Text of the notice.</param>
	internal _MessageView(string notice): this(null, notice, null, false)
	{}


	/// <summary>Creates a view for a notice in Markdown, for example with a SQL block.</summary>
	/// <param name="notice">Text of the notice.</param>
	/// <param name="language">SQL language of the SQL blocks.</param>
	internal _MessageView(string notice, ISqlLanguage? language): this(null, notice, language, true)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="entry">Message, NULL for a notice.</param>
	/// <param name="notice">Text of a notice, NULL for a message.</param>
	/// <param name="language">SQL language.</param>
	/// <param name="formatted">Determines if the text is Markdown with code blocks.</param>
	private _MessageView(_ChatEntry? entry, string? notice, ISqlLanguage? language, bool formatted): base()
	{
		_Entry = entry;
		_Notice = notice;
		_Language = language;
		_Formatted = formatted;
		Margin = new Padding(0);
		Padding = new Padding(0);
		DoubleBuffered = true;
		ResizeRedraw = true;

		_Heading = ((entry is null) ? "dbai:chat.notice".LookUp("rqoon") : (entry._IsUser ? "dbai:chat.you".LookUp("You") : "dbai:panel".LookUp("Joey")));
		_HeadingFont = new Font(Font, FontStyle.Bold);
		_LabelStatus.Font = new Font(Font, FontStyle.Italic);
		_LabelStatus.Height = (_LabelStatus.Font.Height + 4);

		Controls.Add(_LabelStatus);
		Controls.Add(_LinkAction);
		_LinkAction.LinkClicked += (s, e) => _LinkClicked?.Invoke(this, EventArgs.Empty);

		if(entry is not null)
		{
			_MenuCopy.Text = "dbai:message.copy".LookUp("&Copy");
			_MenuCopy.Click += (s, e) => _Raise(_CodeAction.COPY, _Menu.SourceControl switch
			{
				_TextBlock t => t.SelectedText,
				_TableBlock b => b._TabText,
				_ => string.Empty
			});
			_Menu.Items.Add(_MenuCopy);
			_Menu.Items.Add(new ToolStripSeparator());
			_Menu.Items.Add("dbai:message.copytext".LookUp("Copy &Message"), null, (s, e) => _Raise(_CodeAction.COPY_TEXT, _GetPlainText()));
			_Menu.Items.Add("dbai:message.copymarkdown".LookUp("Copy as Mark&down"), null, (s, e) => _Raise(_CodeAction.COPY_MARKDOWN, entry._Text));
			_Menu.Items.Add("dbai:message.save".LookUp("&Save as…"), null, (s, e) => _Raise(_CodeAction.SAVE, entry._Text));
			_Menu.Items.Add("dbai:message.remember".LookUp("&Remember…"), null, (s, e) => _RaiseConversation(_CodeAction.REMEMBER));
			_Menu.Items.Add(new ToolStripSeparator());
			_Menu.Items.Add("dbai:message.copyconversation".LookUp("Copy C&onversation"), null, (s, e) => _RaiseConversation(_CodeAction.COPY_CONVERSATION));
			_Menu.Items.Add("dbai:message.copyconversationfrom".LookUp("Copy Conversation from &Here"), null,
							(s, e) => _RaiseConversation(_CodeAction.COPY_CONVERSATION_FROM));
			_Menu.Items.Add("dbai:message.saveconversation".LookUp("Save Con&versation…"), null, (s, e) => _RaiseConversation(_CodeAction.SAVE_CONVERSATION));
			_Menu.Opening += _Menu_Opening;
			ContextMenuStrip = _Menu;
		}
		if((entry is not null) && entry._IsDocument)
		{
			_AddDocumentLink("dbai:message.copymarkdownlink".LookUp("Copy Markdown"), () => _Raise(_CodeAction.COPY_MARKDOWN, entry._Text));
			_AddDocumentLink("dbai:message.savelink".LookUp("Save…"), () => _Raise(_CodeAction.SAVE, entry._Text));
			Controls.Add(_DocumentLinks);
		}
		_Render();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a link of a code block has been clicked.</summary>
	internal event EventHandler<_CodeActionEventArgs>? _ActionClicked;


	/// <summary>Occurs when the height has been changed.</summary>
	internal event EventHandler? _HeightChanged;


	/// <summary>Occurs when the link of the notice has been clicked (<see cref="_Link"/>).</summary>
	internal event EventHandler? _LinkClicked;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the message, NULL for a notice.</summary>
	internal _ChatEntry? _Entry
	{
		get;
	}


	/// <summary>Gets or sets the status shown below the message, NULL for none.</summary>
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string? _Status
	{
		get { return (_LabelStatus.Visible ? _LabelStatus.Text : null); }
		set
		{
			_LabelStatus.Text = (value ?? string.Empty);
			_LabelStatus.Visible = (value is not null);
			_Arrange();
		}
	}


	/// <summary>Gets or sets the text of the link shown below the text, NULL for none; a click raises
	///          <see cref="_LinkClicked"/>.</summary>
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string? _Link
	{
		get { return (_LinkAction.Visible ? _LinkAction.Text : null); }
		set
		{
			_LinkAction.Text = (value ?? string.Empty);
			_LinkAction.Visible = (value is not null);
			_Arrange();
		}
	}


	/// <summary>Gets or sets if the message is complete; the links of documentation are shown only then.</summary>
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _Complete
	{
		get { return _CompleteValue; }
		set
		{
			_CompleteValue = value;
			_Arrange();
		}
	}


	/// <summary>Gets the code blocks.</summary>
	internal IEnumerable<_CodeBlock> _CodeBlocks
	{
		get { return _Blocks.OfType<_CodeBlock>(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the view shows a question of the user.</summary>
	private bool _IsQuestion
	{
		get { return (_Entry?._IsUser ?? false); }
	}


	/// <summary>Gets the left edge of the content.</summary>
	private int _Left
	{
		get { return (_IsQuestion ? _INDENT : 0); }
	}


	/// <summary>Gets the height of the heading.</summary>
	private int _HeadingHeight
	{
		get { return (_HeadingFont.Height + 4); }
	}


	/// <summary>Gets if a separator line is drawn above the view: for all views but the first.</summary>
	private bool _HasSeparator
	{
		get { return ((Parent is not null) && (Parent.Controls.GetChildIndex(this, false) > 0)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the current text of the message; blocks that have not changed are kept.</summary>
	internal void _Render()
	{
		string text = (_Entry?._Text ?? _Notice ?? string.Empty);
		IReadOnlyList<_Markdown._Block> blocks = (_Formatted ? _Markdown._Split(text) : [new _Markdown._Block(false, text, string.Empty, true)]);
		bool all = ((_Entry is not null) && (!_Entry._IsUser));

		SuspendLayout();
		try
		{
			for(int i = 0; i < blocks.Count; i++)
			{
				_Markdown._Block block = blocks[i];
				Control? current = ((i < _Blocks.Count) ? _Blocks[i] : null);

				if(block._IsCode)
				{
					bool actions = (all && (!_Entry!._IsDocument) && _Markdown._IsSql(block));
					if((current is not _CodeBlock code) || (code._HasAllActions != actions))
					{
						code = new _CodeBlock((_Markdown._IsSql(block) ? _Language : null), actions);
						code._ActionClicked += (s, e) => _ActionClicked?.Invoke(this, e);
						_SetBlock(i, code);
					}
					code._SetCode(block._Text, block._IsComplete);
				}
				else if(block._IsTable)
				{
					if(current is not _TableBlock table)
					{
						table = new _TableBlock();
						if(_Entry is not null) { table.ContextMenuStrip = _Menu; }
						_SetBlock(i, table);
					}
					table._SetText(block._Text);
				}
				else
				{
					if(current is not _TextBlock t)
					{
						t = new _TextBlock();
						if(_Entry is not null) { t.ContextMenuStrip = _Menu; }
						_SetBlock(i, t);
					}
					t._SetText(block._Text);
				}
			}

			while(_Blocks.Count > blocks.Count)
			{
				Control last = _Blocks[^1];
				_Blocks.RemoveAt(_Blocks.Count - 1);
				Controls.Remove(last);
				last.Dispose();
			}
		}
		finally { ResumeLayout(false); }
		_Arrange();
	}



	/// <summary>Puts off arranging the blocks until <see cref="_EndUpdate"/>, for example while the font changes.</summary>
	internal void _BeginUpdate()
	{
		_Updating = true;
	}


	/// <summary>Arranges the blocks after <see cref="_BeginUpdate"/>.</summary>
	internal void _EndUpdate()
	{
		_Updating = false;
		_Arrange();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises <see cref="_ActionClicked"/> for the message.</summary>
	/// <param name="action">Action.</param>
	/// <param name="text">Text the action works on.</param>
	private void _Raise(_CodeAction action, string text)
	{
		if(text.Length > 0) { _ActionClicked?.Invoke(this, new _CodeActionEventArgs(action, text)); }
	}


	/// <summary>Raises the event for an action on the conversation; the chat panel gets the messages itself.</summary>
	/// <param name="action">Action.</param>
	private void _RaiseConversation(_CodeAction action)
	{
		_ActionClicked?.Invoke(this, new _CodeActionEventArgs(action, string.Empty));
	}


	/// <summary>Adds a link of documentation.</summary>
	/// <param name="text">Text.</param>
	/// <param name="action">Action.</param>
	private void _AddDocumentLink(string text, Action action)
	{
		LinkLabel link = new() { Text = text, AutoSize = true, Margin = new Padding(0, 0, 12, 0), TabStop = true };
		link.LinkClicked += (s, e) => action();
		_DocumentLinks.Controls.Add(link);
	}


	/// <summary>Gets the text of the message as it is shown.</summary>
	/// <returns>Returns the text blocks without formatting and the code of the code blocks, separated by blank lines.</returns>
	private string _GetPlainText()
	{
		return string.Join(Environment.NewLine + Environment.NewLine, _Blocks.Select(m => ((m is _CodeBlock c) ? c._Code : m.Text).Replace("\r\n", "\n").Replace("\n", Environment.NewLine).TrimEnd()));
	}


	/// <summary>Sets a block at a position, replacing the block there.</summary>
	/// <param name="index">Position.</param>
	/// <param name="block">Block.</param>
	private void _SetBlock(int index, Control block)
	{
		if(block is _TextBlock t) { t._HeightChanged += _Block_HeightChanged; }
		if(block is _CodeBlock c) { c._HeightChanged += _Block_HeightChanged; }
		if(block is _TableBlock b) { b._HeightChanged += _Block_HeightChanged; }
		block.Width = Math.Max(10, (ClientSize.Width - _Left));

		if(index < _Blocks.Count)
		{
			Control old = _Blocks[index];
			Controls.Remove(old);
			old.Dispose();
			_Blocks[index] = block;
		}
		else { _Blocks.Add(block); }
		Controls.Add(block);
	}


	/// <summary>Places the blocks and the status below the heading and takes their height.</summary>
	/// <remarks>A block that gets a new width can change its height while the blocks are arranged; then they are arranged once
	///          more instead of every time.</remarks>
	private void _Arrange()
	{
		if(_Updating) return;
		if(_Arranging)
		{
			_Rearrange = true;
			return;
		}

		int y;
		_Arranging = true;
		try
		{
			int passes = 0;
			do
			{
				_Rearrange = false;
				y = _Place();
			}
			while(_Rearrange && (++passes < 3));
		}
		finally { _Arranging = false; }

		if(Height != y)
		{
			Height = y;
			_HeightChanged?.Invoke(this, EventArgs.Empty);
		}
		Invalidate();
	}


	/// <summary>Places the blocks, the status and the link; a block that has moved is drawn again, so that nothing of its old
	///          place is left.</summary>
	/// <returns>Returns the height they need.</returns>
	private int _Place()
	{
		int left = _Left;
		int width = Math.Max(10, (ClientSize.Width - left));
		int rval = (_TOP + _HeadingHeight);

		foreach(Control i in _Blocks)
		{
			Rectangle bounds = i.Bounds;
			i.SetBounds(left, rval, width, i.Height);
			if(i.Bounds != bounds) { i.Invalidate(true); }
			rval += (i.Height + _SPACING);
		}
		bool links = ((_Entry?._IsDocument ?? false) && _CompleteValue && (_Blocks.Count > 0));
		if(_DocumentLinks.Visible != links) { _DocumentLinks.Visible = links; }
		if(links)
		{
			_DocumentLinks.MaximumSize = new Size(width, 0);
			_DocumentLinks.Location = new Point(left, rval);
			rval += (_DocumentLinks.PreferredSize.Height + _SPACING);
		}
		if(_LabelStatus.Visible)
		{
			_LabelStatus.SetBounds(left, rval, width, _LabelStatus.Height);
			rval += _LabelStatus.Height;
		}
		if(_LinkAction.Visible)
		{
			_LinkAction.Location = new Point(left, rval);
			rval += (_LinkAction.PreferredHeight + 2);
		}
		return (rval + _BOTTOM);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Panel                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);

		int width = Math.Max(10, (ClientSize.Width - _Left));
		if(_Blocks.Any(m => m.Width != width)) { _Arrange(); }
	}


	/// <inheritdoc/>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);

		Theme theme = ThemeManager.GetTheme(this);
		if(_HasSeparator)
		{
			using Pen line = new(theme[ThemeColor.SEPARATOR]);
			e.Graphics.DrawLine(line, 0, 0, ClientSize.Width, 0);
		}

		Color heading = ((_Entry is null) ? theme[ThemeColor.GRAY_TEXT] : (_IsQuestion ? ForeColor : theme[ThemeColor.ACCENT]));
		TextRenderer.DrawText(e.Graphics, _Heading, _HeadingFont, new Rectangle(_Left, _TOP, Math.Max(10, (ClientSize.Width - _Left)), _HeadingHeight), heading,
							  TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

		if(_IsQuestion)
		{
			using SolidBrush bar = new(theme[ThemeColor.ACCENT]);
			e.Graphics.FillRectangle(bar, 0, _TOP, _BAR_WIDTH, Math.Max(0, (ClientSize.Height - _TOP - _BOTTOM)));
		}
	}


	/// <inheritdoc/>
	/// <remarks>The heading and the status take the new font, for example when the chat is zoomed.</remarks>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);

		Font heading = _HeadingFont;
		_HeadingFont = new Font(Font, FontStyle.Bold);
		heading.Dispose();
		_LabelStatus.Font = new Font(Font, FontStyle.Italic);
		_LabelStatus.Height = (_LabelStatus.Font.Height + 4);
		_Arrange();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_HeadingFont.Dispose();
			_Menu.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables "Copy" when text is selected in the text block the menu has been opened on, or when it has been opened on a
	///          table; then "Copy Table" copies it with tabs between the cells.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Menu_Opening(object? sender, CancelEventArgs e)
	{
		bool table = (_Menu.SourceControl is _TableBlock);
		_MenuCopy.Text = (table ? "dbai:message.copytable".LookUp("Copy &Table") : "dbai:message.copy".LookUp("&Copy"));
		_MenuCopy.Enabled = (table || ((_Menu.SourceControl is _TextBlock t) && (t.SelectionLength > 0)));
	}


	/// <summary>Arranges the blocks when the height of a block has been changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Block_HeightChanged(object? sender, EventArgs e)
	{
		_Arrange();
	}
}
