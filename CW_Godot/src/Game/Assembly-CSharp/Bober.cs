using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Bober
{
	private const float bobbingAmount = 0.01f;

	public float step = 1.6f;

	private float sum;

	private float boberSum;

	private float nextStep = 1.6f;

	private float waveslice;

	public Quaternion rotation = Quaternion.identity;

	private float k = 1f;

	private float delay;

	private bool GroundedDelayed => delay - (CW.Port.GameTime.realtimeSinceStartup) > 0f;

	public Bober(float step)
	{
		this.step = step;
	}

	public bool NextStep()
	{
		if (sum > nextStep)
		{
			nextStep = sum + step;
			return true;
		}
		return false;
	}

	public void AdvanceStep(Vector3 v, float dt, bool isGrounded, float aimSpeed)
	{
		k -= dt * 3f;
		k = Mathf.Clamp01(k);
		if (isGrounded)
		{
			delay = (CW.Port.GameTime.realtimeSinceStartup) + 0.3f;
		}
		if (GroundedDelayed)
		{
			if (v.magnitude != 0f)
			{
				k += dt * 5f;
			}
			sum += v.magnitude * dt;
			if (sum > step * 2f)
			{
				sum -= step * 2f;
				nextStep -= step * 2f;
			}
			boberSum += v.magnitude * dt * 0.7f;
			if (boberSum > (float)Math.PI * 2f)
			{
				boberSum -= (float)Math.PI * 2f;
			}
		}
	}

	public void Update(float aimSpeed)
	{
		waveslice = Godot.Mathf.Sin(sum / step * (float)Math.PI);
		rotation = Quaternion.Euler(0f, (0f - Godot.Mathf.Sin(boberSum)) * 1.5f * aimSpeed * k, 0f);
	}

	public Vector3 Position1(float aimSpeed)
	{
		return new Vector3(0f, 0f, (0f - Godot.Mathf.Abs(waveslice)) / 20f * aimSpeed) * k;
	}

	public Vector3 Position2(float aimSpeed)
	{
		return new Vector3((0f - waveslice) * 0.01f * aimSpeed, 0f,   /* REWRITE 4.1b-2: local x offset, mirrored */ (0f - waveslice) * 0.01f * 0.3f * aimSpeed - Godot.Mathf.Abs(waveslice) / 20f * aimSpeed) * k;
	}
}
