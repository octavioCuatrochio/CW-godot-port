using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/SpawnPoint")]
public class SpawnPoint : MonoBehaviour
{
	public bool isBear;

	public bool isTeam;

	public bool isDeathMatch;

	public bool isTeamEllimination;

	private void Awake()
	{
		if (renderer != null)
		{
			renderer.enabled = false;
		}
	}

}
