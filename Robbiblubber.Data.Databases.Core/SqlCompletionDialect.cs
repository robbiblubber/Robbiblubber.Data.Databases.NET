namespace Robbiblubber.Data.Databases;



/// <summary>This class describes the parts of an SQL dialect that the auto completion needs beyond the keywords of a language:
///          the clauses that follow a table, the kinds of objects of DDL statements and features such as hierarchical queries
///          and procedural blocks.</summary>
/// <remarks><para>Languages return their dialect from <see cref="ISqlLanguage.CompletionDialect"/>. The default instance
///          (<see cref="Default"/>) describes SQLite and the common parts of ANSI SQL, which the auto completion has always used;
///          languages derive from this class and override what differs.</para>
///          <para>As with <see cref="ISqlLanguage.StatementKeywords"/>, entries with words that are not in
///          <see cref="ISqlLanguage.Keywords"/>, <see cref="ISqlLanguage.DataTypes"/> or <see cref="Words"/> are not
///          offered.</para></remarks>
public class SqlCompletionDialect
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that follow a table in the FROM clause.</summary>
	private static readonly IReadOnlyList<string> _FromFollow =
	[
		"WHERE", "JOIN", "INNER JOIN", "LEFT JOIN", "LEFT OUTER JOIN", "RIGHT JOIN", "RIGHT OUTER JOIN", "FULL OUTER JOIN", "CROSS JOIN",
		"NATURAL JOIN", "GROUP BY", "ORDER BY", "LIMIT", "WINDOW"
	];

	/// <summary>Keywords that end a query or follow it.</summary>
	private static readonly IReadOnlyList<string> _QueryEnd = ["UNION", "UNION ALL", "EXCEPT", "INTERSECT"];

	/// <summary>Keywords that limit the rows of a query.</summary>
	private static readonly IReadOnlyList<string> _RowLimit = ["LIMIT"];

	/// <summary>Kinds of objects after <c>CREATE</c>.</summary>
	private static readonly IReadOnlyList<string> _CreateKinds = ["TABLE", "VIEW", "INDEX", "UNIQUE INDEX", "TRIGGER", "TEMP TABLE", "TEMP VIEW", "VIRTUAL TABLE"];

	/// <summary>Kinds of objects after <c>DROP</c>.</summary>
	private static readonly IReadOnlyList<string> _DropKinds = ["TABLE", "VIEW", "INDEX", "TRIGGER"];

	/// <summary>Kinds of objects after <c>ALTER</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterKinds = ["TABLE"];

	/// <summary>Actions after <c>ALTER TABLE name</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterTableActions = ["RENAME TO", "RENAME COLUMN", "ADD COLUMN", "DROP COLUMN"];

	/// <summary>Keywords after <c>BEGIN</c>.</summary>
	private static readonly IReadOnlyList<string> _BeginKeywords = ["TRANSACTION", "DEFERRED", "IMMEDIATE", "EXCLUSIVE"];

	/// <summary>Empty dictionary.</summary>
	private static readonly IReadOnlyDictionary<string, string[]> _None = new Dictionary<string, string[]>();

	/// <summary>Date and time fields of <c>EXTRACT</c> in standard SQL.</summary>
	private static readonly IReadOnlyList<string> _DateTimeFields = ["YEAR", "MONTH", "DAY", "HOUR", "MINUTE", "SECOND"];

	/// <summary>Empty set.</summary>
	private static readonly IReadOnlySet<string> _NoWords = new HashSet<string>();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected SqlCompletionDialect()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default dialect: SQLite and the common parts of ANSI SQL.</summary>
	public static SqlCompletionDialect Default
	{
		get;
	} = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keywords that follow a table in the FROM clause, for example <c>WHERE</c> and <c>LEFT JOIN</c>.</summary>
	public virtual IReadOnlyList<string> FromFollow
	{
		get { return _FromFollow; }
	}


	/// <summary>Gets the keywords that combine queries, for example <c>UNION</c>.</summary>
	public virtual IReadOnlyList<string> QueryEnd
	{
		get { return _QueryEnd; }
	}


	/// <summary>Gets the keywords that limit the rows of a query, for example <c>LIMIT</c> or <c>FETCH FIRST</c>.</summary>
	public virtual IReadOnlyList<string> RowLimit
	{
		get { return _RowLimit; }
	}


	/// <summary>Gets further keywords that start an expression, for example pseudo columns such as <c>ROWNUM</c>.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> ExpressionStart
	{
		get { return []; }
	}


	/// <summary>Gets further keywords that are always followed by certain keywords, for example <c>WITHIN</c> by
	///          <c>GROUP</c>.</summary>
	/// <remarks>The default implementation returns an empty dictionary.</remarks>
	public virtual IReadOnlyDictionary<string, string[]> Following
	{
		get { return _None; }
	}


	/// <summary>Gets the kinds of objects after <c>CREATE</c>.</summary>
	public virtual IReadOnlyList<string> CreateKinds
	{
		get { return _CreateKinds; }
	}


	/// <summary>Gets the kinds of objects after <c>CREATE OR REPLACE</c> (or <c>CREATE OR ALTER</c> in Transact-SQL); an empty
	///          list if the dialect has neither.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> CreateOrReplaceKinds
	{
		get { return []; }
	}


	/// <summary>Gets the kinds of objects after <c>DROP</c>.</summary>
	public virtual IReadOnlyList<string> DropKinds
	{
		get { return _DropKinds; }
	}


	/// <summary>Gets the kinds of objects after <c>ALTER</c>.</summary>
	public virtual IReadOnlyList<string> AlterKinds
	{
		get { return _AlterKinds; }
	}


	/// <summary>Gets the keywords after <c>DROP TABLE name</c>, for example <c>CASCADE CONSTRAINTS</c>.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> DropTableKeywords
	{
		get { return []; }
	}


	/// <summary>Gets the actions after <c>ALTER TABLE name</c>.</summary>
	public virtual IReadOnlyList<string> AlterTableActions
	{
		get { return _AlterTableActions; }
	}


	/// <summary>Gets the keywords after <c>BEGIN</c> at the start of a statement, if it starts a transaction.</summary>
	/// <remarks>Dialects with procedural blocks (<see cref="HasBlocks"/>) do not use it.</remarks>
	public virtual IReadOnlyList<string> BeginKeywords
	{
		get { return _BeginKeywords; }
	}


	/// <summary>Gets the verbs that call a procedure, for example <c>EXEC</c> or <c>CALL</c>; procedures are offered after
	///          them.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> CallVerbs
	{
		get { return []; }
	}


	/// <summary>Gets the pseudo columns of a sequence, for example <c>NEXTVAL</c> and <c>CURRVAL</c>; they are offered after the
	///          name of a sequence and a dot.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> SequenceMembers
	{
		get { return []; }
	}


	/// <summary>Gets if a table alias may follow <c>AS</c>; Oracle does not allow it.</summary>
	/// <remarks>The default implementation returns TRUE.</remarks>
	public virtual bool HasTableAliasAs
	{
		get { return true; }
	}


	/// <summary>Gets if the dialect has hierarchical queries: <c>CONNECT BY</c>, <c>START WITH</c> and <c>PRIOR</c>.</summary>
	/// <remarks>The default implementation returns FALSE.</remarks>
	public virtual bool HasHierarchicalQueries
	{
		get { return false; }
	}


	/// <summary>Gets if the dialect has procedural blocks like PL/SQL: <c>DECLARE … BEGIN … END</c>, the bodies of procedures,
	///          functions, packages and triggers, assignments with <c>:=</c>, <c>%TYPE</c> and <c>%ROWTYPE</c>.</summary>
	/// <remarks><para>In blocks, the auto completion offers statements, procedures and packages at the start of a statement,
	///          data types in declarations, the columns of records that are declared with <c>%ROWTYPE</c> or loop over a query
	///          (<c>FOR r IN (SELECT …)</c>) and expressions after <c>:=</c>, <c>IF</c>, <c>WHILE</c> and the like.
	///          <c>SELECT … INTO</c> names variables, not tables; <c>:NEW</c> and <c>:OLD</c> are the rows of a trigger.</para>
	///          <para>The default implementation returns FALSE.</para></remarks>
	public virtual bool HasBlocks
	{
		get { return false; }
	}


	/// <summary>Gets further words that the auto completion offers in keyword entries although they are no keywords of the
	///          language, for example <c>NEXTVAL</c> or <c>ROWTYPE</c>.</summary>
	/// <remarks>The default implementation returns an empty set.</remarks>
	public virtual IReadOnlySet<string> Words
	{
		get { return _NoWords; }
	}


	/// <summary>Gets the keywords after <c>ALTER TABLE name ADD</c>, for example <c>CONSTRAINT</c>.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> AlterTableAddKeywords
	{
		get { return []; }
	}


	/// <summary>Gets the keywords after the data type of a column in <c>ALTER TABLE name MODIFY column</c>, for example
	///          <c>NOT NULL</c>; columns are offered after <c>MODIFY</c> if <see cref="AlterTableActions"/> contains it.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> ModifyColumnKeywords
	{
		get { return []; }
	}


	/// <summary>Gets the privileges after <c>GRANT</c> and <c>REVOKE</c>; if the list is not empty, objects are offered after
	///          <c>ON</c> and <c>TO</c> or <c>FROM</c> after the object.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> Privileges
	{
		get { return []; }
	}


	/// <summary>Gets the kinds of objects after <c>COMMENT ON</c>; if the list is not empty, tables and views are offered after
	///          <c>COMMENT ON TABLE</c> and <c>COMMENT ON COLUMN</c> and <c>IS</c> after the name.</summary>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> CommentKinds
	{
		get { return []; }
	}


	/// <summary>Gets the schemas whose objects are used without a qualifier, for example <c>PUBLIC</c> in Oracle; they are not
	///          offered as schemas.</summary>
	/// <remarks>The default implementation returns an empty set.</remarks>
	public virtual IReadOnlySet<string> ImplicitSchemas
	{
		get { return _NoWords; }
	}


	/// <summary>Gets the prefix of the rows <c>NEW</c> and <c>OLD</c> in the body of a trigger, for example <c>:</c> in
	///          Oracle.</summary>
	/// <remarks>The default implementation returns an empty string.</remarks>
	public virtual string TriggerRowPrefix
	{
		get { return ""; }
	}


	/// <summary>Gets the date and time fields that <c>EXTRACT(</c> offers instead of columns and functions.</summary>
	/// <remarks>The default implementation returns the fields of standard SQL (<c>YEAR</c> to <c>SECOND</c>). An empty list
	///          treats the arguments of <c>EXTRACT</c> like those of any other function.</remarks>
	public virtual IReadOnlyList<string> DateTimeFields
	{
		get { return _DateTimeFields; }
	}
}
