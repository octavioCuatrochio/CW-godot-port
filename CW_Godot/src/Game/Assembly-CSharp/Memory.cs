using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
public class Memory
{
	public static MemorySnapshot snapshot = new MemorySnapshot();

	public static MemorySnapshot delta = new MemorySnapshot();

	private static long memory = 0L;

	public static void Snapshot()
	{
		snapshot = new MemorySnapshot();
		snapshot.objects = new List<CW.Port.Object>(Resources.FindObjectsOfTypeAll(typeof(CW.Port.Object)));
		snapshot.textures = new List<Texture>((Texture[])Resources.FindObjectsOfTypeAll(typeof(Texture)));
		snapshot.meshes = new List<Mesh>((Mesh[])Resources.FindObjectsOfTypeAll(typeof(Mesh)));
		snapshot.materials = new List<Material>((Material[])Resources.FindObjectsOfTypeAll(typeof(Material)));
		snapshot.animationClips = new List<AnimationClip>((AnimationClip[])Resources.FindObjectsOfTypeAll(typeof(AnimationClip)));
		snapshot.audioClips = new List<AudioClip>((AudioClip[])Resources.FindObjectsOfTypeAll(typeof(AudioClip)));
		snapshot.gameObjects = new List<GameObject>((GameObject[])Resources.FindObjectsOfTypeAll(typeof(GameObject)));
		snapshot.monoBehaviours = new List<MonoBehaviour>((MonoBehaviour[])Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)));
		snapshot.shaders = new List<Shader>((Shader[])Resources.FindObjectsOfTypeAll(typeof(Shader)));
		snapshot.transforms = new List<Transform>((Transform[])Resources.FindObjectsOfTypeAll(typeof(Transform)));
	}

	public static void Delta()
	{
		delta = new MemorySnapshot();
		delta.objects = new List<CW.Port.Object>(Resources.FindObjectsOfTypeAll(typeof(CW.Port.Object)));
		delta.textures = new List<Texture>((Texture[])Resources.FindObjectsOfTypeAll(typeof(Texture)));
		delta.meshes = new List<Mesh>((Mesh[])Resources.FindObjectsOfTypeAll(typeof(Mesh)));
		delta.materials = new List<Material>((Material[])Resources.FindObjectsOfTypeAll(typeof(Material)));
		delta.animationClips = new List<AnimationClip>((AnimationClip[])Resources.FindObjectsOfTypeAll(typeof(AnimationClip)));
		delta.audioClips = new List<AudioClip>((AudioClip[])Resources.FindObjectsOfTypeAll(typeof(AudioClip)));
		delta.gameObjects = new List<GameObject>((GameObject[])Resources.FindObjectsOfTypeAll(typeof(GameObject)));
		delta.monoBehaviours = new List<MonoBehaviour>((MonoBehaviour[])Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour)));
		delta.shaders = new List<Shader>((Shader[])Resources.FindObjectsOfTypeAll(typeof(Shader)));
		delta.transforms = new List<Transform>((Transform[])Resources.FindObjectsOfTypeAll(typeof(Transform)));
		for (int i = 0; i < snapshot.objects.Count; i++)
		{
			if (delta.objects.Contains(snapshot.objects[i]))
			{
				delta.objects.Remove(snapshot.objects[i]);
			}
		}
		for (int j = 0; j < snapshot.textures.Count; j++)
		{
			if (delta.textures.Contains(snapshot.textures[j]))
			{
				delta.textures.Remove(snapshot.textures[j]);
			}
		}
		for (int k = 0; k < snapshot.meshes.Count; k++)
		{
			if (delta.meshes.Contains(snapshot.meshes[k]))
			{
				delta.meshes.Remove(snapshot.meshes[k]);
			}
		}
		for (int l = 0; l < snapshot.materials.Count; l++)
		{
			if (delta.materials.Contains(snapshot.materials[l]))
			{
				delta.materials.Remove(snapshot.materials[l]);
			}
		}
		for (int m = 0; m < snapshot.animationClips.Count; m++)
		{
			if (delta.animationClips.Contains(snapshot.animationClips[m]))
			{
				delta.animationClips.Remove(snapshot.animationClips[m]);
			}
		}
		for (int n = 0; n < snapshot.audioClips.Count; n++)
		{
			if (delta.audioClips.Contains(snapshot.audioClips[n]))
			{
				delta.audioClips.Remove(snapshot.audioClips[n]);
			}
		}
		for (int num = 0; num < snapshot.gameObjects.Count; num++)
		{
			if (delta.gameObjects.Contains(snapshot.gameObjects[num]))
			{
				delta.gameObjects.Remove(snapshot.gameObjects[num]);
			}
		}
		for (int num2 = 0; num2 < snapshot.monoBehaviours.Count; num2++)
		{
			if (delta.monoBehaviours.Contains(snapshot.monoBehaviours[num2]))
			{
				delta.monoBehaviours.Remove(snapshot.monoBehaviours[num2]);
			}
		}
		for (int num3 = 0; num3 < snapshot.shaders.Count; num3++)
		{
			if (delta.shaders.Contains(snapshot.shaders[num3]))
			{
				delta.shaders.Remove(snapshot.shaders[num3]);
			}
		}
		for (int num4 = 0; num4 < snapshot.transforms.Count; num4++)
		{
			if (delta.transforms.Contains(snapshot.transforms[num4]))
			{
				delta.transforms.Remove(snapshot.transforms[num4]);
			}
		}
	}

	public static void MemoryStart()
	{
		memory = GC.GetTotalMemory(forceFullCollection: false);
	}

	public static long MemoryEnd()
	{
		long totalMemory = GC.GetTotalMemory(forceFullCollection: false);
		long num = (totalMemory - memory) / 1024 / 1024;
		CW.Port.Log.Warning(num);
		return num;
	}
}
