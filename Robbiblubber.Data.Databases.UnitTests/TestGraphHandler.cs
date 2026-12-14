namespace Robbiblubber.Data.Databases.UnitTests;

using System.Net;
using System.Text;



/// <summary>This class simulates Microsoft Graph for tests.</summary>
internal sealed class TestGraphHandler: HttpMessageHandler
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Routes.</summary>
	private readonly List<(Func<_Request, bool> Match, Func<_Request, HttpResponseMessage> Respond)> _Routes = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a JSON response.</summary>
	/// <param name="status">Status code.</param>
	/// <param name="json">JSON text.</param>
	/// <param name="headers">Additional headers as name/value pairs.</param>
	/// <returns>Returns the response.</returns>
	internal static HttpResponseMessage Json(int status, string json, params string[] headers)
	{
		HttpResponseMessage rval = new((HttpStatusCode) status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
		for(int i = 0; (i + 1) < headers.Length; i += 2) { rval.Headers.TryAddWithoutValidation(headers[i], headers[i + 1]); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the received requests.</summary>
	internal List<_Request> Requests
	{
		get;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a route.</summary>
	/// <param name="match">Condition.</param>
	/// <param name="respond">Response function.</param>
	/// <returns>Returns this instance.</returns>
	internal TestGraphHandler On(Func<_Request, bool> match, Func<_Request, HttpResponseMessage> respond)
	{
		_Routes.Add((match, respond));
		return this;
	}


	/// <summary>Adds a route for GET requests whose path and query start with a text.</summary>
	/// <param name="pathAndQuery">Start of path and query after <c>/v1.0/</c>.</param>
	/// <param name="json">JSON text.</param>
	/// <returns>Returns this instance.</returns>
	internal TestGraphHandler Get(string pathAndQuery, string json)
	{
		return On(m => (m.Method == "GET") && m.PathAndQuery.StartsWith("/v1.0/" + pathAndQuery, StringComparison.Ordinal), _ => Json(200, json));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] HttpMessageHandler                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		_Request r = new()
		{
			Method = request.Method.Method,
			PathAndQuery = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery),
			Authorization = request.Headers.Authorization?.ToString(),
			Headers = request.Headers.ToDictionary(m => m.Key, m => string.Join(",", m.Value), StringComparer.OrdinalIgnoreCase),
			Body = ((request.Content is null) ? null : await request.Content.ReadAsStringAsync(cancellationToken))
		};
		lock(Requests) { Requests.Add(r); }

		foreach((Func<_Request, bool> match, Func<_Request, HttpResponseMessage> respond) in _Routes)
		{
			if(match(r)) { return respond(r); }
		}
		return Json(404, "{\"error\":{\"code\":\"itemNotFound\",\"message\":\"No route: " + r.PathAndQuery.Replace("\"", "'") + "\"}}");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Request                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes a received request.</summary>
	internal sealed class _Request
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the method.</summary>
		internal string Method
		{
			get; init;
		} = string.Empty;


		/// <summary>Gets the unescaped path and query.</summary>
		internal string PathAndQuery
		{
			get; init;
		} = string.Empty;


		/// <summary>Gets the authorization header.</summary>
		internal string? Authorization
		{
			get; init;
		}


		/// <summary>Gets the headers.</summary>
		internal Dictionary<string, string> Headers
		{
			get; init;
		} = [];


		/// <summary>Gets the body.</summary>
		internal string? Body
		{
			get; init;
		}
	}
}
