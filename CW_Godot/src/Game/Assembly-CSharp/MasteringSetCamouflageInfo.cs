internal class MasteringSetCamouflageInfo : DatabaseEvent
{
	private int _weaponId;

	private int _meta;

	private int _index;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		_meta = (int)Crypt.ResolveVariable(args, -1, 1);
		_index = (int)Crypt.ResolveVariable(args, -1, 2);
		string actions = "adm.php?q=customization/player/set_camo_info/" + _weaponId + "/" + _meta + "/" + _index;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}
}
