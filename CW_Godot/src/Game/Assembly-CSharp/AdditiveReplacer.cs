using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class AdditiveReplacer : MonoBehaviour
{
	[Serializable]
	public class ShaderReplacer
	{
		public Shader Shader;

		public string Name;
	}

	[Serializable]
	public class MaterialReplacer
	{
		public Material Material;

		public string Name;

		public string[] InheritPropertys;

		private bool _initialized;

		public Material Replays(Material mat)
		{
			if (!_initialized)
			{
				string[] inheritPropertys = InheritPropertys;
				foreach (string propertyName in inheritPropertys)
				{
					Material.SetTexture(propertyName, mat.GetTexture(propertyName));
				}
				_initialized = true;
			}
			return Material;
		}
	}

	public ShaderReplacer[] Shaders;

	private Dictionary<string, Shader> _shaders = new Dictionary<string, Shader>();

	public MaterialReplacer[] Materials;

	private Dictionary<string, MaterialReplacer> _materials = new Dictionary<string, MaterialReplacer>();

	public Material TerrainMaterial;

	private void Start()
	{
		ShaderReplacer[] shaders = Shaders;
		foreach (ShaderReplacer shaderReplacer in shaders)
		{
			if (_shaders.ContainsKey(shaderReplacer.Name))
			{
				CW.Port.Log.Info("ContainsKey" + shaderReplacer.Name);
			}
			_shaders.Add(shaderReplacer.Name, shaderReplacer.Shader);
		}
		MaterialReplacer[] materials = Materials;
		foreach (MaterialReplacer materialReplacer in materials)
		{
			_materials.Add(materialReplacer.Name, materialReplacer);
			_materials.Add(materialReplacer.Name + " (Instance)", materialReplacer);
		}
		ReplaceShaders();
	}

	[ContextMenu("ReplaceShaders")]
	private void ReplaceShaders()
	{
		LevelSettings levelSettings = (LevelSettings)CW.Port.Object.FindObjectOfType(typeof(LevelSettings));
		GameObject gameObject = levelSettings.gameObject;
		if (TerrainMaterial != null)
		{
			Terrain componentInChildren = gameObject.GetComponentInChildren<Terrain>();
			if (componentInChildren != null)
			{
				componentInChildren.materialTemplate = TerrainMaterial;
			}
		}
		Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
		Renderer[] array = componentsInChildren;
		foreach (Renderer renderer in array)
		{
			Material[] materials = renderer.materials;
			for (int j = 0; j < materials.Length; j++)
			{
				if (materials[j] == null)
				{
					continue;
				}
				Shader value2;
				if (_materials.TryGetValue(materials[j].name, out var value))
				{
					materials[j] = value.Replays(materials[j]);
				}
				else if (materials[j].shader != null && _shaders.TryGetValue(materials[j].shader.name, out value2))
				{
					materials[j].shader = value2;
				}
			}
			renderer.materials = materials;
		}
	}
}
