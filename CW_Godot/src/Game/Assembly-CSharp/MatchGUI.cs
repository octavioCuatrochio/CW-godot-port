using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/MatchGUI")]
internal class MatchGUI : Form
{
	public AnimationCurve blink_alpha;

	public AnimationCurve crashedWindow_alpha;

	public AnimationCurve blink_scale;

	public AudioClip bearWin;

	public AudioClip UsecWin;

	private Keyframe[] blink_alphaKeys;

	private Vector3 blink_position = Vector3.zero;

	private GraphicValue blinkGNAME = new GraphicValue();

	private bool bBlinkIsShow;

	private Alpha victoryA = new Alpha();

	private bool bearWins;

	// drawn by the native view (ui/MatchGUI.tscn, CW.UI.MatchView)
	internal GraphicValue BlinkTimer => blinkGNAME;

	internal Vector3 BlinkPosition => blink_position;

	internal Alpha VictoryAlpha => victoryA;

	internal bool BearWins => bearWins;

	public bool isBannerShowed()
	{
		return bBlinkIsShow;
	}

	[Obfuscation(Exclude = true)]
	public void BannerShowed(object obj)
	{
		bBlinkIsShow = true;
	}

	[Obfuscation(Exclude = true)]
	private void Blink(object obj)
	{
		bBlinkIsShow = true;
		Vector3 vector = (Vector3)obj;
		blink_position = vector;
		blinkGNAME.InitTimer(blink_alphaKeys[blink_alphaKeys.Length - 1].time);
	}

	[Obfuscation(Exclude = true)]
	private void ShowRoundEnd(object obj)
	{
		bearWins = (bool)obj;
		victoryA.Show(0.5f, 0f);
		if (bearWins)
		{
			Audio.Play(Vector3.zero, bearWin, -1f, -1f);
		}
		else
		{
			Audio.Play(Vector3.zero, UsecWin, -1f, -1f);
		}
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
		blink_alphaKeys = blink_alpha.keys;
	}

	public override void OnConnected()
	{
		base.OnConnected();
		Clear();
	}

	public override void OnDisconnect()
	{
		base.OnDisconnect();
		Clear();
	}

	public override void Clear()
	{
		base.Clear();
		bBlinkIsShow = false;
		blink_position = Vector3.zero;
		blinkGNAME = new GraphicValue();
		victoryA = new Alpha();
		bearWins = false;
		if ((bool)audio)
		{
			audio.Stop();
		}
	}

	public override void Register()
	{
		EventFactory.Register("Blink", this);
		EventFactory.Register("BannerShowed", this);
		EventFactory.Register("ShowRoundEnd", this);
	}

	public override void OnSpawn()
	{
		Clear();
	}

	public override void OnDie()
	{
		Clear();
	}

	public override void OnRoundStart()
	{
		Clear();
	}

	public override void OnRoundEnd()
	{
	}

	public override void OnMatchStart()
	{
		Clear();
	}
}
