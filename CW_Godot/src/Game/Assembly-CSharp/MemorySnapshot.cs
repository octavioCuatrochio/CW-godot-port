using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
public class MemorySnapshot
{
	public List<CW.Port.Object> objects = new List<CW.Port.Object>();

	public List<Texture> textures = new List<Texture>();

	public List<Mesh> meshes = new List<Mesh>();

	public List<Material> materials = new List<Material>();

	public List<AnimationClip> animationClips = new List<AnimationClip>();

	public List<AudioClip> audioClips = new List<AudioClip>();

	public List<GameObject> gameObjects = new List<GameObject>();

	public List<MonoBehaviour> monoBehaviours = new List<MonoBehaviour>();

	public List<Shader> shaders = new List<Shader>();

	public List<Transform> transforms = new List<Transform>();

	public string Object
	{
		get
		{
			string text = "objects(" + objects.Count + "): ";
			for (int i = 0; i < objects.Count; i++)
			{
				text = text + "\n" + objects[i].name;
			}
			return text;
		}
	}

	public string Texture
	{
		get
		{
			string text = "textures(" + textures.Count + "): ";
			for (int i = 0; i < textures.Count; i++)
			{
				text = text + "\n" + textures[i].name;
			}
			return text;
		}
	}

	public string Mesh
	{
		get
		{
			string text = "meshes(" + meshes.Count + "): ";
			for (int i = 0; i < meshes.Count; i++)
			{
				text = text + "\n" + meshes[i].name;
			}
			return text;
		}
	}

	public string Material
	{
		get
		{
			string text = "materials(" + materials.Count + "): ";
			for (int i = 0; i < materials.Count; i++)
			{
				text = text + "\n" + materials[i].name;
			}
			return text;
		}
	}

	public string AnimationClip
	{
		get
		{
			string text = "animationClips(" + animationClips.Count + "): ";
			for (int i = 0; i < animationClips.Count; i++)
			{
				text = text + "\n" + animationClips[i].name;
			}
			return text;
		}
	}

	public string AudioClip
	{
		get
		{
			string text = "audioClips(" + audioClips.Count + "): ";
			for (int i = 0; i < audioClips.Count; i++)
			{
				text = text + "\n" + audioClips[i].name;
			}
			return text;
		}
	}

	public string GameObject
	{
		get
		{
			string text = "gameObjects(" + gameObjects.Count + "): ";
			for (int i = 0; i < gameObjects.Count; i++)
			{
				text = text + "\n" + gameObjects[i].name;
			}
			return text;
		}
	}

	public string MonoBehaviour
	{
		get
		{
			string text = "monoBehaviours(" + monoBehaviours.Count + "): ";
			for (int i = 0; i < monoBehaviours.Count; i++)
			{
				text = text + "\n" + monoBehaviours[i].name;
			}
			return text;
		}
	}

	public string Shader
	{
		get
		{
			string text = "shaders(" + shaders.Count + "): ";
			for (int i = 0; i < shaders.Count; i++)
			{
				text = text + "\n" + shaders[i].name;
			}
			return text;
		}
	}

	public string Transform
	{
		get
		{
			string text = "transforms(" + transforms.Count + "): ";
			for (int i = 0; i < transforms.Count; i++)
			{
				text = text + "\n" + transforms[i].name;
			}
			return text;
		}
	}

	public void ClearLeak()
	{
		for (int i = 0; i < materials.Count; i++)
		{
			CW.Port.Object.DestroyImmediate(materials[i], allowDestroyingAssets: true);
		}
		for (int j = 0; j < textures.Count; j++)
		{
			CW.Port.Object.DestroyImmediate(textures[j], allowDestroyingAssets: true);
		}
		for (int k = 0; k < meshes.Count; k++)
		{
			CW.Port.Object.DestroyImmediate(meshes[k], allowDestroyingAssets: true);
		}
		for (int l = 0; l < shaders.Count; l++)
		{
			CW.Port.Object.DestroyImmediate(shaders[l], allowDestroyingAssets: true);
		}
	}
}
