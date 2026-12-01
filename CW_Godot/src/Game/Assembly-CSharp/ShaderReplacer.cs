using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/ShaderReplacer")]
internal class ShaderReplacer : MonoBehaviour
{
	private string[] shaderNames;

	public void Init()
	{
		shaderNames = new string[renderer.materials.Length];
		for (int i = 0; i < shaderNames.Length; i++)
		{
			shaderNames[i] = renderer.materials[i].shader.name;
		}
	}

	public void Replace(QualityLevelUser level)
	{
		for (int i = 0; i < shaderNames.Length; i++)
		{
			string text = shaderNames[i];
			if (!text.Contains("Transparent") && !text.Contains("Particle"))
			{
				text = "Diffuse";
				renderer.materials[i].shader = Shader.Find(text);
			}
		}
	}

	public void Reset()
	{
		for (int i = 0; i < shaderNames.Length; i++)
		{
			renderer.materials[i].shader = Shader.Find(shaderNames[i]);
		}
	}
}
