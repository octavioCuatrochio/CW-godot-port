using System;

internal class GetRarityColors : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string actions = "adm.php?q=customization/client/rarity_colors";
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		RarityColors.Initialize(text);
	}
}
