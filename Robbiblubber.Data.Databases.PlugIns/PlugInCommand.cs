namespace Robbiblubber.Data.Databases.PlugIns;

using System.Reflection;

using Robbiblubber.Localization;



/// <summary>This class represents a command that a plug-in adds to a menu of the application.</summary>
/// <remarks><para>The application asks <see cref="IsVisible"/> and <see cref="IsEnabled"/> when the menu is opened, and again
///          before it executes the command, also for its shortcut. Errors in these functions hide or disable the command; errors
///          in <see cref="ExecuteAsync"/> are shown.</para>
///          <para>A shortcut that the application or another plug-in uses already is ignored; the plug-in list shows a warning.</para>
///          <para>Images are given as file data (PNG), so that plug-ins do not depend on Windows; an image that cannot be read is
///          ignored, the plug-in list shows a warning.</para></remarks>
public sealed class PlugInCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that does nothing, for submenus.</summary>
	private static readonly Func<IPlugInContext, Task> _NONE = (m => Task.CompletedTask);

	/// <summary>Function that executes the command.</summary>
	private readonly Func<IPlugInContext, Task> _Execute;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Menu text, with <c>&amp;</c> before the mnemonic; the default text if <see cref="Symbol"/> is set.</param>
	/// <param name="execute">Function that executes the command.</param>
	public PlugInCommand(string text, Func<IPlugInContext, Task> execute)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		ArgumentNullException.ThrowIfNull(execute);

		DefaultText = text;
		_Execute = execute;
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Menu text, with <c>&amp;</c> before the mnemonic; the default text if <see cref="Symbol"/> is set.</param>
	/// <param name="execute">Action that executes the command.</param>
	public PlugInCommand(string text, Action<IPlugInContext> execute): this(text, _Wrap(execute))
	{}


	/// <summary>Creates a new instance of this class: a submenu with commands.</summary>
	/// <param name="text">Menu text, with <c>&amp;</c> before the mnemonic; the default text if <see cref="Symbol"/> is set.</param>
	/// <param name="items">Commands of the submenu.</param>
	/// <exception cref="ArgumentException">Thrown when there are no commands.</exception>
	public PlugInCommand(string text, params PlugInCommand[] items): this(text, _NONE)
	{
		ArgumentNullException.ThrowIfNull(items);
		if(items.Any(m => m is null)) { throw new ArgumentNullException(nameof(items)); }
		if(items.Length == 0) { throw new ArgumentException("A submenu needs at least one command.", nameof(items)); }

		Items = items.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the menu text given to the constructor.</summary>
	public string DefaultText
	{
		get;
	}


	/// <summary>Gets or sets the localization symbol of the menu text, for example <c>prefix:menu.command</c>, NULL to use
	///          <see cref="DefaultText"/>.</summary>
	/// <remarks>The application looks up the text again when the language changes.</remarks>
	public string? Symbol
	{
		get; init;
	}


	/// <summary>Gets the menu text in the current language, with <c>&amp;</c> before the mnemonic.</summary>
	public string Text
	{
		get { return ((Symbol is null) ? DefaultText : Symbol.LookUp(DefaultText)); }
	}


	/// <summary>Gets the commands of the submenu, an empty list if the command is not a submenu.</summary>
	public IReadOnlyList<PlugInCommand> Items
	{
		get;
	} = [];


	/// <summary>Gets if the command is a submenu.</summary>
	public bool IsSubmenu
	{
		get { return (Items.Count > 0); }
	}


	/// <summary>Gets or sets the shortcut, for example <c>Ctrl+Shift+G</c>, NULL for none.</summary>
	/// <remarks>Modifiers are <c>Ctrl</c>, <c>Shift</c> and <c>Alt</c>; keys are named as in Windows Forms (<c>A</c>, <c>F7</c>,
	///          <c>Insert</c>, ...). rqoon does not show shortcuts with Ctrl+Shift or Ctrl+Alt in the menu. Submenus have no
	///          shortcut.</remarks>
	public string? Shortcut
	{
		get; init;
	}


	/// <summary>Gets or sets the function that determines if the command is shown, NULL to show it always.</summary>
	public Func<IPlugInContext, bool>? Visible
	{
		get; init;
	}


	/// <summary>Gets or sets the function that determines if the command is enabled, NULL to enable it always.</summary>
	public Func<IPlugInContext, bool>? Enabled
	{
		get; init;
	}


	/// <summary>Gets or sets the image of the menu item, NULL for none.</summary>
	/// <remarks>The data of an image file, preferably PNG with 16 × 16 pixels; larger images are scaled to the menu. Submenus can
	///          have images too. See <see cref="LoadImage"/> for embedded resources.</remarks>
	public byte[]? Image
	{
		get; init;
	}


	/// <summary>Gets or sets the image of the menu item in dark themes, NULL to show <see cref="Image"/> with lightened
	///          outlines.</summary>
	public byte[]? DarkImage
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Wraps an action into a function.</summary>
	/// <param name="execute">Action.</param>
	/// <returns>Returns the function.</returns>
	private static Func<IPlugInContext, Task> _Wrap(Action<IPlugInContext> execute)
	{
		ArgumentNullException.ThrowIfNull(execute);
		return (m => { execute(m); return Task.CompletedTask; });
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads an image from an embedded resource.</summary>
	/// <param name="assembly">Assembly that contains the resource.</param>
	/// <param name="name">Name of the resource, either the full name or its end after a dot, for example
	///                    <c>Resources.joey.png</c> for <c>Robbiblubber.Data.Databases.PlugIns.AiAssistant.Resources.joey.png</c>.</param>
	/// <returns>Returns the data of the image.</returns>
	/// <exception cref="ArgumentException">Thrown when the assembly has no such resource or more than one.</exception>
	/// <example><code>
	/// new PlugInCommand("&amp;Joey", items)
	/// {
	///     Image = PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources.joey.png"),
	///     DarkImage = PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources.joey_dark.png")
	/// };
	/// </code></example>
	public static byte[] LoadImage(Assembly assembly, string name)
	{
		ArgumentNullException.ThrowIfNull(assembly);
		ArgumentException.ThrowIfNullOrWhiteSpace(name);

		string[] found = assembly.GetManifestResourceNames()
								 .Where(m => (m == name) || m.EndsWith("." + name, StringComparison.Ordinal))
								 .ToArray();
		if(found.Length == 0) { throw new ArgumentException("The assembly has no resource " + name + ".", nameof(name)); }
		if(found.Length > 1) { throw new ArgumentException("The assembly has more than one resource " + name + ".", nameof(name)); }

		using Stream stream = assembly.GetManifestResourceStream(found[0])!;
		using MemoryStream rval = new();
		stream.CopyTo(rval);

		return rval.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the command is shown.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns TRUE if the command is shown; FALSE if not or if <see cref="Visible"/> has failed.</returns>
	public bool IsVisible(IPlugInContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		try
		{
			return (Visible?.Invoke(context) ?? true);
		}
		catch(Exception) { return false; }
	}


	/// <summary>Gets if the command is shown and enabled.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns TRUE if the command is enabled; FALSE if not or if <see cref="Enabled"/> has failed.</returns>
	public bool IsEnabled(IPlugInContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		try
		{
			return (Enabled?.Invoke(context) ?? true);
		}
		catch(Exception) { return false; }
	}


	/// <summary>Executes the command; a submenu does nothing.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task.</returns>
	public Task ExecuteAsync(IPlugInContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return _Execute(context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the menu text without mnemonic.</returns>
	public override string ToString()
	{
		return Text.Replace("&&", "\0").Replace("&", string.Empty).Replace("\0", "&");
	}
}
