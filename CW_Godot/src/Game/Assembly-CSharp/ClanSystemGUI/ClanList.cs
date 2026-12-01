namespace ClanSystemGUI;

internal class ClanList : ScrollList
{
	public void WithdrawAllRequests()
	{
		foreach (IScrollListItem item in ItemList)
		{
			if (!(item is ClanInfoBar clanInfoBar))
			{
				break;
			}
			clanInfoBar.WithdrawRequest();
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
	}
}
