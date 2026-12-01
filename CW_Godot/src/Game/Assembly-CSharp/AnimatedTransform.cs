using System;
using CW.Port;
using CW.UI;

[Serializable]
public class AnimatedTransform
{
	[NonSerialized]
	[HideInInspector]
	private Transform transform;

	public string transformName = string.Empty;

	public AnimationCurve x = new AnimationCurve();

	public AnimationCurve y = new AnimationCurve();

	public AnimationCurve z = new AnimationCurve();

	public AnimationCurve ex = new AnimationCurve();

	public AnimationCurve ey = new AnimationCurve();

	public AnimationCurve ez = new AnimationCurve();

	public float MaxTime
	{
		get
		{
			float num = 0f;
			if (x.length != 0 && x[x.length - 1].time > num)
			{
				num = x[x.length - 1].time;
			}
			if (y.length != 0 && y[y.length - 1].time > num)
			{
				num = y[y.length - 1].time;
			}
			if (z.length != 0 && z[z.length - 1].time > num)
			{
				num = z[z.length - 1].time;
			}
			if (ex.length != 0 && ex[ex.length - 1].time > num)
			{
				num = ex[ex.length - 1].time;
			}
			if (ey.length != 0 && ey[ey.length - 1].time > num)
			{
				num = ey[ey.length - 1].time;
			}
			if (ez.length != 0 && ez[ez.length - 1].time > num)
			{
				num = ez[ez.length - 1].time;
			}
			return num;
		}
	}

	public void Initialize(Transform root)
	{
		transform = Utility.FindHierarchy(root, transformName);
	}

	public void ResetTransform()
	{
		if ((bool)transform)
		{
			transform.localPosition = Vector3.zero;
			transform.localEulerAngles = Vector3.zero;
		}
	}

	public void Evalute(float time)
	{
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		if (x.length != 0)
		{
			num = x.Evaluate(time);
		}
		if (y.length != 0)
		{
			num2 = y.Evaluate(time);
		}
		if (z.length != 0)
		{
			num3 = z.Evaluate(time);
		}
		float num4 = 0f;
		float num5 = 0f;
		float num6 = 0f;
		if (ex.length != 0)
		{
			num4 = ex.Evaluate(time);
		}
		if (ey.length != 0)
		{
			num5 = ey.Evaluate(time);
		}
		if (ez.length != 0)
		{
			num6 = ez.Evaluate(time);
		}
		if ((bool)transform)
		{
			transform.localPosition += new Vector3(0f - num, num2, num3);   // REWRITE 4.1b-2: Unity-data curve offset, x mirrored into Godot space
			transform.localEulerAngles += new Vector3(num4, num5, num6);
		}
	}
}
