using System;
using CW.Port;
using CW.UI;

internal class RepairAllWeapon : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=repair_all", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info(Helpers.ColoredLog(text));
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
