using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/DatabaseEvent")]
internal class DatabaseEvent : PoolableBehaviour
{
	public delegate void SomeAction();

	public SomeAction SuccessAction = () =>
	{
	};

	public SomeAction FailedAction = () =>
	{
	};

	public virtual void Initialize(params object[] args)
	{
	}

	protected virtual void OnResponse(string text, string url)
	{
		OnResponse(text);
	}

	protected virtual void OnFail(Exception e, string url)
	{
		CW.Port.Log.Info(url + "\n" + e);
	}

	[Obfuscation(Exclude = true)]
	protected virtual void OnResponse(string text)
	{
		if (CVars.n_httpDebug)
		{
			Console.print("response:" + text);
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void OnFail(Exception e)
	{
		Console.print(GetType().ToString() + " Error, Reload", Color.red);
		Console.exception(e);
	}
}
