namespace Robbiblubber.Data.Databases.Shell;

using System.Text;



/// <summary>This class writes to another writer and hides the spinner of a <see cref="_ShellProgress"/> before.</summary>
internal sealed class _ProgressWriter: TextWriter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writer.</summary>
	private readonly TextWriter _Writer;

	/// <summary>Progress.</summary>
	private readonly _ShellProgress _Progress;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="progress">Progress whose spinner is hidden before output.</param>
	internal _ProgressWriter(TextWriter writer, _ShellProgress progress): base(writer.FormatProvider)
	{
		_Writer = writer;
		_Progress = progress;
		CoreNewLine = writer.NewLine.ToCharArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] TextWriter                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Encoding Encoding
	{
		get { return _Writer.Encoding; }
	}


	/// <inheritdoc/>
	public override void Write(char value)
	{
		_Progress._Hide();
		_Writer.Write(value);
	}


	/// <inheritdoc/>
	public override void Write(char[] buffer, int index, int count)
	{
		_Progress._Hide();
		_Writer.Write(buffer, index, count);
	}


	/// <inheritdoc/>
	public override void Write(string? value)
	{
		_Progress._Hide();
		_Writer.Write(value);
	}


	/// <inheritdoc/>
	public override void WriteLine()
	{
		_Progress._Hide();
		_Writer.WriteLine();
	}


	/// <inheritdoc/>
	public override void WriteLine(string? value)
	{
		_Progress._Hide();
		_Writer.WriteLine(value);
	}


	/// <inheritdoc/>
	public override void Flush()
	{
		_Writer.Flush();
	}


	/// <inheritdoc/>
	public override Task FlushAsync()
	{
		return _Writer.FlushAsync();
	}
}
