using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/EventFactory")]
internal class EventFactory : SingletoneComponent<EventFactory>
{
	private List<string> _names = new List<string>();

	private List<PoolableBehaviour> _objects = new List<PoolableBehaviour>();

	public static void Register(string name, PoolableBehaviour invoker)
	{
		if (SingletoneComponent<EventFactory>.Instance._names.IndexOf(name) == -1)
		{
			SingletoneComponent<EventFactory>.Instance._objects.Add(invoker);
			SingletoneComponent<EventFactory>.Instance._names.Add(name);
		}
		else
		{
			SingletoneComponent<EventFactory>.Instance._objects[SingletoneComponent<EventFactory>.Instance._names.IndexOf(name)] = invoker;
		}
	}

	public static void Call(string name, object values = null)
	{
		if (SingletoneComponent<EventFactory>.Instance._objects.Count == 0)
		{
			CW.Port.Log.Error("no no no???");
		}
		int num = SingletoneComponent<EventFactory>.Instance._names.IndexOf(name);
		if (num != -1)
		{
			MethodInfo method = SingletoneComponent<EventFactory>.Instance._objects[num].GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			try
			{
				method.Invoke(SingletoneComponent<EventFactory>.Instance._objects[num], new object[1] { values });
				return;
			}
			catch (Exception e)
			{
				Console.exception(e);
				return;
			}
		}
		if (!Peer.Dedicated)
		{
			CW.Port.Log.Warning("Function not found: " + name);
		}
	}
}
