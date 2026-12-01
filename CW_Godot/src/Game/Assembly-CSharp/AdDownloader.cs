using System.Collections;
using CW.Port;
using CW.UI;

internal class AdDownloader : MonoBehaviour
{
	public static AdDownloader I;

	private Texture2D _adTexture;

	private string _link;

	public Texture2D AdTexture => _adTexture;

	private async CW.Port.Routine DownloadAd()
	{
		switch (CVars.realm)
		{
		default:
		{
			int num = 0; // decompiler lost the initializer (IL default); ad banners are not used offline
			if (num == 1)
			{
				_link = "https://a2-40-so.ssl.ucdn.com/cw/release/img/devgru-bonus-en.jpg";
			}
			else
			{
				_link = "https://a2-40-so.ssl.ucdn.com/cw/release/img/devgru-bonus-ru1.jpg";
			}
			break;
		}
		case "standalone":
		{
			ELanguage currentLanguage = Language.CurrentLanguage;
			string lang = ((currentLanguage == ELanguage.EN || currentLanguage != ELanguage.RU) ? "en" : "ru1");
			_link = "https://a2-40-so.ssl.ucdn.com/cw/release/img/devgru-bonus-" + lang + ".jpg";
			break;
		}
		}
		CW.Port.WebRequest www = new CW.Port.WebRequest(_link);
		await www;
		_adTexture = www.texture;
	}

	public void Load()
	{
		CW.Port.Routine.Start(this, DownloadAd());
	}

	private void Start()
	{
		I = this;
	}
}
