using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[Serializable]
internal class Invoker : Convertible, ReusableClass<Invoker>
{
	public InvokerState state = new InvokerState();

	public MonoBehaviour mono;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		state.Convert(dict, isWrite);
	}

	public void Init(MonoBehaviour mono)
	{
		this.mono = mono;
	}

	public void Tick(float dt)
	{
		for (int i = 0; i < state.keys.Length; i++)
		{
			state.keys[i].elapsed -= dt;
		}
		for (int j = 0; j < state.keys.Length; j++)
		{
			if (state.keys[j].elapsed < 0f)
			{
				if ((bool)mono)
				{
					string name = state.keys[j].name;
					MethodInfo method = mono.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					method.Invoke(mono, null);
				}
				state.keys.RemoveAt(j);
				j = -1;
			}
		}
	}

	public void Invoke(string name, float time, bool cancel = false)
	{
		if (cancel)
		{
			CancelInvoke(name);
		}
		eCache.InvokerStateKey.Clear();
		eCache.InvokerStateKey.name = name;
		eCache.InvokerStateKey.elapsed = time;
		state.keys.Add(eCache.InvokerStateKey);
	}

	public bool IsInvoking(string name)
	{
		for (int i = 0; i < state.keys.Length; i++)
		{
			if (state.keys[i].name == name)
			{
				return true;
			}
		}
		return false;
	}

	public float InvokeTime(string name)
	{
		for (int i = 0; i < state.keys.Length; i++)
		{
			if (state.keys[i].name == name)
			{
				return state.keys[i].elapsed;
			}
		}
		return -1f;
	}

	public void CancelInvoke()
	{
		state.keys.Clear();
	}

	public void CancelInvoke(string name)
	{
		for (int i = 0; i < state.keys.Length; i++)
		{
			if (state.keys[i].name == name)
			{
				state.keys.RemoveAt(i);
				i = -1;
			}
		}
	}

	public void ListOfInvocation()
	{
		for (int i = 0; i < state.keys.Length; i++)
		{
			CW.Port.Log.Info(state.keys[i].name);
		}
	}

	public void Clone(Invoker i)
	{
		state.Clone(i.state);
		mono = i.mono;
	}

	public void Clear()
	{
		state.Clear();
		mono = null;
	}
}
