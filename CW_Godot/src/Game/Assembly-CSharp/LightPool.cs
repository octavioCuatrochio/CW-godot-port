using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class LightPool
{
	private class LightStruct
	{
		public Light LightScript;

		public GameObject LightObject;

		public Transform LightTransform;

		public float DeathTime;

		public float RangeFallof;

		public float IntensityFallof;

		public void Start(float time, float range, float intensity, Vector3 position)
		{
			DeathTime = CW.Port.GameTime.time + time;
			RangeFallof = range / time;
			IntensityFallof = intensity / time;
			LightScript.enabled = true;
			LightScript.range = range;
			LightScript.intensity = 5f;
			LightTransform.position = position;
		}

		public void Update(float deltaTime)
		{
			LightScript.intensity -= IntensityFallof * deltaTime;
			LightScript.range -= RangeFallof * deltaTime;
		}
	}

	private const float LifeTime = 0.1f;

	private const float StartIntensity = 5f;

	private const float Fallof = 50f;

	private static LinkedList<LightStruct> _free = new LinkedList<LightStruct>();

	private static LinkedList<LightStruct> _used = new LinkedList<LightStruct>();

	private static GameObject _instance;

	public static void Initialize()
	{
		StartData.UpdateForStatic += Update;
	}

	private static void Update()
	{
		if (_used.Count == 0)
		{
			return;
		}
		float deltaTime = CW.Port.GameTime.deltaTime;
		LinkedListNode<LightStruct> linkedListNode = _used.First;
		while (linkedListNode != null)
		{
			LightStruct value = linkedListNode.Value;
			if (value.DeathTime < CW.Port.GameTime.time)
			{
				value.LightScript.enabled = false;
				LinkedListNode<LightStruct> node = linkedListNode;
				linkedListNode = linkedListNode.Next;
				_used.Remove(node);
				_free.AddLast(node);
			}
			else
			{
				linkedListNode = linkedListNode.Next;
				value.Update(deltaTime);
			}
		}
	}

	public static void Add(Vector3 position, float range = 1.5f, float intensity = 5f, float time = 0.1f)
	{
		LightStruct lightStruct;
		if (_free.Count == 0)
		{
			lightStruct = new LightStruct();
			lightStruct.LightObject = new GameObject("LightOfPool", typeof(Light));
			lightStruct.LightObject.hideFlags = HideFlags.HideInHierarchy;
			lightStruct.LightTransform = lightStruct.LightObject.transform;
			lightStruct.LightScript = lightStruct.LightObject.light;
			lightStruct.LightScript.range = 1.5f;
			lightStruct.LightScript.color = new Color32(byte.MaxValue, 212, 116, byte.MaxValue);
			_used.AddLast(lightStruct);
		}
		else
		{
			LinkedListNode<LightStruct> first = _free.First;
			_free.Remove(first);
			_used.AddLast(first);
			lightStruct = first.Value;
		}
		lightStruct.Start(time, range, intensity, position);
	}
}
