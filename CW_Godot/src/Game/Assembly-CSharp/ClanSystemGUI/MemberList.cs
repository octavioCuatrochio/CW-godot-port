namespace ClanSystemGUI;

internal class MemberList : ScrollList
{
	public MemberList()
	{
		for (int i = 0; i < 30; i++)
		{
			ItemList.Add(new PlayerInfoBar());
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
	}
}
