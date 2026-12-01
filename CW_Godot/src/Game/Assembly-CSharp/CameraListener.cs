using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/CameraListener")]
internal class CameraListener : SingletoneForm<CameraListener>
{
	private new Camera camera;

	public static Camera Camera => SingletoneForm<CameraListener>.Instance.camera;

	public static AudioListener Listener => Audio.Listener;

	public static void ChangeTo(GameObject obj)
	{
		if (SingletoneForm<CameraListener>.Instance.camera != null)
		{
			Disable(SingletoneForm<CameraListener>.Instance.camera.gameObject);
		}
		Audio.ChangeListener(obj.GetComponent<AudioListener>());
		SingletoneForm<CameraListener>.Instance.camera = obj.camera;
		OnProfileChanged();
	}

	public static void Enable(GameObject obj)
	{
		Camera[] array = new Camera[0];
		BloomAndLensFlares[] array2 = new BloomAndLensFlares[0];
		ColorCorrectionCurves[] array3 = new ColorCorrectionCurves[0];
		DepthOfField34[] array4 = new DepthOfField34[0];
		AntialiasingAsPostEffect[] array5 = new AntialiasingAsPostEffect[0];
		Vignetting[] array6 = new Vignetting[0];
		if ((bool)obj.GetComponentInChildren<Camera>())
		{
			array = obj.GetComponentsInChildren<Camera>();
		}
		if ((bool)obj.GetComponentInChildren<BloomAndLensFlares>())
		{
			array2 = obj.GetComponentsInChildren<BloomAndLensFlares>();
		}
		if ((bool)obj.GetComponentInChildren<ColorCorrectionCurves>())
		{
			array3 = obj.GetComponentsInChildren<ColorCorrectionCurves>();
		}
		if ((bool)obj.GetComponentInChildren<DepthOfField34>())
		{
			array4 = obj.GetComponentsInChildren<DepthOfField34>();
		}
		if ((bool)obj.GetComponentInChildren<AntialiasingAsPostEffect>())
		{
			array5 = obj.GetComponentsInChildren<AntialiasingAsPostEffect>();
		}
		if ((bool)obj.GetComponentInChildren<Vignetting>())
		{
			array6 = obj.GetComponentsInChildren<Vignetting>();
		}
		SunOnGlass[] componentsInChildren = obj.GetComponentsInChildren<SunOnGlass>();
		SunShafts[] componentsInChildren2 = obj.GetComponentsInChildren<SunShafts>();
		for (int i = 0; i < array.Length; i++)
		{
			float[] layerCullDistances = array[i].layerCullDistances;
			layerCullDistances[21] = Main.UserInfo.settings.graphics.SmallDistance;
			layerCullDistances[24] = Main.UserInfo.settings.graphics.SmallDistance;
			array[i].layerCullDistances = layerCullDistances;
			array[i].ResetAspect();
			array[i].enabled = true;
		}
		if (Main.UserInfo.settings.graphics.PostEffects && Main.UserInfo.settings.graphics.Level != QualityLevelUser.VeryLow)
		{
			for (int j = 0; j < componentsInChildren.Length; j++)
			{
				componentsInChildren[j].Settings = 2;
			}
			for (int k = 0; k < componentsInChildren2.Length; k++)
			{
				componentsInChildren2[k].enabled = true;
				if (Main.UserInfo.settings.graphics.LightingQ == Quality.high)
				{
					componentsInChildren2[k].resolution = SunShaftsResolution.Normal;
				}
				else if (Main.UserInfo.settings.graphics.LightingQ == Quality.max)
				{
					componentsInChildren2[k].resolution = SunShaftsResolution.Normal;
				}
				else
				{
					componentsInChildren2[k].resolution = SunShaftsResolution.Low;
				}
			}
			for (int l = 0; l < array2.Length; l++)
			{
				array2[l].enabled = true;
			}
			for (int m = 0; m < array3.Length; m++)
			{
				array3[m].enabled = true;
			}
			for (int n = 0; n < array4.Length; n++)
			{
				if (Main.UserInfo.settings.disableBlur)
				{
					array4[n].enabled = false;
				}
				else
				{
					array4[n].enabled = false;
				}
			}
			for (int num = 0; num < array5.Length; num++)
			{
				array5[num].Mode = AAMode.FXAA2;
				array5[num].enabled = true;
			}
			for (int num2 = 0; num2 < array6.Length; num2++)
			{
				array6[num2].enabled = true;
			}
		}
		else
		{
			for (int num3 = 0; num3 < componentsInChildren.Length; num3++)
			{
				componentsInChildren[num3].Settings = ((Main.UserInfo.settings.graphics.Level != QualityLevelUser.VeryLow) ? 1 : 0);
			}
			for (int num4 = 0; num4 < componentsInChildren2.Length; num4++)
			{
				componentsInChildren2[num4].enabled = false;
			}
			for (int num5 = 0; num5 < array2.Length; num5++)
			{
				array2[num5].enabled = false;
			}
			for (int num6 = 0; num6 < array3.Length; num6++)
			{
				array3[num6].enabled = false;
			}
			for (int num7 = 0; num7 < array4.Length; num7++)
			{
				array4[num7].enabled = false;
			}
			for (int num8 = 0; num8 < array5.Length; num8++)
			{
				array5[num8].Mode = AAMode.FXAA2;
				array5[num8].enabled = true;
			}
			for (int num9 = 0; num9 < array6.Length; num9++)
			{
				array6[num9].enabled = false;
			}
		}
	}

	public static void Disable(GameObject obj)
	{
		Camera[] array = new Camera[0];
		BloomAndLensFlares[] array2 = new BloomAndLensFlares[0];
		ColorCorrectionCurves[] array3 = new ColorCorrectionCurves[0];
		DepthOfField34[] array4 = new DepthOfField34[0];
		AntialiasingAsPostEffect[] array5 = new AntialiasingAsPostEffect[0];
		Vignetting[] array6 = new Vignetting[0];
		if ((bool)obj.GetComponentInChildren<Camera>())
		{
			array = obj.GetComponentsInChildren<Camera>();
		}
		if ((bool)obj.GetComponentInChildren<BloomAndLensFlares>())
		{
			array2 = obj.GetComponentsInChildren<BloomAndLensFlares>();
		}
		if ((bool)obj.GetComponentInChildren<ColorCorrectionCurves>())
		{
			array3 = obj.GetComponentsInChildren<ColorCorrectionCurves>();
		}
		if ((bool)obj.GetComponentInChildren<DepthOfField34>())
		{
			array4 = obj.GetComponentsInChildren<DepthOfField34>();
		}
		if ((bool)obj.GetComponentInChildren<AntialiasingAsPostEffect>())
		{
			array5 = obj.GetComponentsInChildren<AntialiasingAsPostEffect>();
		}
		if ((bool)obj.GetComponentInChildren<Vignetting>())
		{
			array6 = obj.GetComponentsInChildren<Vignetting>();
		}
		SunOnGlass[] componentsInChildren = obj.GetComponentsInChildren<SunOnGlass>();
		SunShafts[] componentsInChildren2 = obj.GetComponentsInChildren<SunShafts>();
		for (int i = 0; i < array.Length; i++)
		{
			if (BIT.AND(array[i].cullingMask, 1 << LayerMask.NameToLayer("AWH")))
			{
				array[i].cullingMask ^= 1 << LayerMask.NameToLayer("AWH");
			}
			array[i].enabled = false;
		}
		for (int j = 0; j < componentsInChildren.Length; j++)
		{
			componentsInChildren[j].Settings = 0;
		}
		for (int k = 0; k < componentsInChildren2.Length; k++)
		{
			componentsInChildren2[k].enabled = false;
		}
		for (int l = 0; l < array2.Length; l++)
		{
			array2[l].enabled = false;
		}
		for (int m = 0; m < array3.Length; m++)
		{
			array3[m].enabled = false;
		}
		for (int n = 0; n < array4.Length; n++)
		{
			array4[n].enabled = false;
		}
		for (int num = 0; num < array5.Length; num++)
		{
			array5[num].enabled = true;
		}
		for (int num2 = 0; num2 < array6.Length; num2++)
		{
			array6[num2].enabled = false;
		}
	}

	public static void OnProfileChanged()
	{
		Enable(SingletoneForm<CameraListener>.Instance.camera.gameObject);
	}

	public override void OnDisconnect()
	{
		if ((bool)Main.GUIObject)
		{
			ChangeTo(Main.GUIObject);
		}
	}
}
