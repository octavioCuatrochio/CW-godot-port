using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class DecalsAndTracersData : MonoBehaviour, CW.UI.INativeDraw
{
	[Serializable]
	public class Tracers
	{
		public ParticleSystem FireSide;

		public ParticleSystem FireFront;

		public TracerSystem Smoke;
	}

	[Serializable]
	public class Decals
	{
		[Serializable]
		public class Decal
		{
			public string name;

			public DecalSystem decalObj;

			public ParticleSystemAdapter LOD;

			public ParticleSystemAdapter[] Particles;

			public ParticleSystemAdapter Drops;

			public int DropsMinCount;

			public int DropsMaxCount;

			public AudioClip[] Clips;

			public bool Light;
		}

		[ArrayCompact]
		public Decal[] decals;
	}

	[Serializable]
	public class Effects
	{
		[Serializable]
		public class Effect
		{
			[Serializable]
			public class ParticleSys
			{
				public enum Type
				{
					Once,
					Normal,
					Hemisphere,
					Circle
				}

				public ParticleSystemAdapter Particle;

				public float LodDistance;

				public Type RandomType;

				public int MinCount;

				public int RandomCountRange;

				public bool UseRandomScale;

				public Vector3 RandomScale;

				public void Emit(Vector3 position, Vector3 normal, float distance)
				{
					if (distance > LodDistance)
					{
						return;
					}
					switch (RandomType)
					{
					case Type.Once:
						Particle.Emit(position, normal);
						break;
					case Type.Normal:
					{
						int num2 = FastRndom.Int(MinCount, RandomCountRange);
						for (int j = 0; j < num2; j++)
						{
							Vector3 vector2 = normal + FastRndom.VectorNormalized();
							vector2 = ((!UseRandomScale) ? vector2 : Vector3.Scale(vector2, RandomScale));
							Particle.Emit(position, vector2);
						}
						break;
					}
					case Type.Hemisphere:
					{
						int num3 = FastRndom.Int(MinCount, RandomCountRange);
						for (int k = 0; k < num3; k++)
						{
							Vector3 vector3 = FastRndom.VectorHemisphere();
							vector3 = ((!UseRandomScale) ? vector3 : Vector3.Scale(vector3, RandomScale));
							Particle.Emit(position, vector3);
						}
						break;
					}
					case Type.Circle:
					{
						int num = FastRndom.Int(MinCount, RandomCountRange);
						for (int i = 0; i < num; i++)
						{
							Vector3 vector = FastRndom.VectorCircle();
							vector = ((!UseRandomScale) ? vector : Vector3.Scale(vector, RandomScale));
							Vector3 pos = position;
							pos.y += 0.3f;
							Particle.Emit(pos, vector);
						}
						break;
					}
					}
				}
			}

			public string name;

			public ParticleSys[] Particles;

			public AudioClip[] Clips;

			public bool Flash;

			public float FlashSize;

			public float FlashTime;

			public bool Light;

			public float LightLodDist;

			public float LightRange;

			public float LightIntensity;

			public float LightTime;

			public void Emit(Vector3 position, Vector3 normal)
			{
				float magnitude = (_cameraWarldPosition - position).magnitude;
				for (int i = 0; i < Particles.Length; i++)
				{
					Particles[i].Emit(position, normal, magnitude);
				}
				if (Clips.Length > 0)
				{
					Audio.Play(position, Clips[FastRndom.Int(Clips.Length)], 5f, 20f);
				}
				if (Light && magnitude < LightLodDist)
				{
					LightPool.Add(position, LightRange, LightIntensity, LightTime);
				}
				if (Flash)
				{
					FlashManager.Add(position, FlashSize, FlashTime);
				}
			}
		}

		[ArrayCompact]
		public Effect[] effects;
	}

	private static DecalsAndTracersData _instance;

	public Tracers _tracers;

	public Decals _decals;

	public Effects _effects;

	public FlashManager Flash;

	private Transform _mainCamera;

	private static Vector3 _cameraWarldPosition;

	public static Dictionary<string, Decals.Decal> DecalSettings;

	private static float _lastSoundTime;

	private static readonly Color32 White = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

	private static Decals.Decal _blood;

	public static DecalsAndTracersData Instance
	{
		get
		{
			if (_instance == null)
			{
				_instance = (DecalsAndTracersData)CW.Port.Object.FindObjectOfType(typeof(DecalsAndTracersData));
			}
			return _instance;
		}
	}

	public static Tracers particles => Instance._tracers;

	public static Decals decals => Instance._decals;

	public static Effects effects => Instance._effects;

	private void Awake()
	{
		_instance = this;
		DecalSettings = new Dictionary<string, Decals.Decal>();
		Decals.Decal[] array = decals.decals;
		foreach (Decals.Decal decal in array)
		{
			DecalSettings.Add(decal.name, decal);
			DecalSettings.Add(decal.name + " (Instance)", decal);
		}
		_blood = DecalSettings["blood"];
		Tracer.Initialize();
		LightPool.Initialize();
		Flash.Init();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		FlashManager.Update();
	}

	private void Start()
	{
	}

	private void Update()
	{
		if (_mainCamera == null)
		{
			BaseClientGame clientGame = Peer.ClientGame;
			if (clientGame == null)
			{
				return;
			}
			ClientNetPlayer localPlayer = clientGame.LocalPlayer;
			if (localPlayer == null)
			{
				return;
			}
			Camera componentInChildren = localPlayer.GetComponentInChildren<Camera>();
			if (componentInChildren == null)
			{
				return;
			}
			_mainCamera = componentInChildren.transform;
		}
		_cameraWarldPosition = _mainCamera.position;
	}

	public static void Create(RaycastHit hit, bool isKnife = false)
	{
		if (DecalSettings.TryGetValue(hit.collider.material.name, out var value))
		{
			Create(hit, value, isKnife);
		}
	}

	public static void Create(RaycastHit hit, Decals.Decal decal, bool isKnife)
	{
		Vector3 point = hit.point;
		Vector3 normal = hit.normal;
		Vector3 vector = point + normal * CW.Port.Random.Range(0.015f, 0.04f);
		float magnitude = (_cameraWarldPosition - point).magnitude;
		if (!isKnife && decal.decalObj != null)
		{
			decal.decalObj.Add(vector, normal);
		}
		if (magnitude > 20f)
		{
			if (decal.LOD != null)
			{
				decal.LOD.Emit(vector, normal);
			}
			return;
		}
		if (decal.Particles.Length > 0)
		{
			ParticleSystemAdapter[] array = decal.Particles;
			int num = array.Length;
			for (int i = 0; i < num; i++)
			{
				array[i].Emit(vector, normal);
			}
		}
		if (decal.Clips.Length > 0 && _lastSoundTime < (CW.Port.GameTime.realtimeSinceStartup))
		{
			Audio.Play(vector, decal.Clips[CW.Port.Random.Range(0, decal.Clips.Length - 1)], 5f, 20f);
			_lastSoundTime = (CW.Port.GameTime.realtimeSinceStartup) + 0.2f;
		}
		if (decal.Drops != null)
		{
			ParticleSystemAdapter drops = decal.Drops;
			int num2 = CW.Port.Random.Range(decal.DropsMinCount, decal.DropsMaxCount + 1);
			for (int j = 0; j < num2; j++)
			{
				drops.Emit(vector, normal + CW.Port.Random.insideUnitSphere);
			}
		}
		if (decal.Light && magnitude < 10f)
		{
			LightPool.Add(vector);
		}
	}

	public static void CreateBody(RaycastHit hitBody, RaycastHit hitNext)
	{
		Vector3 point = hitBody.point;
		Vector3 normal = hitBody.normal;
		Vector3 pos = point + normal * CW.Port.Random.Range(0.01f, 0.02f);
		float magnitude = (_cameraWarldPosition - point).magnitude;
		if (magnitude > 20f)
		{
			if (_blood.LOD != null)
			{
				_blood.LOD.Emit(pos, normal);
			}
		}
		else
		{
			if (_blood.Particles.Length > 0)
			{
				ParticleSystemAdapter[] array = _blood.Particles;
				int num = array.Length;
				for (int i = 0; i < num; i++)
				{
					array[i].Emit(pos, normal);
				}
			}
			if (_blood.Clips.Length > 0 && _lastSoundTime < (CW.Port.GameTime.realtimeSinceStartup))
			{
				Audio.Play(pos, _blood.Clips[CW.Port.Random.Range(0, _blood.Clips.Length - 1)], 5f, 20f);
				_lastSoundTime = (CW.Port.GameTime.realtimeSinceStartup) + 0.2f;
			}
			if (_blood.Drops != null)
			{
				ParticleSystemAdapter drops = _blood.Drops;
				int num2 = CW.Port.Random.Range(_blood.DropsMinCount, _blood.DropsMaxCount + 1);
				for (int j = 0; j < num2; j++)
				{
					drops.Emit(pos, normal + CW.Port.Random.insideUnitSphere);
				}
			}
		}
		if (hitNext.distance - hitBody.distance < 8f)
		{
			_blood.decalObj.Add(hitNext.point + hitNext.normal * CW.Port.Random.Range(0.01f, 0.02f), hitNext.normal);
		}
	}

	public static void CreateBody(RaycastHit hitBody)
	{
		Vector3 point = hitBody.point;
		Vector3 normal = hitBody.normal;
		Vector3 pos = point + normal * CW.Port.Random.Range(0.01f, 0.02f);
		float magnitude = (_cameraWarldPosition - point).magnitude;
		if (magnitude > 20f)
		{
			if (_blood.LOD != null)
			{
				_blood.LOD.Emit(pos, normal);
			}
			return;
		}
		if (_blood.Particles.Length > 0)
		{
			ParticleSystemAdapter[] array = _blood.Particles;
			int num = array.Length;
			for (int i = 0; i < num; i++)
			{
				array[i].Emit(pos, normal);
			}
		}
		if (_blood.Clips.Length > 0 && _lastSoundTime < (CW.Port.GameTime.realtimeSinceStartup))
		{
			Audio.Play(pos, _blood.Clips[CW.Port.Random.Range(0, _blood.Clips.Length - 1)], 5f, 20f);
			_lastSoundTime = (CW.Port.GameTime.realtimeSinceStartup) + 0.2f;
		}
		if (_blood.Drops != null)
		{
			ParticleSystemAdapter drops = _blood.Drops;
			int num2 = CW.Port.Random.Range(_blood.DropsMinCount, _blood.DropsMaxCount + 1);
			for (int j = 0; j < num2; j++)
			{
				drops.Emit(pos, normal + CW.Port.Random.insideUnitSphere);
			}
		}
	}

	public static void CreateGrenade(Vector3 position)
	{
		position.y += 0.05f;
		effects.effects[0].Emit(position, Vector3.up);
	}

	public static void CreateTracerFromTheSky(Vector3 position)
	{
		_instance._tracers.Smoke.Add(position + new Vector3(-2f, 50f, 2f), position, White, 6f, 5f);
	}
}
