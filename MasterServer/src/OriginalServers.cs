using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace CWMaster;

/// Reads a player's profile from the original Contract Wars servers, with the player's own email + password, the way
/// the original client does (HtmlLayer): `init` (login; sig = md5("" + uri), the reply's "ss" is the session secret),
/// then `load` (the profile, zlib body, sig = md5(ss + uri + "json=" + data)) and `adm.php?q=customization/player/load`
/// (weapon mastering, sig = md5(ss + uri)). Read-only: nothing is written there. The credentials are used for these three
/// requests and then dropped: never stored, never logged.
sealed class OriginalServers(string baseUrl, string version)
{
	public sealed record Result(bool Ok, int Code, string Error, long OriginalUserId, JsonObject Profile, JsonObject Mastering);

	public async Task<Result> Fetch(string email, string password)
	{
		using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true, AutomaticDecompression = DecompressionMethods.None };
		using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
		http.DefaultRequestHeaders.UserAgent.ParseAdd("UnityPlayer/4.1.5f1 (http://unity3d.com)");

		JsonObject init;
		try
		{
			string uri = "?action=init&platform=standalone&version=" + version + "&email=" + Uri.EscapeDataString(email)
				+ "&password=" + Uri.EscapeDataString(password) + "&savePass=False&passHashed=False";
			init = JsonNode.Parse(await Post(http, Signed(uri, "", ""), new byte[] { 0 })) as JsonObject;
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
		{
			return new Result(false, 0, "the original servers could not be reached", 0, null, null);
		}
		int code = (int?)init?["result"] ?? -1;
		if (code != 0) return new Result(false, code, code == 1001 ? "the original servers did not accept that email and password" : $"the original servers refused the login (code {code})", 0, null, null);
		string ss = init["ss"]?.ToString() ?? "";
		long.TryParse(init["user_id"]?.ToString(), out long originalId);

		try
		{
			string data = Convert.ToBase64String(Encoding.UTF8.GetBytes(version));
			var profile = JsonNode.Parse(await Post(http, Signed("?action=load", ss, "json=" + data), Zlib(data))) as JsonObject;
			if (profile == null || (int?)profile["result"] != 0 || profile["data"] is not JsonObject)
				return new Result(false, 0, "the original servers did not send the profile", originalId, null, null);
			JsonObject mastering = null;
			try
			{
				mastering = JsonNode.Parse(await Post(http, Signed("adm.php?q=customization/player/load", ss, ""), new byte[] { 0 })) as JsonObject;
				// this reply has no "result": it is the mastering state itself (user_id, mp, mp_exp, mod_states)
				if (mastering?["mod_states"] is not JsonObject) mastering = null;
			}
			catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }   // optional part
			return new Result(true, 0, null, originalId, profile, mastering);
		}
		catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
		{
			return new Result(false, 0, "the original servers stopped answering while sending the profile", originalId, null, null);
		}
	}

	/// HtmlLayer: request_uri + &expire=<server time + 1 h> + &sig=md5(secret + request_uri + post)
	static string Signed(string uri, string secret, string post)
	{
		string full = uri + "&expire=" + (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 3600);
		return full + "&sig=" + Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(secret + full + post))).ToLowerInvariant();
	}

	async Task<string> Post(HttpClient http, string target, byte[] body)
	{
		using var content = new ByteArrayContent(body);
		content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/x-www-form-urlencoded");
		using var res = await http.PostAsync(baseUrl.TrimEnd('/') + "/" + target, content);
		res.EnsureSuccessStatusCode();
		var bytes = await res.Content.ReadAsByteArrayAsync();
		// RequestCompressed / SendCompressed replies are zlib streams; the others plain
		try { using var z = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress); using var o = new MemoryStream(); z.CopyTo(o); return Encoding.UTF8.GetString(o.ToArray()); }
		catch (InvalidDataException) { return Encoding.UTF8.GetString(bytes); }
	}

	static byte[] Zlib(string s)
	{
		using var ms = new MemoryStream();
		using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(Encoding.UTF8.GetBytes(s));
		return ms.ToArray();
	}
}
