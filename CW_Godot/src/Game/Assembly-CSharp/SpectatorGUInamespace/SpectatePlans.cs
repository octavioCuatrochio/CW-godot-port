using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class SpectatePlans : SpectateState
{
	private CamSpectator controller;

	private SpecCamera[] cameras;

	private int cameraIndex;

	public SpectatePlans(CamSpectator controller)
	{
		this.controller = controller;
	}

	private void EnableCamera(SpecCamera camera)
	{
		if (camera != null)
		{
			camera.enabled = true;
			camera.camera.enabled = true;
		}
	}

	private void DisableCamera(SpecCamera camera)
	{
		camera.enabled = false;
		camera.camera.enabled = false;
	}

	public override void next()
	{
		base.next();
		DisableCamera(cameras[cameraIndex]);
		cameraIndex++;
		if (cameraIndex == cameras.Length)
		{
			cameraIndex = 0;
		}
		EnableCamera(cameras[cameraIndex]);
		CameraListener.ChangeTo(cameras[cameraIndex].gameObject);
	}

	public override void OnConnected()
	{
		base.OnConnected();
		cameras = (SpecCamera[])Object.FindObjectsOfType(typeof(SpecCamera));
		cameraIndex = (int)(Random.value * (float)cameras.Length);
		for (int i = 0; i < cameras.Length; i++)
		{
			DisableCamera(cameras[i]);
			cameras[i].camera.depth = 0f;
		}
	}

	public override void Enable()
	{
		base.Enable();
		if (cameras != null)
		{
			EnableCamera(cameras[cameraIndex]);
			CameraListener.ChangeTo(cameras[cameraIndex].gameObject);
		}
	}

	public override void Disable()
	{
		base.Disable();
		if (cameras != null && cameras[cameraIndex] != null)
		{
			DisableCamera(cameras[cameraIndex]);
		}
	}
}
