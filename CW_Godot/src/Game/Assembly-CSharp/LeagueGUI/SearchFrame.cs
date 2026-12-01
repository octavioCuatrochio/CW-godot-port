using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class SearchFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private IFrame _currentFrame;

	public Timer TIME = new Timer();

	public static Timer Countdown = new Timer();

	public readonly IFrame SearchingFrame = new SearchingBar();

	public readonly IFrame ReadyFrame = new ReadyBar();

	public readonly IFrame MapLoadingFrame = new MapLoadingBar();

	public readonly IFrame PlayersWaitingFrame = new PlayersWaitingBar();

	public readonly IFrame MatchStartFrame = new MatchStartBar();

	public static bool Accepted { get; set; }

	public static Rect SearchFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 120f, 792f, 58f);

	public void SetFrame(IFrame frame)
	{
		_currentFrame = frame;
		_currentFrame.OnStart();
		if (_currentFrame == ReadyFrame)
		{
			TIME.Start();
		}
		if (_currentFrame == MapLoadingFrame)
		{
			Countdown.Start();
		}
	}

	public IFrame GetFrame()
	{
		return _currentFrame;
	}

	public override void OnStart()
	{
		if (_currentFrame == null)
		{
			SetFrame(SearchingFrame);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(SearchFrameRect, LeagueWindow.I.Textures.Gray);
		ui.GuiBeginGroup(SearchFrameRect);
		_currentFrame.Draw(ui);
		ui.GuiEndGroup();
	}

	public override void OnUpdate()
	{
	}
}
