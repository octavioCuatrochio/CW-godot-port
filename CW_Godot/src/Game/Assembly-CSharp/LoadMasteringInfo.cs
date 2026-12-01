using System;

internal class LoadMasteringInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=customization/player/load", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Main.UserInfo.Mastering.Initialize(text);
	}
}
