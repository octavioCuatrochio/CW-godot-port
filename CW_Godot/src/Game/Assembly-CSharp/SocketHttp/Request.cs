using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using CW.Port;
using CW.UI;

namespace SocketHttp;

internal class Request
{
	public static bool DebugLog = false;

	private static string _cookieString = string.Empty;

	private static byte[] EOL = new byte[2] { 13, 10 };

	private MemoryStream _rawHeaders = new MemoryStream();

	private byte[] bytesBuffer = new byte[1024];

	private Header ContentLenght = new Header("Content-Length");

	private Header HeaderTransferEncoding = new Header("Transfer-Encoding", "chunked");

	private Header SetCookie = new Header("Set-Cookie");

	private TcpClient client;

	private Body Body;

	private HexString HexString = new HexString();

	private bool _doneRequest;

	private ParseItem EndOfHeader = new ParseItem("\r\n\r\n");

	private Uri uri;

	private string _method = string.Empty;

	private bool _isFile;

	private byte[] _data = new byte[0];

	private MemoryStream _debugStream = new MemoryStream();

	private int _connectTry = 10;

	public string DebugResponce => Encoding.UTF8.GetString(_debugStream.ToArray());

	public Body Responce => Body;

	public bool Done => _doneRequest;

	public string RawHeaders => Encoding.UTF8.GetString(_rawHeaders.ToArray());

	public void Post(string url, string text)
	{
		Post(url, Encoding.UTF8.GetBytes(text));
	}

	public void Post(string url, byte[] data)
	{
		Raw("POST", url, data);
	}

	public void Get(string url)
	{
		Raw("GET", url, null);
	}

	public void PostFile(string url, byte[] data)
	{
		Raw("POST", url, data, file: true);
	}

	private void OnConnected(IAsyncResult ar)
	{
		try
		{
			TcpClient tcpClient = (TcpClient)ar.AsyncState;
			tcpClient.EndConnect(ar);
		}
		catch (Exception ex)
		{
			Body = new ErrorBody(ex.ToString());
			_doneRequest = true;
			CW.Port.Log.Error(ex);
		}
		SendRequest(this);
	}

	private void Raw(string method, string url, byte[] data, bool file = false)
	{
		_data = data;
		_method = method;
		_isFile = file;
		uri = new Uri(url);
		client = new TcpClient();
		client.SendTimeout = 30000;
		client.LingerState.LingerTime = 30000;
		client.ReceiveTimeout = 30000;
		try
		{
			client.BeginConnect(uri.Host, uri.Port, OnConnected, client);
		}
		catch (Exception ex)
		{
			CW.Port.Log.Error(ex);
			Body = new ErrorBody(ex.ToString());
			_doneRequest = true;
			client.Close();
		}
	}

	private void SendRequest(object state)
	{
		string empty = string.Empty;
		MemoryStream memoryStream = new MemoryStream();
		Stream stream;
		if (uri.Scheme.ToLower() == "https")
		{
			SslStream sslStream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false, ValidateServerCertificate);
			sslStream.AuthenticateAsClient(uri.Host);
			stream = sslStream;
		}
		else
		{
			stream = client.GetStream();
		}
		string text = empty;
		empty = text + _method + " " + uri.PathAndQuery + " HTTP/1.1\r\n";
		empty = empty + "Host: " + uri.Host + "\r\n";
		if (!string.IsNullOrEmpty(_cookieString))
		{
			empty = empty + "Cookie: " + _cookieString + "\r\n";
		}
		byte[] bytes = Encoding.UTF8.GetBytes(empty);
		memoryStream.Write(bytes, 0, bytes.Length);
		if (_data != null)
		{
			if (_isFile)
			{
				SendFile(memoryStream, _data);
			}
			else
			{
				SendData(memoryStream, _data);
			}
		}
		else
		{
			memoryStream.Write(EOL, 0, EOL.Length);
		}
		memoryStream.WriteTo(stream);
		stream.BeginRead(bytesBuffer, 0, bytesBuffer.Length, ReadCallback, stream);
	}

	private void ReadCallback(IAsyncResult ar)
	{
		Stream stream = (Stream)ar.AsyncState;
		stream.EndRead(ar);
		_debugStream.Write(bytesBuffer, 0, bytesBuffer.Length);
		for (int i = 0; i < bytesBuffer.Length; i++)
		{
			if (EndOfHeader.Parse(bytesBuffer[i]))
			{
				if (ContentLenght.Complete)
				{
					if (Body == null)
					{
						int result = 0;
						int.TryParse(ContentLenght.HeaderValue, out result);
						Body = new Body(result);
						continue;
					}
					if (Body.Parse(bytesBuffer[i]))
					{
						if (DebugLog)
						{
							CW.Port.Log.Info("<--Done: " + Body.Lenght + " \n" + DebugResponce);
						}
						SaveCookie(SetCookie.HeaderValue);
						client.Close();
						_doneRequest = true;
						return;
					}
				}
				if (!HeaderTransferEncoding.Complete || !HeaderTransferEncoding.EqualValue)
				{
					continue;
				}
				if (Body == null)
				{
					int intValue = HexString.IntValue;
					Body = new ChunkedBody();
				}
				else if (Body.Parse(bytesBuffer[i]))
				{
					if (DebugLog)
					{
						CW.Port.Log.Info("<--Done: " + Body.Lenght + " \n" + DebugResponce);
					}
					SaveCookie(SetCookie.HeaderValue);
					client.Close();
					_doneRequest = true;
					return;
				}
			}
			else
			{
				_rawHeaders.WriteByte(bytesBuffer[i]);
				SetCookie.Parse(bytesBuffer[i]);
				ContentLenght.Parse(bytesBuffer[i]);
				HeaderTransferEncoding.Parse(bytesBuffer[i]);
			}
		}
		bytesBuffer = new byte[1];
		stream.BeginRead(bytesBuffer, 0, bytesBuffer.Length, ReadCallback, stream);
	}

	private bool ValidateServerCertificate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors sslPolicyErrors)
	{
		return true;
	}

	private void SaveCookie(string cookie)
	{
		if (!string.IsNullOrEmpty(cookie))
		{
			string[] array = cookie.Split(';');
			if (array != null && array.Length > 0 && _cookieString != array[0])
			{
				_cookieString = array[0].Trim();
			}
		}
	}

	private void SendFile(Stream sendStream, byte[] bytes)
	{
		BinaryWriter binaryWriter = new BinaryWriter(sendStream);
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter2 = new BinaryWriter(memoryStream);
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
		binaryWriter.Write(Encoding.UTF8.GetBytes("Content-Length: " + memoryStream.Length));
		binaryWriter.Write(EOL);
		binaryWriter.Write(EOL);
		memoryStream.WriteTo(sendStream);
		memoryStream.Flush();
		binaryWriter2.Close();
		memoryStream.Close();
	}

	private void SendData(Stream sendStream, byte[] bytes)
	{
		BinaryWriter binaryWriter = new BinaryWriter(sendStream);
		if (bytes.Length > 0)
		{
			binaryWriter.Write(Encoding.UTF8.GetBytes("content-type: application/x-www-form-urlencoded"));
			binaryWriter.Write(EOL);
			binaryWriter.Write(Encoding.UTF8.GetBytes("content-length: " + bytes.Length));
			binaryWriter.Write(EOL);
			binaryWriter.Write(EOL);
			binaryWriter.Write(bytes);
		}
		else
		{
			binaryWriter.Write(EOL);
		}
	}
}
