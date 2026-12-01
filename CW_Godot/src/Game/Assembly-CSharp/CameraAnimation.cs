using System;
using CW.Port;
using CW.UI;

[Serializable]
public class CameraAnimation
{
	public AnimatedTransform[] animations;

	public AnimatedEvent[] events;

	private bool initialized;

	private Transform root;

	public bool Initialized => initialized;

	public void Initialize(Transform root)
	{
		this.root = root;
		initialized = true;
		for (int i = 0; i < animations.Length; i++)
		{
			animations[i].Initialize(root);
		}
	}

	public void ResetTransform()
	{
		for (int i = 0; i < animations.Length; i++)
		{
			animations[i].ResetTransform();
		}
	}

	public void Evalute(float lastTime, float currentTime)
	{
		for (int i = 0; i < animations.Length; i++)
		{
			animations[i].Evalute(currentTime);
		}
		for (int j = 0; j < events.Length; j++)
		{
			if (events[j].time >= lastTime && events[j].time <= currentTime && (bool)root)
			{
				root.SendMessage(events[j].method, events[j].parameters, SendMessageOptions.RequireReceiver);
			}
		}
	}
}
