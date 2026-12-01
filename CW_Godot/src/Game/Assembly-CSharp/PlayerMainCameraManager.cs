using System;
using CW.Port;
using CW.UI;

internal static class PlayerMainCameraManager
{
	private static GameObject _playerMainCamera;

	public static GameObject GetCamera()
	{
		if (_playerMainCamera == null)
		{
			_playerMainCamera = SingletoneForm<PoolManager>.Instance["Player Main Camera"].Spawn();
			if (_playerMainCamera.transform.childCount != 0)
			{
				GameObject gameObject = _playerMainCamera.transform.GetChild(0).gameObject;
				_playerMainCamera.camera.cullingMask |= 1280;
				_playerMainCamera.camera.nearClipPlane = 0.03f;
				if (gameObject != null)
				{
					ComponentCopyPaste.CopyFromTo(gameObject, _playerMainCamera, new Type[6]
					{
						typeof(BloomAndLensFlares),
						typeof(DepthOfField34),
						typeof(AntialiasingAsPostEffect),
						typeof(ColorCorrectionCurves),
						typeof(DesaturateEffect),
						typeof(LightenEffect)
					});
				}
				CW.Port.Object.Destroy(gameObject);
				SunOnGlass.AddTo(_playerMainCamera);
			}
		}
		_playerMainCamera.SetActive(value: true);
		return _playerMainCamera;
	}

	public static void OffCamera()
	{
		_playerMainCamera.SetActive(value: false);
	}
}
