namespace Assets.Scripts.Game.Foundation;

public static class WatchlistManager
{
	public static bool AddOnce;

	public static bool FirstAddOnce;

	public static void AddRemovePlayer(object[] args)
	{
		bool flag = Main.UserInfo.WatchlistUsersId.Contains((int)args[0]);
		string title = ((!flag) ? Language.AddToFavorites : Language.RemoveFromFavorites);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Favorite, title, (!flag) ? string.Empty : "remove", () =>
		{
		}, PopupState.favorite, isError: false, Closable: true, args));
	}
}
