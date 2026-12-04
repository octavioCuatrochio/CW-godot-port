using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/DecalFactory")]
public class DecalFactory : SingletoneForm<DecalFactory>
{
	public List<SurfaceDescription> surfaces = new List<SurfaceDescription>();

	public List<EffectDescription> effects = new List<EffectDescription>();

	public static float lastSoundTime;

	private static PoolItem HolePool;

	public static void Create(RaycastHit hit, bool forceCreation = false, bool destroyDecal = false)
	{
		if (!CameraListener.Camera)
		{
			return;
		}
		PhysicMaterial material = hit.collider.material;
		string text = material.name;
		for (int i = 0; i < SingletoneForm<DecalFactory>.Instance.surfaces.Count; i++)
		{
			SurfaceDescription surfaceDescription = SingletoneForm<DecalFactory>.Instance.surfaces[i];
			if (!text.Contains(surfaceDescription.type.ToString()))
			{
				continue;
			}
			GameObject gameObject = SingletoneForm<PoolManager>.Instance["hole"].Spawn();
			GameObject gameObject2 = SingletoneForm<PoolManager>.Instance[surfaceDescription.prefabName].Spawn();
			gameObject.transform.parent = Main.Trash.transform;
			gameObject.transform.position = hit.point + hit.normal * (Random.value * 0.03f);
			gameObject.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
			HolePool = gameObject.GetComponent<PoolItem>();
			HolePool.AutoDespawn(gameObject2.GetComponent<ParticleLife>().LifeTime);
			Utility.ChangeParent(gameObject2.transform, gameObject.transform);
			if (((CameraListener.Camera.transform.position - hit.point).magnitude > 20f && !hit.collider.material.name.Contains("blood")) || Main.UserInfo.settings.graphics.Level == QualityLevelUser.VeryLow)
			{
				if (surfaceDescription.effectReplacerName != string.Empty)
				{
					GameObject gameObject3 = SingletoneForm<PoolManager>.Instance[surfaceDescription.effectReplacerName].Spawn();
					Utility.ChangeParent(gameObject3.transform, gameObject.transform);
					HolePool.Childs.Add(gameObject3.GetComponent<PoolItem>());
				}
			}
			else
			{
				if (lastSoundTime < (CW.Port.GameTime.realtimeSinceStartup))
				{
					Audio.Play(gameObject2.transform.position, surfaceDescription.sounds[Godot.Mathf.RoundToInt(Random.Range(-0.49f, (float)surfaceDescription.sounds.Count - 0.501f))], 5f, 20f);
					lastSoundTime = (CW.Port.GameTime.realtimeSinceStartup) + 0.2f;
				}
				for (int j = 0; j < surfaceDescription.particlesNames.Length; j++)
				{
					GameObject gameObject4 = SingletoneForm<PoolManager>.Instance[surfaceDescription.particlesNames[j]].Spawn();
					Utility.ChangeParent(gameObject4.transform, gameObject.transform);
					HolePool.Childs.Add(gameObject4.GetComponent<PoolItem>());
				}
				int num = (int)surfaceDescription.minCount + (int)((float)((int)surfaceDescription.maxCount - (int)surfaceDescription.minCount) * Random.value);
				for (int k = 0; k < num; k++)
				{
					ScrapDescription scrapDescription = surfaceDescription.scraps[(int)((float)surfaceDescription.scraps.Count * Random.value)];
					GameObject gameObject5 = SingletoneForm<PoolManager>.Instance[scrapDescription.prefabName].Spawn();
					Utility.ChangeParent(gameObject5.transform, gameObject.transform);
					gameObject5.transform.position = gameObject.transform.position;
					float num2 = scrapDescription.minPower + (scrapDescription.maxPower - scrapDescription.minPower) * Random.value;
					Vector3 vector = Quaternion.Slerp(Quaternion.FromToRotation(Vector3.up, hit.normal), Random.rotation, 0.3f) * Vector3.up;
					gameObject5.rigidbody.velocity = (hit.normal / 2f + vector).normalized * num2;
					gameObject5.rigidbody.angularVelocity.Set(num2 * Random.value * 20f, 0f, 0f);
					HolePool.Childs.Add(gameObject5.GetComponent<PoolItem>());
				}
			}
			if (destroyDecal)
			{
				SingletoneForm<PoolManager>.Instance[gameObject2.name].Despawn(gameObject2.GetComponent<PoolItem>());
			}
			else
			{
				HolePool.Childs.Add(gameObject2.GetComponent<PoolItem>());
			}
			break;
		}
	}

	public static void Create(EffectType type, Vector3 point)
	{
		for (int i = 0; i < SingletoneForm<DecalFactory>.Instance.effects.Count; i++)
		{
			if (SingletoneForm<DecalFactory>.Instance.effects[i].type == type)
			{
				GameObject gameObject = SingletoneForm<PoolManager>.Instance[SingletoneForm<DecalFactory>.Instance.effects[i].prefabName].Spawn();
				gameObject.GetComponent<PoolItem>().AutoDespawn(3f);
				gameObject.transform.parent = Main.Trash;
				gameObject.transform.position = point;
				break;
			}
		}
	}

	public override void OnDisconnect()
	{
		lastSoundTime = 0f;
		SingletoneForm<DecalFactory>.instance = null;
	}
}
