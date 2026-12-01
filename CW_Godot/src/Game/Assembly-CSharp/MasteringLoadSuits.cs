using System;

internal class MasteringLoadSuits : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string actions = "adm.php?q=customization/player/load_suits";
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		MasteringSuitsInfo.Instance.Initialize(text);
		SuccessAction();
	}
}
