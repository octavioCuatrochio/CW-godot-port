using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/UnityHttpRequest")]
internal class UnityHttpRequest : BaseHttpRequest
{
	protected override async CW.Port.Routine DownloadEnumerator(string Url, string post)
	{
		byte[] simplePostData = new byte[1];
		Hashtable headers = new Hashtable();
		lock (HtmlLayer.Cookies)
		{
			for (int i = 0; i < HtmlLayer.Cookies.Count; i++)
			{
				headers.Add("Cookie", HtmlLayer.Cookies[i]);
			}
		}
		if (post != string.Empty)
		{
			www = new CW.Port.WebRequest(Url, Encoding.UTF8.GetBytes(post), headers);
		}
		else
		{
			www = new CW.Port.WebRequest(Url, simplePostData, headers);
		}
		await www;
		if (www.error != null && fail != null)
		{
			fail(new Exception(www.error), Url);
			Downloader.Delete(ref www);
			return;
		}
		if (CVars.n_httpDebug)
		{
			Console.print(www.text, Color.green);
		}
		if (finish != null)
		{
			lock (HtmlLayer.Cookies)
			{
				if (HtmlLayer.Cookies.Count == 0)
				{
					foreach (KeyValuePair<string, string> pair in www.responseHeaders)
					{
						if (pair.Key.Contains("SET-COOKIE"))
						{
							HtmlLayer.Cookies.Add(pair.Value);
						}
					}
				}
			}
			finish(www.text, Url);
		}
		Downloader.Delete(ref www);
		CW.Port.Object.Destroy(this);
	}
}
