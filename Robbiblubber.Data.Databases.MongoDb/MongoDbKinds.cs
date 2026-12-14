namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class defines the kinds of catalog items of MongoDB.</summary>
/// <remarks>Texts are looked up with <c>mongodb:kind.</c> and the part of the key after the dot. Collections and time series
///          collections are based on tables, views on views and fields on columns, so the explorer, the auto completion and Show
///          Data treat them like their base kinds.</remarks>
public static class MongoDbKinds
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collection.</summary>
	public static readonly CatalogKind Collection = new("mongodb.collection", "Collection", CatalogKind.Table);

	/// <summary>Time series collection.</summary>
	public static readonly CatalogKind TimeSeries = new("mongodb.timeseries", "Time Series Collection", CatalogKind.Table);

	/// <summary>View: an aggregation pipeline on a collection or another view.</summary>
	public static readonly CatalogKind View = new("mongodb.view", "View", CatalogKind.View);

	/// <summary>Field of the documents of a collection or view.</summary>
	public static readonly CatalogKind Field = new("mongodb.field", "Field", CatalogKind.Column);
}
