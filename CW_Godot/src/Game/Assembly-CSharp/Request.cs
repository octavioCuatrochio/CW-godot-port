using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

internal class Request
{
	public string method = "GET";

	public string protocol = "HTTP/1.1";

	public byte[] bytes;

	public Uri uri;

	public static byte[] EOL = new byte[2] { 13, 10 };

	public Response response;

	public bool isDone;

	public int maximumRetryCount = 2;

	public bool acceptGzip;

	public bool useCache;

	public Exception exception;

	public string Text = string.Empty;

	public bool isFile;

	private Dictionary<string, List<string>> headers = new Dictionary<string, List<string>>();

	private static Dictionary<string, string> etags = new Dictionary<string, string>();

	private string str = string.Empty;

	private TcpClient client;

	private int maxTryCount = 2;

	public Request()
	{
	}

	public Request(string method, string uri)
	{
		this.method = method;
		this.uri = new Uri(uri);
	}

	public Request(string method, string uri, bool useCache, bool isFile = false)
	{
		this.method = method;
		this.uri = new Uri(uri);
		this.useCache = useCache;
		this.isFile = isFile;
	}

	public Request(string method, string uri, byte[] bytes, bool isFile = false)
	{
		this.method = method;
		this.uri = new Uri(uri);
		this.bytes = bytes;
		this.isFile = isFile;
	}

	public void AddHeader(string name, string value)
	{
		name = name.ToLower().Trim();
		value = value.Trim();
		if (!headers.ContainsKey(name))
		{
			headers[name] = new List<string>();
		}
		headers[name].Add(value);
	}

	public void SetHeader(string name, string value)
	{
		name = name.ToLower().Trim();
		value = value.Trim();
		if (!headers.ContainsKey(name))
		{
			headers[name] = new List<string>();
		}
		headers[name].Clear();
		headers[name].Add(value);
	}

	public string GetHeader(string name)
	{
		name = name.ToLower().Trim();
		if (!headers.ContainsKey(name))
		{
			return string.Empty;
		}
		return headers[name][0];
	}

	public List<string> GetHeaders(string name)
	{
		name = name.ToLower().Trim();
		if (!headers.ContainsKey(name))
		{
			headers[name] = new List<string>();
		}
		return headers[name];
	}

	public static X509Certificate SelectLocalCertificate(object sender, string targetHost, X509CertificateCollection localCertificates, X509Certificate remoteCertificate, string[] acceptableIssuers)
	{
		Console.WriteLine("Client is selecting ky local certificate.");
		if (acceptableIssuers != null && acceptableIssuers.Length > 0 && localCertificates != null && localCertificates.Count > 0)
		{
			foreach (X509Certificate localCertificate in localCertificates)
			{
				string issuer = localCertificate.Issuer;
				if (Array.IndexOf(acceptableIssuers, issuer) != -1)
				{
					return localCertificate;
				}
			}
		}
		if (localCertificates != null && localCertificates.Count > 0)
		{
			return localCertificates[0];
		}
		return null;
	}

	public static bool ValidateServerCertificate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors sslPolicyErrors)
	{
		return true;
	}

	public void Send()
	{
		isDone = false;
		if (CVars.n_acceptGzip)
		{
			SetHeader("Accept-Encoding", "gzip");
		}
		if (CW.Port.WebArchive.Intercept(this)) return;   // port: live-API record/replay (HISTORY.md (PROGRESS) §2)
		ThreadPool.QueueUserWorkItem(SendCallback);
	}

	private void SendBody()
	{
		int num = 0;
		while (++num < maximumRetryCount)
		{
			if (useCache)
			{
				lock (HtmlLayer.Cookies)
				{
					foreach (string cookie in HtmlLayer.Cookies)
					{
						AddHeader("Cookie", cookie);
					}
				}
				string value = string.Empty;
				if (etags.TryGetValue(uri.AbsoluteUri, out value))
				{
					SetHeader("If-None-Match", value);
				}
			}
			SetHeader("Host", uri.Host);
			client = new TcpClient();
			client.SendTimeout = 30000;
			client.LingerState.LingerTime = 30000;
			client.ReceiveTimeout = 30000;
			client.Connect(uri.Host, uri.Port);
			Stream stream = client.GetStream();
			if (uri.Scheme.ToLower() == "https")
			{
				stream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false, ValidateServerCertificate);
				try
				{
					(stream as SslStream).AuthenticateAsClient(uri.Host);
				}
				catch (Exception ex)
				{
					Console.exception(ex);
					throw ex;
				}
			}
			WriteToStream(stream);
			response = new Response(stream, str);
			client.Close();
			int status = response.status;
			if (status == 301 || status == 302 || status == 307)
			{
				uri = new Uri(response.GetHeader("Location"));
			}
			else
			{
				num = maximumRetryCount;
			}
		}
		if (!useCache)
		{
			return;
		}
		lock (HtmlLayer.Cookies)
		{
			if (HtmlLayer.Cookies.Count == 0)
			{
				HtmlLayer.Cookies = response.GetHeaders("SET-COOKIE");
			}
		}
		string header = response.GetHeader("etag");
		if (header.Length > 0)
		{
			etags[uri.AbsoluteUri] = header;
		}
	}

	private void SendCallback(object state)
	{
		while (!isDone)
		{
			try
			{
				SendBody();
				isDone = true;
			}
			catch (Exception ex)
			{
				client.Close();
				maxTryCount--;
				if (maxTryCount == 0)
				{
					exception = ex;
					isDone = true;
					break;
				}
			}
		}
	}

	private void WriteToStream(Stream outputStream)
	{
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write(Encoding.UTF8.GetBytes(method + " " + uri.PathAndQuery + " " + protocol));
		binaryWriter.Write(EOL);
		foreach (string key in headers.Keys)
		{
			foreach (string item in headers[key])
			{
				binaryWriter.Write(Encoding.UTF8.GetBytes(key));
				binaryWriter.Write(':');
				binaryWriter.Write(' ');
				binaryWriter.Write(Encoding.UTF8.GetBytes(item));
				binaryWriter.Write(EOL);
			}
		}
		if (isFile)
		{
			MemoryStream memoryStream2 = new MemoryStream();
			BinaryWriter binaryWriter2 = new BinaryWriter(memoryStream2);
			binaryWriter2.Write(Encoding.UTF8.GetBytes("--ffeUUzIN7c5D11L9OnBOzpTStFF5YQasiMeyBBgp"));
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(Encoding.UTF8.GetBytes("Content-disposition: form-data; name=\"file1\"; filename=\"screenshot.png\""));
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(Encoding.UTF8.GetBytes("Content-Type: image/png"));
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(Encoding.UTF8.GetBytes("Content-Length: " + bytes.Length));
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(bytes);
			binaryWriter2.Write(EOL);
			binaryWriter2.Write(Encoding.UTF8.GetBytes("--ffeUUzIN7c5D11L9OnBOzpTStFF5YQasiMeyBBgp--"));
			binaryWriter.Write(Encoding.UTF8.GetBytes("Content-Type: multipart/form-data; boundary=\"ffeUUzIN7c5D11L9OnBOzpTStFF5YQasiMeyBBgp\""));
			binaryWriter.Write(EOL);
			binaryWriter.Write(Encoding.UTF8.GetBytes("Content-Length: " + memoryStream2.Length));
			binaryWriter.Write(EOL);
			binaryWriter.Write(EOL);
			memoryStream2.WriteTo(memoryStream);
			memoryStream2.Flush();
		}
		else if (Text.Length > 0 || bytes.Length > 0)
		{
			binaryWriter.Write(Encoding.UTF8.GetBytes("content-type: application/x-www-form-urlencoded"));
			binaryWriter.Write(EOL);
			if (GetHeader("Content-Length") == string.Empty)
			{
				binaryWriter.Write(Encoding.UTF8.GetBytes("content-length: " + bytes.Length));
				binaryWriter.Write(EOL);
				binaryWriter.Write(EOL);
			}
			binaryWriter.Write(bytes);
		}
		else
		{
			binaryWriter.Write(EOL);
		}
		memoryStream.WriteTo(outputStream);
		memoryStream.Flush();
		binaryWriter.Close();
		memoryStream.Close();
	}
}
