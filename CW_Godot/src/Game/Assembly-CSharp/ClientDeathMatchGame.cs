using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ClientDeathMatchGame")]
internal class ClientDeathMatchGame : BaseClientGame
{
	public override bool IsTeamGame => false;

	public override void Deserialize(eNetworkStream stream)
	{
		base.Deserialize(stream);
		int v = 0;
		stream.Serialize(ref v);
		state = (MatchState)v;
		float v2 = 0f;
		stream.Serialize(ref v2);
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + v2;
	}
}
