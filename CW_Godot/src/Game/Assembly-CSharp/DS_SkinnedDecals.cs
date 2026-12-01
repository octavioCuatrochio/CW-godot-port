using Edelweiss.DecalSystem;
using CW.Port;
using CW.UI;

public class DS_SkinnedDecals : SkinnedDecals
{
	protected override SkinnedDecalsMeshRenderer AddSkinnedDecalsMeshRendererComponentToGameObject(GameObject a_GameObject)
	{
		return a_GameObject.AddComponent<DS_SkinnedDecalsMeshRenderer>();
	}
}
