using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ClearBonusInfo")]
internal class ClearBonusInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=clearNewLevel", null, null, string.Empty, string.Empty);
	}
}
