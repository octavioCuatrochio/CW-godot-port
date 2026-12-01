using System;
using System.Collections;
using CW.Port;
using CW.UI;

internal class MipmapCheck : MonoBehaviour
{
	private Texture2D _genTexture;

	private Texture2D _realTexture;

	private Texture2D _drawTexture;

	private float _timer;

	private Color minColorAccuracy = new Color(0.05f, 0.05f, 0.05f, 1f);

	public MeshRenderer BoardmeshRenderer;

	private static MipmapCheck I;

	private void Awake()
	{
		if (I == null)
		{
			I = this;
		}
	}

	public static void Check()
	{
		if ((bool)I && Environment.OSVersion.Platform != PlatformID.Unix)
		{
			CW.Port.Routine.Start(I, I.StartCheck());
		}
	}

	private bool IsEuqal(Color col1, Color col2)
	{
		Color color = col1 - col2;
		if (Godot.Mathf.Abs(color.r) > minColorAccuracy.r || Godot.Mathf.Abs(color.b) > minColorAccuracy.r || Godot.Mathf.Abs(color.g) > minColorAccuracy.r)
		{
			return false;
		}
		return true;
	}

	private async CW.Port.Routine StartCheck()
	{
		await CW.Port.Wait.Seconds(1f);
		if (_realTexture == null)
		{
			_realTexture = new Texture2D(16, 16, TextureFormat.ARGB32, mipmap: false);
		}
		_genTexture = GenerateSuperTex(6, Color.blue, Color.yellow);
		BoardmeshRenderer.materials[0].mainTexture = _genTexture;
		await CW.Port.Wait.EndOfFrame;
		RenderTexture.active = camera.targetTexture;
		camera.Render();
		_realTexture.ReadPixels(new Rect(0f, 0f, _realTexture.width, _realTexture.height), 0, 0);
		_realTexture.Apply();
		await CW.Port.Wait.EndOfFrame;
		if (IsEuqal(_realTexture.GetPixel(1, 1), Color.yellow))
		{
			if (CVars.CaptureMipMapScreen && Main.IsGameLoaded)
			{
				CW.Port.Routine.Start(this, SendScreenShot());
			}
			SetViolation();
		}
		await CW.Port.Wait.Frame;
	}

	private void SetViolation()
	{
		Main.UserInfo.Violation.Value |= 2;
		HtmlLayer.RequestCompressed("?action=awh&user_id=" + Main.UserInfo.userID, (string text, string url) =>
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.id0, Language.MipmapCheckFailCaption, Language.MipmapCheckFailDescription, PopupState.information, isError: false, Closable: true, "ExitGame", string.Empty));
		}, null, string.Empty, string.Empty);
	}

	private async CW.Port.Routine SendScreenShot()
	{
		await CW.Port.Wait.Seconds(10f);
		Texture2D capturedTexture = Utility.CaptureCustomScreenshot(CW.Port.Display.width, CW.Port.Display.height);
		await CW.Port.Wait.EndOfFrame;
		HtmlLayer.SendFile(string.Concat("awh/?user_id=", Main.UserInfo.userID, "&type=screen"), capturedTexture.EncodeToPNG());
		await CW.Port.Wait.EndOfFrame;
		HtmlLayer.SendFile(string.Concat("awh/?user_id=", Main.UserInfo.userID, "&type=prefab"), _realTexture.EncodeToPNG());
		await CW.Port.Wait.Seconds(10f);
	}

	private static Texture2D GenerateSuperTex(int mips, Color32 ok, Color32 notOk)
	{
		int num = 1 << mips;
		Texture2D texture2D = new Texture2D(num, num, TextureFormat.RGB24, mipmap: true);
		texture2D.filterMode = FilterMode.Point;
		for (int i = 0; i <= mips; i++)
		{
			int num2 = num >> i;
			Color32[] array = new Color32[num2 * num2];
			if (i < 4)
			{
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = ok;
				}
			}
			else
			{
				for (int k = 0; k < array.Length; k++)
				{
					array[k] = notOk;
				}
			}
			texture2D.SetPixels32(array, i);
		}
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}
}
