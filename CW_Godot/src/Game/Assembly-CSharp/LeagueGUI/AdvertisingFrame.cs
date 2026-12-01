using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class AdvertisingFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Slide[] _slides;

	private Slide _currentSlide;

	private UiStyle _active;

	private UiStyle _inactive;

	private float _smallBtnWidth;

	private float _smallBtnHeight;

	private int _index;

	private readonly Timer _slideTimer = new Timer();

	private static Rect AdFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 180f, 792f, 600f);

	public override void OnStart()
	{
		SlidesInitialize();
		_inactive = LeagueWindow.I.Styles.InactiveAdBtnStyle;
		_active = LeagueWindow.I.Styles.ActiveAdBtnStyle;
		_smallBtnWidth = _active.normal.background.width;
		_smallBtnHeight = _active.normal.background.height;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiBeginGroup(AdFrameRect);
		ui.DrawTexture(new Rect(0f, 0f, AdFrameRect.width, 315f), LeagueWindow.I.Textures.Gray);
		_currentSlide.DrawSlide(2f, 2f);
		SlideControllButtons();
		ui.GuiEndGroup();
	}

	public override void OnUpdate()
	{
	}

	private void SlidesInitialize()
	{
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			return;
		}
		LeagueInfo.AdInfo[] ads = LeagueWindow.I.LeagueInfo.Ads;
		_slides = new Slide[ads.Length];
		for (int i = 0; i < _slides.Length; i++)
		{
			_slides[i] = new Slide
			{
				Banner = ads[i].AdBanner,
				Title = ads[i].Title,
				Description = ads[i].Description
			};
			if (_currentSlide == null)
			{
				SetCurrentSlide(_slides[i]);
			}
		}
	}

	private void SetCurrentSlide(Slide slide)
	{
		_currentSlide = slide;
		_currentSlide.Awake();
		_slideTimer.Start();
	}

	private void SlideControllButtons()
	{
		for (int i = 0; i < _slides.Length; i++)
		{
			if (_slideTimer.Time > LeagueWindow.I.LeagueInfo.AdShowTime)
			{
				_index = ((_index < _slides.Length - 1) ? (_index + 1) : 0);
				SetCurrentSlide(_slides[_index]);
			}
			if (ui.Button(new Rect(790 - 30 * _slides.Length + 30 * i, 330f, _smallBtnWidth, _smallBtnHeight), string.Empty, (_index != i) ? _inactive : _active) && _currentSlide != _slides[i])
			{
				SetCurrentSlide(_slides[i]);
				_index = i;
			}
		}
	}
}
