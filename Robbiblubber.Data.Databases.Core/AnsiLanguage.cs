namespace Robbiblubber.Data.Databases;



/// <summary>This class implements a language with the ANSI defaults of <see cref="SqlLanguageBase"/>.</summary>
/// <remarks>The language is used where no provider is involved, for example for providers that are not registered and for the
///          preview of the editor settings.</remarks>
public sealed class AnsiLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly AnsiLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private AnsiLanguage(): base("ansi")
	{}
}
