namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the splash window.</summary>
/// <remarks>The window is shown while the application starts and is not activated.</remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _SplashWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	public _SplashWindow()
	{
		InitializeComponent();

		_LabelVersion.Text = "rqoon:about.version".LookUp("Version $VERSION", ("VERSION", VersionOp.ApplicationVersion.ToVersionString()));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override bool ShowWithoutActivation
	{
		get { return true; }
	}
}
