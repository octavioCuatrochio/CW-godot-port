using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal abstract class AbstractClanPage : IClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	protected string SearchTerm = string.Empty;

	public virtual void OnStart()
	{
	}

	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}

	public virtual void OnUpdate()
	{
	}

	public virtual void Clear()
	{
	}

	protected string Search()
	{
		int num = 173;
		int num2 = 56;
		ui.DrawTexture(new Rect(num, num2 + 1, CarrierGUI.I.ratingRecord[15].width, CarrierGUI.I.ratingRecord[15].height), CarrierGUI.I.ratingRecord[15]);
		int textMaxSize = MainGUI.Instance.textMaxSize;
		MainGUI.Instance.textMaxSize = 40;
		int textSize = ((SearchTerm.Length <= 25) ? 15 : 10);
		SearchTerm = ui.TextField(new Rect(num + 8, num2, 180f, 25f), SearchTerm, textSize, "#FFFFFF", TextAnchor.MiddleCenter, editable: true, selectable: true);
		MainGUI.Instance.textMaxSize = textMaxSize;
		if (SearchTerm == string.Empty)
		{
			UiState.enabled = false;
		}
		if (ui.Button(new Rect(num + 191, num2, 32f, 24f), string.Empty, CarrierGUI.I.RatingStyles.RatingOnlineBtn))
		{
			return SearchTerm;
		}
		UiState.enabled = true;
		ui.DrawTexture(new Rect(num + 198, num2 + 4, CarrierGUI.I.ratingRecord[17].width, CarrierGUI.I.ratingRecord[17].height), CarrierGUI.I.ratingRecord[17]);
		return string.Empty;
	}
}
