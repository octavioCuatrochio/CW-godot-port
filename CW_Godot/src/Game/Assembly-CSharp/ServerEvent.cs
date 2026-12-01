using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Server/ServerEvent")]
internal class ServerEvent : PoolableBehaviour
{
	protected ServerNetPlayer player;

	protected BaseHttpRequest request;

	public virtual void Initialize(PoolableBehaviour player, params object[] args)
	{
	}

	public virtual void Cancel()
	{
		if (request != null)
		{
			request.Cancel();
			CW.Port.Object.DestroyObject(request);
			request = null;
		}
	}

	[Obfuscation(Exclude = true)]
	protected void OnResponse(string text)
	{
	}

	protected void OnFail(Exception e, string url)
	{
		OnFail(e);
	}

	[Obfuscation(Exclude = true)]
	protected void OnFail(Exception e)
	{
		Console.print(GetType().ToString() + " Error", Color.red);
		Console.exception(e);
	}
}
