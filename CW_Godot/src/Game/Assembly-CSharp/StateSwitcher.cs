using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class StateSwitcher
{
	public enum State
	{
		off = 0,
		on = 1,
		switchingOff = 3,
		switchingOn = 2
	}

	private AnimationCurve _switchingOn;

	private AnimationCurve _switchingOff;

	private float _switchingOnEnd;

	private float _switchingOffEnd;

	private float t;

	private SortedList<float, Action> _switchingOnList;

	private SortedList<float, Action> _switchingOffList;

	private IEnumerator<KeyValuePair<float, Action>> _caseEnumerator;

	private float _caseTime;

	public State SwitchState { get; private set; }

	public bool On { get; private set; }

	public bool InProcess { get; private set; }

	public float Value { get; private set; }

	public AnimationCurve SwitchingOn
	{
		get
		{
			return _switchingOn;
		}
		set
		{
			if (value != _switchingOn)
			{
				_switchingOn = value;
				_switchingOnEnd = _switchingOn[_switchingOn.length - 1].time;
			}
		}
	}

	public AnimationCurve SwitchingOff
	{
		get
		{
			return _switchingOff;
		}
		set
		{
			if (value != _switchingOff)
			{
				_switchingOff = value;
				_switchingOffEnd = _switchingOff[_switchingOff.length - 1].time;
			}
		}
	}

	public void Process(float deltaTime)
	{
		if (!InProcess)
		{
			return;
		}
		t += deltaTime;
		if (SwitchState == State.switchingOn)
		{
			Value = SwitchingOn.Evaluate(t);
			ProcessCase();
			if (t >= _switchingOnEnd)
			{
				SwitchState = State.on;
				On = true;
				InProcess = false;
			}
		}
		else
		{
			Value = SwitchingOff.Evaluate(t);
			ProcessCase();
			if (t >= _switchingOffEnd)
			{
				SwitchState = State.off;
				On = false;
				InProcess = false;
			}
		}
	}

	public bool Switch(bool on)
	{
		if (on == ((!InProcess) ? On : (!On)))
		{
			return false;
		}
		t = 0f;
		SwitchState = ((!on) ? State.switchingOff : State.switchingOn);
		InProcess = true;
		if (getList(on) != null)
		{
			_caseEnumerator = getList(on).GetEnumerator();
			_caseEnumerator.MoveNext();
			_caseTime = _caseEnumerator.Current.Key;
		}
		return true;
	}

	public void ForceSwitch(bool on)
	{
		t = 0f;
		SwitchState = (on ? State.on : State.off);
		On = on;
		InProcess = false;
	}

	public void AddCase(float time, Action Func, bool switchingOn)
	{
		if (getList(switchingOn) == null)
		{
			if (switchingOn)
			{
				_switchingOnList = new SortedList<float, Action>();
			}
			else
			{
				_switchingOffList = new SortedList<float, Action>();
			}
		}
		getList(switchingOn).Add(time, Func);
	}

	private SortedList<float, Action> getList(bool on)
	{
		return (!on) ? _switchingOffList : _switchingOnList;
	}

	private void ProcessCase()
	{
		if (_caseEnumerator != null && _caseTime < t)
		{
			_caseEnumerator.Current.Value();
			if (_caseEnumerator.MoveNext())
			{
				_caseTime = _caseEnumerator.Current.Key;
			}
			else
			{
				_caseEnumerator = null;
			}
		}
	}
}
