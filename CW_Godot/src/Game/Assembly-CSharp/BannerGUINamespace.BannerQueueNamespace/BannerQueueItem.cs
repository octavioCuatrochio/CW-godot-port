using CW.Port;
using CW.UI;

namespace BannerGUINamespace.BannerQueueNamespace;

internal class BannerQueueItem : BannerQueueAbstract
{
	protected float speed = 1f;

	protected float initTimer;

	protected bool inited;

	protected AudioClip clip;

	protected GraphicValue GNAME = new GraphicValue();

	protected DoOnce makeScreenshotOnce = new DoOnce();

	protected bool screenableBanner;

	protected ScreenShotEvent screenShotEvent;

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (screenableBanner && makeScreenshotOnce.Do())
		{
			Main.MakeScreenShotWithDelay(0.5f / speed, screenShotEvent);
		}
	}

	public void InitFastTimer(float realTime, float requiredTime)
	{
		if (clip != null)
		{
			Audio.Play(clip);
		}
		GNAME.InitFastTimer(realTime, requiredTime);
	}

	private void InitTimer(float maxTime)
	{
		GNAME.InitTimer(maxTime);
	}

	public override void Init(float speed)
	{
		inited = true;
		if (clip != null)
		{
			Audio.Play(clip);
		}
		base.Init(0f);
	}

	public override void Clear()
	{
		GNAME = new GraphicValue();
		inited = false;
	}

	public override bool Complete()
	{
		return GNAME.Get() < -1f;
	}

	public override bool Inited()
	{
		return inited;
	}
}
