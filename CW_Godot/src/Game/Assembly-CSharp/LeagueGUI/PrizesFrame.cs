using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class PrizesFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture2D _back;

	private readonly Texture2D[] _medals = new Texture2D[3];

	private string _prizes;

	private List<int> prizesAmount = new List<int>();

	private List<bool> prizesCurrency = new List<bool>();

	private List<string> prizesPlace = new List<string>();

	private Rect PrizesFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 420f, 394f, 170f);

	public override void OnStart()
	{
		_back = LeagueWindow.I.Textures.PrizePlaceBack;
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			return;
		}
		for (int i = 0; i < _medals.Length; i++)
		{
			_medals[i] = LeagueWindow.I.LeagueInfo.SeasonPrizes[i].AwardIcon;
		}
		foreach (LeagueInfo.SeasonPrize seasonPrize in LeagueWindow.I.LeagueInfo.SeasonPrizes)
		{
			prizesAmount.Add(seasonPrize.Amount);
			prizesCurrency.Add(seasonPrize.IsGp);
		}
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " " + "1" : "1 " + Language.LeaguePlace);
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " " + "2" : "2 " + Language.LeaguePlace);
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " " + "3" : "3 " + Language.LeaguePlace);
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " " + "4-10" : "4-10 " + Language.LeaguePlace);
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " " + "11-100" : "11-100 " + Language.LeaguePlace);
		prizesPlace.Add(SpanishText.Active ? char.ToUpper(Language.LeaguePlace[0]) + Language.LeaguePlace.Substring(1) + " 101-300" : "101-300 " + Language.LeaguePlace);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiBeginGroup(PrizesFrameRect);
		ui.DrawTexture(new Rect(0f, 0f, PrizesFrameRect.width, 20f), LeagueWindow.I.Textures.Black);
		ui.DrawTexture(new Rect(0f, 20f, PrizesFrameRect.width, PrizesFrameRect.height - 20f), LeagueWindow.I.Textures.Gray);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleLeft;
		_prizes = ((!LeagueWindow.I.LeagueInfo.Offseason) ? Language.LeagueCurrentPrizes : Language.LeagueFuturePrizes);
		ui.Label(new Rect(5f, 4f, 50f, 14f), _prizes, LeagueWindow.I.Styles.BrownLabel);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleCenter;
		ui.DrawTexture(new Rect(5f, 110f, PrizesFrameRect.width - 10f, 1f), MainGUI.Instance.black);
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(0f, 60f, PrizesFrameRect.width, 20f), Helpers.ColoredText(Language.LeagueUnknown, "#bfbfbf"), LeagueWindow.I.Styles.WhiteLabel16);
			ui.Label(new Rect(0f, 80f, PrizesFrameRect.width, 20f), Helpers.ColoredText(Language.LeagueOffSeason, "#bfbfbf"), LeagueWindow.I.Styles.WhiteLabel16);
			LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleLeft;
		}
		else
		{
			for (byte b = 0; b < _medals.Length; b++)
			{
				ui.DrawTexture(new Rect(30 + b * 120, 25f, _back.width, _back.height), _back);
				ui.DrawTexture(new Rect(30 + b * 120, 115f, _back.width, _back.height), _back);
				ui.Label(new Rect(30 + b * 120, 26f, _back.width, _back.height), prizesPlace[b], LeagueWindow.I.Styles.BlackLabel);
				ui.DrawTexture(new Rect(50 + b * 120, 40f, _medals[b].width, _medals[b].height), _medals[b]);
				ui.Label(new Rect(30 + b * 120, 85f, 50f, 24f), prizesAmount[b].ToString(), LeagueWindow.I.Styles.GPLabel);
				ui.DrawTexture(new Rect(80 + b * 120, 86f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
			}
			Texture2D texture2D = MainGUI.Instance.crIcon;
			UiStyle style = LeagueWindow.I.Styles.CRLabel;
			int num = 0;
			for (byte b2 = 3; b2 < prizesAmount.Count - 1; b2++)
			{
				string text = Helpers.SeparateNumericString(prizesAmount[b2].ToString());
				if (prizesCurrency[b2])
				{
					texture2D = MainGUI.Instance.gldIcon;
					style = LeagueWindow.I.Styles.GPLabel;
				}
				ui.Label(new Rect(30 + num * 120, 116f, _back.width, _back.height), prizesPlace[b2], LeagueWindow.I.Styles.BlackLabel);
				ui.Label(new Rect(30 + num * 120, 135f, 50f, 24f), text, style);
				ui.DrawTexture(new Rect(85 + num * 120, 136f, texture2D.width, texture2D.height), texture2D);
				num++;
			}
		}
		ui.GuiEndGroup();
	}

	public override void OnUpdate()
	{
		if (LeagueWindow.I.SeasonState == SeasonState.past)
		{
			_prizes = Language.LeaguePastPrizes;
		}
		else if (LeagueWindow.I.SeasonState == SeasonState.future)
		{
			_prizes = Language.LeagueFuturePrizes;
		}
		else
		{
			_prizes = Language.LeagueCurrentPrizes;
		}
	}
}
