using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Hierarchy
{
	public Vector3 pos;

	public Vector3 euler;

	public Transform transform;

	private Hierarchy[] childs;

	public void Init(Transform transform)
	{
		this.transform = transform;
		pos = transform.localPosition;
		euler = transform.localEulerAngles;
		childs = new Hierarchy[transform.GetChildCount()];
		for (int i = 0; i < childs.Length; i++)
		{
			childs[i] = new Hierarchy();
			childs[i].Init(transform.GetChild(i));
		}
	}

	public void Reset()
	{
		transform.localPosition = pos;
		transform.localEulerAngles = euler;
		for (int i = 0; i < childs.Length; i++)
		{
			childs[i].Reset();
		}
	}
}
