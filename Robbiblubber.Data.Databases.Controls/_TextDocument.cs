namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;



/// <summary>This class gives access to the Text Object Model (TOM) of a rich edit control.</summary>
/// <remarks><para>Formatting through TOM ranges does not move the selection. Changes made in <see cref="_Format"/> are not recorded
///          in the undo stack and are not painted until the end, so formatting does not interfere with editing.</para>
///          <para>Only the members that are used are declared; the order of the interface methods follows <c>tom.h</c> and must not
///          be changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TextDocument: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window message: gets the OLE interface of a rich edit control.</summary>
	private const int _EM_GETOLEINTERFACE = 0x043C;

	/// <summary>TOM: automatic color.</summary>
	private const int _TOM_AUTOCOLOR = -9999997;

	/// <summary>TOM: suspends undo processing.</summary>
	private const int _TOM_SUSPEND = -9999995;

	/// <summary>TOM: resumes undo processing.</summary>
	private const int _TOM_RESUME = -9999994;

	/// <summary>TOM: true.</summary>
	private const int _TOM_TRUE = -1;

	/// <summary>TOM: false.</summary>
	private const int _TOM_FALSE = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Document.</summary>
	private _ITextDocument? _Document;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="document">Document.</param>
	private _TextDocument(_ITextDocument document)
	{
		_Document = document;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the error of the last <see cref="_Format"/> that has failed, NULL if none has failed.</summary>
	internal string? _LastError
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a window message.</summary>
	/// <param name="hWnd">Window handle.</param>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">Receives the pointer.</param>
	/// <returns>Returns the result of the message.</returns>
	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, out IntPtr lParam);


	/// <summary>Converts a color to a TOM color.</summary>
	/// <param name="color">Color; <see cref="Color.Empty"/> for the automatic color.</param>
	/// <returns>Returns the TOM color.</returns>
	private static int _ToTom(Color color)
	{
		return (color.IsEmpty ? _TOM_AUTOCOLOR : ColorTranslator.ToWin32(color));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the document of a rich edit control.</summary>
	/// <param name="control">Control; its handle has to be created.</param>
	/// <returns>Returns the document, NULL if TOM is not available.</returns>
	internal static _TextDocument? _Create(RichTextBox control)
	{
		if(!control.IsHandleCreated) { return null; }

		IntPtr unk = IntPtr.Zero;
		try
		{
			SendMessage(control.Handle, _EM_GETOLEINTERFACE, IntPtr.Zero, out unk);
			if(unk == IntPtr.Zero) { return null; }

			return ((Marshal.GetObjectForIUnknown(unk) is _ITextDocument doc) ? new _TextDocument(doc) : null);
		}
		catch(Exception) { return null; }
		finally
		{
			if(unk != IntPtr.Zero) { Marshal.Release(unk); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats the document: undo is suspended and painting is frozen meanwhile.</summary>
	/// <param name="action">Action that formats the document.</param>
	/// <returns>Returns TRUE if the action has been executed, FALSE if undo cannot be suspended; then nothing is formatted, so the
	///          undo stack stays clean.</returns>
	/// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
	internal bool _Format(Action action)
	{
		ObjectDisposedException.ThrowIf(_Document is null, this);

		try
		{
			_Document.Undo(_TOM_SUSPEND);
		}
		catch(COMException ex)
		{
			_LastError = $"Suspending undo failed: 0x{ex.HResult:X8} {ex.Message}";
			return false;
		}

		_Document.Freeze();
		try
		{
			action();
		}
		finally
		{
			_Document.Unfreeze();
			_Document.Undo(_TOM_RESUME);
		}
		return true;
	}


	/// <summary>Sets the background color of a range.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	/// <param name="color">Color; <see cref="Color.Empty"/> for the automatic color.</param>
	/// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
	internal void _SetBackColor(int start, int end, Color color)
	{
		ObjectDisposedException.ThrowIf(_Document is null, this);

		_ITextRange r = _Document.Range(start, end);
		_ITextFont f = r.GetFont();
		try
		{
			f.SetBackColor(_ToTom(color));
		}
		finally
		{
			Marshal.ReleaseComObject(f);
			Marshal.ReleaseComObject(r);
		}
	}


	/// <summary>Sets the text color and the weight of a range.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	/// <param name="color">Color; <see cref="Color.Empty"/> for the automatic color.</param>
	/// <param name="bold">Determines if the text is bold.</param>
	/// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
	internal void _SetForeColor(int start, int end, Color color, bool bold)
	{
		ObjectDisposedException.ThrowIf(_Document is null, this);

		_ITextRange r = _Document.Range(start, end);
		_ITextFont f = r.GetFont();
		try
		{
			f.SetForeColor(_ToTom(color));
			f.SetBold(bold ? _TOM_TRUE : _TOM_FALSE);
		}
		finally
		{
			Marshal.ReleaseComObject(f);
			Marshal.ReleaseComObject(r);
		}
	}


	/// <summary>Sets the default tab width.</summary>
	/// <param name="points">Tab width in points.</param>
	/// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
	internal void _SetTabWidth(float points)
	{
		ObjectDisposedException.ThrowIf(_Document is null, this);

		_Document.SetDefaultTabStop(points);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Releases the document.</summary>
	public void Dispose()
	{
		if(_Document is null) return;

		try
		{
			Marshal.ReleaseComObject(_Document);
		}
		catch(Exception) {}
		_Document = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _ITextDocument                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>TOM interface ITextDocument.</summary>
	[ComImport, Guid("8CC497C0-A1DF-11CE-8098-00AA0047BE5D"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
	private interface _ITextDocument
	{
		/// <summary>Gets the file name.</summary>
		/// <returns>Returns the file name.</returns>
		[return: MarshalAs(UnmanagedType.BStr)]
		string GetName();

		/// <summary>Gets the selection.</summary>
		/// <returns>Returns the selection.</returns>
		[return: MarshalAs(UnmanagedType.IUnknown)]
		object GetSelection();

		/// <summary>Gets the number of stories.</summary>
		/// <returns>Returns the number of stories.</returns>
		int GetStoryCount();

		/// <summary>Gets the stories.</summary>
		/// <returns>Returns the stories.</returns>
		[return: MarshalAs(UnmanagedType.IUnknown)]
		object GetStoryRanges();

		/// <summary>Gets the saved state.</summary>
		/// <returns>Returns the saved state.</returns>
		int GetSaved();

		/// <summary>Sets the saved state.</summary>
		/// <param name="value">Saved state.</param>
		void SetSaved(int value);

		/// <summary>Gets the default tab width.</summary>
		/// <returns>Returns the default tab width in points.</returns>
		float GetDefaultTabStop();

		/// <summary>Sets the default tab width.</summary>
		/// <param name="value">Default tab width in points.</param>
		void SetDefaultTabStop(float value);

		/// <summary>Opens a new document.</summary>
		void New();

		/// <summary>Opens a document.</summary>
		/// <param name="var">File.</param>
		/// <param name="flags">Flags.</param>
		/// <param name="codePage">Code page.</param>
		void Open(ref object var, int flags, int codePage);

		/// <summary>Saves the document.</summary>
		/// <param name="var">File.</param>
		/// <param name="flags">Flags.</param>
		/// <param name="codePage">Code page.</param>
		void Save(ref object var, int flags, int codePage);

		/// <summary>Freezes painting.</summary>
		/// <returns>Returns the freeze count.</returns>
		int Freeze();

		/// <summary>Unfreezes painting.</summary>
		/// <returns>Returns the freeze count.</returns>
		int Unfreeze();

		/// <summary>Begins an edit collection.</summary>
		void BeginEditCollection();

		/// <summary>Ends an edit collection.</summary>
		void EndEditCollection();

		/// <summary>Undoes operations or controls undo processing.</summary>
		/// <param name="count">Number of operations, or a TOM undo control value.</param>
		/// <returns>Returns the number of operations undone.</returns>
		int Undo(int count);

		/// <summary>Redoes operations.</summary>
		/// <param name="count">Number of operations.</param>
		/// <returns>Returns the number of operations redone.</returns>
		int Redo(int count);

		/// <summary>Gets a range.</summary>
		/// <param name="cp1">Start position.</param>
		/// <param name="cp2">End position.</param>
		/// <returns>Returns the range.</returns>
		_ITextRange Range(int cp1, int cp2);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _ITextRange                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>TOM interface ITextRange.</summary>
	[ComImport, Guid("8CC497C2-A1DF-11CE-8098-00AA0047BE5D"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
	private interface _ITextRange
	{
		/// <summary>Gets the text.</summary>
		/// <returns>Returns the text.</returns>
		[return: MarshalAs(UnmanagedType.BStr)]
		string GetText();

		/// <summary>Sets the text.</summary>
		/// <param name="value">Text.</param>
		void SetText([MarshalAs(UnmanagedType.BStr)] string value);

		/// <summary>Gets the first character.</summary>
		/// <returns>Returns the character.</returns>
		int GetChar();

		/// <summary>Sets the first character.</summary>
		/// <param name="value">Character.</param>
		void SetChar(int value);

		/// <summary>Gets a duplicate.</summary>
		/// <returns>Returns the duplicate.</returns>
		_ITextRange GetDuplicate();

		/// <summary>Gets the formatted text.</summary>
		/// <returns>Returns the formatted text.</returns>
		_ITextRange GetFormattedText();

		/// <summary>Sets the formatted text.</summary>
		/// <param name="value">Formatted text.</param>
		void SetFormattedText(_ITextRange value);

		/// <summary>Gets the start position.</summary>
		/// <returns>Returns the start position.</returns>
		int GetStart();

		/// <summary>Sets the start position.</summary>
		/// <param name="value">Start position.</param>
		void SetStart(int value);

		/// <summary>Gets the end position.</summary>
		/// <returns>Returns the end position.</returns>
		int GetEnd();

		/// <summary>Sets the end position.</summary>
		/// <param name="value">End position.</param>
		void SetEnd(int value);

		/// <summary>Gets the character format.</summary>
		/// <returns>Returns the character format.</returns>
		_ITextFont GetFont();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] _ITextFont                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>TOM interface ITextFont.</summary>
	[ComImport, Guid("8CC497C3-A1DF-11CE-8098-00AA0047BE5D"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
	private interface _ITextFont
	{
		/// <summary>Gets a duplicate.</summary>
		/// <returns>Returns the duplicate.</returns>
		_ITextFont GetDuplicate();

		/// <summary>Sets the format from another font.</summary>
		/// <param name="value">Font.</param>
		void SetDuplicate(_ITextFont value);

		/// <summary>Gets if the font can be changed.</summary>
		/// <returns>Returns a TOM boolean.</returns>
		int CanChange();

		/// <summary>Compares the font with another font.</summary>
		/// <param name="value">Font.</param>
		/// <returns>Returns a TOM boolean.</returns>
		int IsEqual(_ITextFont value);

		/// <summary>Resets the format.</summary>
		/// <param name="value">Reset value.</param>
		void Reset(int value);

		/// <summary>Gets the style.</summary>
		/// <returns>Returns the style.</returns>
		int GetStyle();

		/// <summary>Sets the style.</summary>
		/// <param name="value">Style.</param>
		void SetStyle(int value);

		/// <summary>Gets if the characters are capitals.</summary>
		/// <returns>Returns a TOM boolean.</returns>
		int GetAllCaps();

		/// <summary>Sets if the characters are capitals.</summary>
		/// <param name="value">TOM boolean.</param>
		void SetAllCaps(int value);

		/// <summary>Gets the animation.</summary>
		/// <returns>Returns the animation.</returns>
		int GetAnimation();

		/// <summary>Sets the animation.</summary>
		/// <param name="value">Animation.</param>
		void SetAnimation(int value);

		/// <summary>Gets the background color.</summary>
		/// <returns>Returns the color.</returns>
		int GetBackColor();

		/// <summary>Sets the background color.</summary>
		/// <param name="value">Color.</param>
		void SetBackColor(int value);

		/// <summary>Gets the weight.</summary>
		/// <returns>Returns <c>tomTrue</c>, <c>tomFalse</c> or <c>tomUndefined</c>.</returns>
		int GetBold();

		/// <summary>Sets the weight.</summary>
		/// <param name="value"><c>tomTrue</c>, <c>tomFalse</c> or <c>tomToggle</c>.</param>
		void SetBold(int value);

		/// <summary>Gets the emboss state.</summary>
		/// <returns>Returns the state.</returns>
		int GetEmboss();

		/// <summary>Sets the emboss state.</summary>
		/// <param name="value">State.</param>
		void SetEmboss(int value);

		/// <summary>Gets the text color.</summary>
		/// <returns>Returns the color.</returns>
		int GetForeColor();

		/// <summary>Sets the text color.</summary>
		/// <param name="value">Color.</param>
		void SetForeColor(int value);
	}
}
