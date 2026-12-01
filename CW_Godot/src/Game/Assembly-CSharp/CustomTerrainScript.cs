using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/CustomTerrainScript")]
internal class CustomTerrainScript : MonoBehaviour
{
	public Texture2D Bump0;

	public Texture2D Bump1;

	public Texture2D Bump2;

	public Texture2D Bump3;

	private Terrain terrainComp;

	private void Awake()
	{
		terrainComp = (Terrain)GetComponent(typeof(Terrain));
		if ((bool)Bump0)
		{
			Shader.SetGlobalTexture("_BumpMap0", Bump0);
		}
		if ((bool)Bump1)
		{
			Shader.SetGlobalTexture("_BumpMap1", Bump1);
		}
		if ((bool)Bump2)
		{
			Shader.SetGlobalTexture("_BumpMap2", Bump2);
		}
		if ((bool)Bump3)
		{
			Shader.SetGlobalTexture("_BumpMap3", Bump3);
		}
		Shader.SetGlobalVector("_Tile01", new Vector4(terrainComp.terrainData.splatPrototypes[0].tileSize.x, terrainComp.terrainData.splatPrototypes[0].tileSize.y, terrainComp.terrainData.splatPrototypes[1].tileSize.x, terrainComp.terrainData.splatPrototypes[1].tileSize.y));
		Shader.SetGlobalVector("_Tile23", new Vector4(terrainComp.terrainData.splatPrototypes[2].tileSize.x, terrainComp.terrainData.splatPrototypes[2].tileSize.y, terrainComp.terrainData.splatPrototypes[3].tileSize.x, terrainComp.terrainData.splatPrototypes[3].tileSize.y));
		Shader.SetGlobalVector("_Terrain", new Vector4(terrainComp.terrainData.size.x, terrainComp.terrainData.size.z, 0f, 0f));
	}
}
