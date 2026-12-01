using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class TimeQueue
{
	private SortedDictionary<float, Action> _vals = new SortedDictionary<float, Action>();

	private float _nextTime;

	private Action _nextAction;

	private bool _off = true;

	public void Update()
	{
		Update(CW.Port.GameTime.time);
	}

	public void Update(float time)
	{
		if (!_off && !(time < _nextTime))
		{
			_nextAction();
			Next(time);
		}
	}

	public void Add(float keyTime, Action action)
	{
		Add(CW.Port.GameTime.time, keyTime, action);
	}

	public void Add(float time, float keyTime, Action action)
	{
		if (time >= keyTime)
		{
			action();
		}
		else if (_off)
		{
			AddToQueue(keyTime, action);
			_off = false;
			Next(time);
		}
		else if (_nextTime < keyTime)
		{
			AddToQueue(keyTime, action);
		}
		else
		{
			AddToQueue(_nextTime, _nextAction);
			_nextTime = keyTime;
			_nextAction = action;
		}
	}

	private void AddToQueue(float keyTime, Action action)
	{
		if (_vals.TryGetValue(keyTime, out var oldAction))
		{
			_vals[keyTime] = () =>
			{
				oldAction();
				action();
			};
		}
		else
		{
			_vals.Add(keyTime, action);
		}
	}

	private void Next(float time)
	{
		while (true)
		{
			if (_vals.Count == 0)
			{
				_off = true;
				break;
			}
			using (SortedDictionary<float, Action>.Enumerator enumerator = _vals.GetEnumerator())
			{
				if (enumerator.MoveNext())
				{
					KeyValuePair<float, Action> current = enumerator.Current;
					_nextTime = current.Key;
					_nextAction = current.Value;
					_vals.Remove(_nextTime);
				}
			}
			if (time > _nextTime)
			{
				_nextAction();
				continue;
			}
			break;
		}
	}
}
