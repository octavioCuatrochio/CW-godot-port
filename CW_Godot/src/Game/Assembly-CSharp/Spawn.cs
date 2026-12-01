using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Spawn
{
	public Vector3 pos;

	public Vector3 euler;

	public Spawn()
	{
	}

	public Spawn(SpawnPoint point)
	{
		pos = point.transform.position;
		euler = point.transform.eulerAngles;
	}
}
