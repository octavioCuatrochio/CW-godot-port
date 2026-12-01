internal class Accept : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=ladder/accept", OnResponse, OnFail, string.Empty, string.Empty);
	}
}
