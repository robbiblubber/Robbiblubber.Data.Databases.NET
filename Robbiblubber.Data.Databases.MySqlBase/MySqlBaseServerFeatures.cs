namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text.RegularExpressions;



/// <summary>This class describes a server of the MySQL family and the features it supports.</summary>
/// <remarks><para>The features are derived from the product and version that the server reports with <c>VERSION()</c>; shared
///          code asks this object instead of comparing versions itself, so differences between MySQL and MariaDB and between
///          their versions are kept in one place.</para>
///          <para>Instances are immutable.</para></remarks>
public sealed class MySqlBaseServerFeatures
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Oldest supported version of MySQL.</summary>
	public static readonly Version MINIMUM_MYSQL = new(8, 0);

	/// <summary>Oldest supported version of MariaDB.</summary>
	public static readonly Version MINIMUM_MARIADB = new(10, 6);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the version number at the beginning of a version text.</summary>
	private static readonly Regex _VersionPattern = new(@"(?<major>\d+)\.(?<minor>\d+)(?:\.(?<build>\d+))?", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="flavor">Product.</param>
	/// <param name="version">Version.</param>
	/// <param name="versionText">Version text the server reports, for example <c>10.11.14-MariaDB</c>.</param>
	/// <exception cref="ArgumentNullException">Thrown when the version or the version text is NULL.</exception>
	public MySqlBaseServerFeatures(MySqlBaseFlavor flavor, Version version, string versionText)
	{
		ArgumentNullException.ThrowIfNull(version);
		ArgumentNullException.ThrowIfNull(versionText);

		Flavor = flavor;
		Version = version;
		VersionText = versionText;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the server is MySQL of at least a version.</summary>
	/// <param name="major">Major version.</param>
	/// <param name="minor">Minor version.</param>
	/// <param name="build">Build.</param>
	/// <returns>Returns TRUE if the server is MySQL of the version or later, otherwise returns FALSE.</returns>
	private bool _IsMySql(int major, int minor, int build = 0)
	{
		return ((Flavor == MySqlBaseFlavor.MYSQL) && (Version >= new Version(major, minor, build)));
	}


	/// <summary>Gets if the server is MariaDB of at least a version.</summary>
	/// <param name="major">Major version.</param>
	/// <param name="minor">Minor version.</param>
	/// <returns>Returns TRUE if the server is MariaDB of the version or later, otherwise returns FALSE.</returns>
	private bool _IsMariaDb(int major, int minor)
	{
		return ((Flavor == MySqlBaseFlavor.MARIADB) && (Version >= new Version(major, minor)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product.</summary>
	public MySqlBaseFlavor Flavor
	{
		get;
	}


	/// <summary>Gets the version.</summary>
	public Version Version
	{
		get;
	}


	/// <summary>Gets the version text the server reports.</summary>
	public string VersionText
	{
		get;
	}


	/// <summary>Gets the name of the product, <c>MySQL</c> or <c>MariaDB</c>.</summary>
	public string ProductName
	{
		get { return ((Flavor == MySqlBaseFlavor.MARIADB) ? "MariaDB" : "MySQL"); }
	}


	/// <summary>Gets if the version is supported (MySQL 8.0 and MariaDB 10.6 or later).</summary>
	public bool IsSupported
	{
		get { return (Version >= ((Flavor == MySqlBaseFlavor.MARIADB) ? MINIMUM_MARIADB : MINIMUM_MYSQL)); }
	}


	/// <summary>Gets if the server has check constraints that it enforces (MySQL 8.0.16, MariaDB 10.2).</summary>
	public bool SupportsCheckConstraints
	{
		get { return (_IsMySql(8, 0, 16) || _IsMariaDb(10, 2)); }
	}


	/// <summary>Gets if the server has sequences (MariaDB 10.3).</summary>
	public bool SupportsSequences
	{
		get { return _IsMariaDb(10, 3); }
	}


	/// <summary>Gets if the server has system-versioned tables (MariaDB 10.3).</summary>
	public bool SupportsSystemVersioning
	{
		get { return _IsMariaDb(10, 3); }
	}


	/// <summary>Gets if <c>INSERT</c> and <c>DELETE</c> have a <c>RETURNING</c> clause (MariaDB 10.5).</summary>
	/// <remarks><c>UPDATE</c> has none, neither in MySQL nor in MariaDB.</remarks>
	public bool SupportsReturning
	{
		get { return _IsMariaDb(10, 5); }
	}


	/// <summary>Gets if indexes can be invisible to the optimizer (MySQL 8.0).</summary>
	public bool SupportsInvisibleIndexes
	{
		get { return _IsMySql(8, 0); }
	}


	/// <summary>Gets if indexes can be ignored by the optimizer (MariaDB 10.6).</summary>
	public bool SupportsIgnoredIndexes
	{
		get { return _IsMariaDb(10, 6); }
	}


	/// <summary>Gets if the JSON operators <c>-&gt;</c> and <c>-&gt;&gt;</c> exist (MySQL 5.7).</summary>
	public bool SupportsJsonOperators
	{
		get { return _IsMySql(5, 7); }
	}


	/// <summary>Gets if statements can be executed and explained with measured values (MySQL 8.0.18 <c>EXPLAIN ANALYZE</c>,
	///          MariaDB 10.1 <c>ANALYZE</c>).</summary>
	public bool SupportsExplainAnalyze
	{
		get { return (_IsMySql(8, 0, 18) || _IsMariaDb(10, 1)); }
	}


	/// <summary>Gets if the data type <c>UUID</c> exists (MariaDB 10.7).</summary>
	public bool SupportsUuidType
	{
		get { return _IsMariaDb(10, 7); }
	}


	/// <summary>Gets if the data type <c>VECTOR</c> exists (MySQL 9.0, MariaDB 11.7).</summary>
	public bool SupportsVectorType
	{
		get { return (_IsMySql(9, 0) || _IsMariaDb(11, 7)); }
	}


	/// <summary>Gets if indexes can have expressions as key parts (MySQL 8.0.13); <c>information_schema.STATISTICS</c> then has
	///          the column <c>EXPRESSION</c>.</summary>
	public bool SupportsFunctionalIndexes
	{
		get { return _IsMySql(8, 0, 13); }
	}


	/// <summary>Gets if <c>information_schema.VIEW_TABLE_USAGE</c> lists the tables and views that views use (MySQL 8.0.13).</summary>
	public bool SupportsViewTableUsage
	{
		get { return _IsMySql(8, 0, 13); }
	}


	/// <summary>Gets if constraints can be declared <c>NOT ENFORCED</c> (MySQL 8.0.16); <c>information_schema.TABLE_CONSTRAINTS</c>
	///          then has the column <c>ENFORCED</c>.</summary>
	public bool SupportsNotEnforcedConstraints
	{
		get { return _IsMySql(8, 0, 16); }
	}


	/// <summary>Gets if <c>information_schema.CHECK_CONSTRAINTS</c> has the columns <c>TABLE_NAME</c> and <c>LEVEL</c> (MariaDB
	///          10.2).</summary>
	/// <remarks>MariaDB names column-level CHECK constraints after their column, so their names are only unique per table.</remarks>
	public bool CheckConstraintsHaveTableName
	{
		get { return _IsMariaDb(10, 2); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the features from the version text of a server.</summary>
	/// <param name="versionText">Result of <c>VERSION()</c>, for example <c>8.0.46</c> or <c>10.11.14-MariaDB</c>.</param>
	/// <param name="versionComment">Result of <c>@@version_comment</c>, NULL or empty if unknown.</param>
	/// <returns>Returns the features. A text without version number gives version 0.0.</returns>
	/// <remarks>The server is MariaDB if the version text or the comment contains <c>MariaDB</c>. The prefix <c>5.5.5-</c> that
	///          older MariaDB servers send to old clients is skipped.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the version text is NULL.</exception>
	public static MySqlBaseServerFeatures Parse(string versionText, string? versionComment = null)
	{
		ArgumentNullException.ThrowIfNull(versionText);

		bool maria = (versionText.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) ||
					  ((versionComment is not null) && versionComment.Contains("MariaDB", StringComparison.OrdinalIgnoreCase)));
		string text = versionText.Trim();
		if(maria && text.StartsWith("5.5.5-", StringComparison.Ordinal)) { text = text[6..]; }

		Match m = _VersionPattern.Match(text);
		Version version = new(0, 0);
		if(m.Success)
		{
			version = new(int.Parse(m.Groups["major"].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups["minor"].Value, CultureInfo.InvariantCulture),
						  (m.Groups["build"].Success ? int.Parse(m.Groups["build"].Value, CultureInfo.InvariantCulture) : 0));
		}

		return new((maria ? MySqlBaseFlavor.MARIADB : MySqlBaseFlavor.MYSQL), version, versionText.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (ProductName + " " + Version.ToString());
	}
}
