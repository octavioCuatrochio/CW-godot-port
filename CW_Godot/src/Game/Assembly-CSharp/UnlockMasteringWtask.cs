internal class UnlockMasteringWtask : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		object obj = Crypt.ResolveVariable(args, string.Empty, 0);
		int num = (int)Crypt.ResolveVariable(args, -1, 1);
		string actions = string.Concat("adm.php?q=customization/player/wtask/server_unlock/", obj, "/", num);
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
	}
}
