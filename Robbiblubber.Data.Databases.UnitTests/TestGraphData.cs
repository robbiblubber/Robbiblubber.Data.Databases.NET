namespace Robbiblubber.Data.Databases.UnitTests;

using System.Text.Json;
using Robbiblubber.Data.Databases.SharepointTables;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class provides Graph responses and SharePoint providers for tests.</summary>
internal static class TestGraphData
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Site ID.</summary>
	internal const string SITE_ID = "contoso.sharepoint.com,11111111-1111-1111-1111-111111111111,22222222-2222-2222-2222-222222222222";

	/// <summary>Site response.</summary>
	internal const string SITE = "{\"id\":\"" + SITE_ID + "\",\"name\":\"test\",\"displayName\":\"Test Site\",\"webUrl\":\"https://contoso.sharepoint.com/sites/test\"}";

	/// <summary>Lists response.</summary>
	internal const string LISTS = """
		{"value":[
		  {"id":"aaaa","name":"Tasks","displayName":"Tasks","list":{"template":"genericList","hidden":false}},
		  {"id":"bbbb","name":"Shared Documents","displayName":"Documents","list":{"template":"documentLibrary","hidden":false}},
		  {"id":"cccc","name":"HiddenList","displayName":"Hidden List","list":{"template":"genericList","hidden":true}},
		  {"id":"dddd","name":"Customers","displayName":"customers","description":"All customers","createdDateTime":"2026-01-02T03:04:05Z","list":{"template":"genericList","hidden":false}},
		  {"id":"eeee","name":"appdata","displayName":"appdata","system":{},"list":{"template":"genericList","hidden":false}}
		]}
		""";

	/// <summary>Columns response of the task list.</summary>
	internal const string TASK_COLUMNS = """
		{"value":[
		  {"id":"c1","name":"ID","displayName":"ID","readOnly":true,"number":{}},
		  {"id":"c2","name":"Title","displayName":"Title","required":true,"indexed":true,"text":{"allowMultipleLines":false,"maxLength":255}},
		  {"id":"c3","name":"Notes","displayName":"Notes","text":{"allowMultipleLines":true}},
		  {"id":"c4","name":"Amount","displayName":"Amount","number":{"decimalPlaces":"two"}},
		  {"id":"c5","name":"Price","displayName":"Price","currency":{"locale":"de-AT"}},
		  {"id":"c6","name":"Due","displayName":"Due date","dateTime":{"format":"dateOnly"}},
		  {"id":"c7","name":"Done","displayName":"Done","boolean":{},"defaultValue":{"value":"0"}},
		  {"id":"c8","name":"Status","displayName":"Status","choice":{"choices":["Open","Closed"]}},
		  {"id":"c9","name":"Tags","displayName":"Tags","type":"multichoice","choice":{"choices":["A","B","C"]}},
		  {"id":"c10","name":"Customer","displayName":"Customer","lookup":{"listId":"dddd","columnName":"Title","allowMultipleValues":false}},
		  {"id":"c11","name":"Related","displayName":"Related","lookup":{"listId":"aaaa","columnName":"Title","allowMultipleValues":true}},
		  {"id":"c12","name":"AssignedTo","displayName":"Assigned to","personOrGroup":{"allowMultipleSelection":false}},
		  {"id":"c13","name":"Link","displayName":"Link","hyperlinkOrPicture":{"isPicture":false}},
		  {"id":"c14","name":"Photo","displayName":"Photo","hyperlinkOrPicture":{"isPicture":true}},
		  {"id":"c15","name":"Total","displayName":"Total","calculated":{"formula":"=[Amount]*2","outputType":"number"}},
		  {"id":"c16","name":"Mystery","displayName":"Mystery"},
		  {"id":"c17","name":"_ModerationStatus","displayName":"Approval Status","hidden":true,"readOnly":true,"contentApprovalStatus":{}}
		]}
		""";

	/// <summary>First page of the task items.</summary>
	internal const string TASK_ITEMS_1 = """
		{"value":[
		  {"id":"1","fields":{"@odata.etag":"\"a1,1\"","Title":"Alpha","Notes":"First","Amount":10,"Price":1.5,"Due":"2026-03-01T08:00:00Z","Done":true,"Status":"Open",
							  "Tags":["A","B"],"CustomerLookupId":"3","Related":[{"LookupId":1,"LookupValue":"Alpha"},{"LookupId":2,"LookupValue":"beta"}],
							  "AssignedToLookupId":"6","Link":{"Url":"https://example.com","Description":"Example"},"Total":20,
							  "Mystery":{"Url":"https://example.org/x","Description":"x"},"_ModerationStatus":0}},
		  {"id":"2","fields":{"Title":"beta","Amount":5.5,"Price":"2.25","Done":false,"Status":"Closed","Tags":[],"Total":"float;#11"}}
		],"@odata.nextLink":"https://graph.microsoft.com/v1.0/sites/contoso.sharepoint.com,11111111-1111-1111-1111-111111111111,22222222-2222-2222-2222-222222222222/lists/aaaa/items?$skiptoken=p2"}
		""";

	/// <summary>Second page of the task items.</summary>
	internal const string TASK_ITEMS_2 = """
		{"value":[
		  {"id":"3","fields":{"Title":"Gamma","Status":"Open","Done":"1","Due":"2026-01-15T00:00:00Z"}}
		]}
		""";

	/// <summary>Columns response of other lists.</summary>
	internal const string SIMPLE_COLUMNS = """
		{"value":[
		  {"id":"s1","name":"ID","displayName":"ID","readOnly":true},
		  {"id":"s2","name":"Title","displayName":"Title","text":{}}
		]}
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a handler with site, lists and columns.</summary>
	/// <param name="routes">Adds routes that are checked first.</param>
	/// <returns>Returns the handler.</returns>
	internal static TestGraphHandler CreateHandler(Action<TestGraphHandler>? routes = null)
	{
		TestGraphHandler rval = new();
		routes?.Invoke(rval);
		return rval.Get("sites/contoso.sharepoint.com:/sites/test?", SITE)
				   .Get("sites/" + SITE_ID + "/lists?", LISTS)
				   .Get("sites/" + SITE_ID + "/lists/aaaa/columns", TASK_COLUMNS)
				   .Get("sites/" + SITE_ID + "/lists/", SIMPLE_COLUMNS);
	}


	/// <summary>Creates a handler with site, lists, columns and the task items (two pages; items 1 to 3 directly).</summary>
	/// <param name="routes">Adds routes that are checked first.</param>
	/// <returns>Returns the handler.</returns>
	internal static TestGraphHandler CreateItemHandler(Action<TestGraphHandler>? routes = null)
	{
		string items = ("/v1.0/sites/" + SITE_ID + "/lists/aaaa/items");
		return CreateHandler(h =>
		{
			routes?.Invoke(h);
			h.On(m => m.PathAndQuery.StartsWith(items + "?") && m.PathAndQuery.Contains("$skiptoken=p2"), _ => TestGraphHandler.Json(200, TASK_ITEMS_2));
			h.On(m => m.PathAndQuery.StartsWith(items + "?"), _ => TestGraphHandler.Json(200, TASK_ITEMS_1));
			h.On(m => m.PathAndQuery.StartsWith(items + "/"), m =>
			{
				string id = m.PathAndQuery[(items.Length + 1)..].Split('?')[0];
				using JsonDocument all = JsonDocument.Parse("[" + TASK_ITEMS_1[(TASK_ITEMS_1.IndexOf('[') + 1)..TASK_ITEMS_1.LastIndexOf(']')] + "," +
															TASK_ITEMS_2[(TASK_ITEMS_2.IndexOf('[') + 1)..TASK_ITEMS_2.LastIndexOf(']')] + "]");
				foreach(JsonElement i in all.RootElement.EnumerateArray())
				{
					if(i.GetProperty("id").GetString() == id) { return TestGraphHandler.Json(200, i.GetRawText()); }
				}
				return TestGraphHandler.Json(404, "{\"error\":{\"code\":\"itemNotFound\",\"message\":\"Item not found\"}}");
			});
		});
	}


	/// <summary>Creates a provider that is not open.</summary>
	/// <param name="handler">Handler.</param>
	/// <param name="tokens">Token provider.</param>
	/// <returns>Returns the provider.</returns>
	internal static SharepointProvider CreateProvider(TestGraphHandler handler, ISharepointTokenProvider? tokens = null)
	{
		return new SharepointProvider()
		{
			Name = "test", Site = "https://contoso.sharepoint.com/sites/test", ClientId = "33333333-3333-3333-3333-333333333333",
			TokenProvider = (tokens ?? new TestTokenProvider()), MessageHandler = handler
		};
	}
}
