using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/cwAnimation")]
internal class cwAnimation : PoolableBehaviour
{
	public List<cwAnimationGroup> groups = new List<cwAnimationGroup>();

	public List<cwAnimationEvent> events = new List<cwAnimationEvent>();

	public void Play(string name, float speed = 1f)
	{
	}
}
