using System.Collections;
using LeagueGUI;
using CW.Port;
using CW.UI;

internal class LeagueContentDownloader : MonoBehaviour
{
	public static LeagueContentDownloader I;

	private bool _adLoaded;

	private bool _prizeLoaded;

	public bool LeagueContentLoaded => _adLoaded && _prizeLoaded;

	private async CW.Port.Routine DownloadAd()
	{
		for (int i = 0; i < LeagueWindow.I.LeagueInfo.Ads.Length; i++)
		{
			CW.Port.WebRequest www = new CW.Port.WebRequest(LeagueWindow.I.LeagueInfo.Ads[i].AdLink);
			await www;
			LeagueWindow.I.LeagueInfo.Ads[i].AdBanner = www.texture;
		}
		_adLoaded = true;
	}

	private async CW.Port.Routine DownloadPrize()
	{
		for (int i = 0; i < 3; i++)
		{
			CW.Port.WebRequest www = new CW.Port.WebRequest(LeagueWindow.I.LeagueInfo.SeasonPrizes[i].AwardLink);
			await www;
			LeagueWindow.I.LeagueInfo.SeasonPrizes[i].AwardIcon = www.texture;
		}
		_prizeLoaded = true;
	}

	public void DownloadContent()
	{
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			_adLoaded = true;
			CW.Port.Routine.Start(this, DownloadPrize());
		}
		else
		{
			CW.Port.Routine.Start(this, DownloadAd());
			CW.Port.Routine.Start(this, DownloadPrize());
		}
	}

	private void Start()
	{
		I = this;
	}
}
