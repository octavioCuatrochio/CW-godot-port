using System.Collections;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/BaseHttpRequest")]
internal class BaseHttpRequest : MonoBehaviour
{
	protected CW.Port.WebRequest www;

	protected RequestFailed fail;

	protected RequestFinished finish;

	public void Init(RequestFinished finish, RequestFailed fail, string url = "")
	{
		this.finish = finish;
		this.fail = fail;
		this.fail = fail;
	}

	public void Download(string url, string post = "")
	{
		if (CVars.n_httpDebug)
		{
			Console.print(url, Color.yellow);
			if (post != string.Empty)
			{
				Console.print(post, new Color(0.25f, 0.5f, 0.1f, 1f));
			}
		}
		CW.Port.Routine.Start(this, DownloadEnumerator(url, post));
	}

	public void Cancel()
	{
		CW.Port.Routine.StopAll(this);
		CW.Port.Invokes.CancelInvoke(this);
	}

	protected virtual async CW.Port.Routine DownloadEnumerator(string Url, string post)
	{
		Request request = new Request("POST", Url, useCache: true);
		request.acceptGzip = true;
		request.Text = post;
		request.Send();
		while (!request.isDone)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		if (request.exception != null && fail != null)
		{
			CW.Port.Log.Info(Url);
			fail(request.exception, Url);
			return;
		}
		await CW.Port.Wait.EndOfFrame;
		if (CVars.n_httpDebug)
		{
			Console.print(request.response.Text, Color.green);
		}
		if (finish != null)
		{
			finish(request.response.Text, Url);
		}
		Object.Destroy(this);
	}
}
