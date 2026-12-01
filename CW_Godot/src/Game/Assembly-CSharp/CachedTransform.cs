using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class CachedTransform
{
	private Transform parent;

	private Vector3 localPosition;

	private Vector3 localEulerAngles;

	private Vector3 localScale;

	public CachedTransform(Transform transform)
	{
		parent = transform.parent;
		localPosition = transform.localPosition;
		localEulerAngles = transform.localEulerAngles;
		localScale = transform.localScale;
	}

	public void Reset(Transform transform)
	{
		transform.parent = parent;
		transform.localPosition = localPosition;
		transform.localEulerAngles = localEulerAngles;
		transform.localScale = localScale;
	}
}
