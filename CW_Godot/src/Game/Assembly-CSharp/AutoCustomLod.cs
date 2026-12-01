using System.Collections;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/AutoCustomLod")]
internal class AutoCustomLod : MonoBehaviour
{
	public bool locked;

	public float k1 = 1f;

	private Renderer[] LODs;

	private int Index
	{
		get
		{
			float num = 0f;
			num = (CameraListener.Camera.transform.position - transform.position).magnitude;
			if (num < CVars.g_lod1Distance * k1)
			{
				return 0;
			}
			if (num > CVars.g_lod2Distance * k1)
			{
				return LODs.Length - 1;
			}
			return (int)((float)(LODs.Length - 1) * (num - CVars.g_lod1Distance * k1) / (CVars.g_lod2Distance * k1 - CVars.g_lod1Distance * k1));
		}
	}

	private void Awake()
	{
		int i;
		for (i = 0; transform.FindChild("LOD" + i) != null; i++)
		{
			transform.FindChild("LOD" + i).renderer.enabled = false;
		}
		LODs = new Renderer[i];
		int num = 0;
		for (i = 0; transform.FindChild("LOD" + i) != null; i++)
		{
			LODs[num++] = transform.FindChild("LOD" + i).renderer;
			transform.FindChild("LOD" + i).renderer.enabled = false;
		}
		Show();
	}

	public void Hide()
	{
		CW.Port.Routine.StopAll(this);
		for (int i = 0; i < LODs.Length; i++)
		{
			LODs[i].enabled = false;
		}
	}

	public void Show()
	{
		if (!locked && !Peer.Dedicated)
		{
			CW.Port.Routine.StopAll(this);
			CW.Port.Routine.Start(this, UpdateLods());
		}
	}

	public void ShowLQ()
	{
		if (locked || Peer.Dedicated)
		{
			return;
		}
		CW.Port.Routine.StopAll(this);
		int num = LODs.Length - 1;
		for (int i = 0; i < LODs.Length; i++)
		{
			if (i == num)
			{
				LODs[i].enabled = true;
			}
			else
			{
				LODs[i].enabled = false;
			}
		}
	}

	private async CW.Port.Routine UpdateLods()
	{
		while (true)
		{
			int index = Index;
			for (int i = 0; i < LODs.Length; i++)
			{
				if (i == index)
				{
					LODs[i].enabled = true;
				}
				else
				{
					LODs[i].enabled = false;
				}
			}
			await CW.Port.Wait.Seconds(1f);
		}
	}
}
