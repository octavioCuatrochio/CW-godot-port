using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/NewBillboard")]
public class NewBillboard : PoolableBehaviour
{
	public bool selfEnable = true;

	public bool selfDestroy;

	public bool rotateTowardsCamera;

	public bool randomRotation;

	public bool TintShader;

	public bool RandomTextureOffset;

	public float minScale = 1f;

	public float maxScale = 1f;

	public int xframes = -1;

	public int yframes = -1;

	public int nframes = -1;

	public AnimationCurve scale;

	public AnimationCurve rotation;

	public AnimationCurve alpha;

	public bool hasLight;

	public float minLightRange = 1f;

	public float maxLightRange = 1f;

	public float minLightIntensity = 1f;

	public float maxLightIntensity = 1f;

	private float time;

	private Material mat;

	private Vector3 localScale = Vector3.one;

	private Vector3 localScaleCached = Vector3.one;

	private Quaternion localRotation = Quaternion.identity;

	private int x;

	private int y;

	private float startTime;

	private float endTime;

	private int cframe;

	private float lightRange = 1f;

	private float lightIntensity = 1f;

	private Keyframe[] scaleKeys;

	private Keyframe[] rotationKeys;

	private Keyframe[] alphaKeys;

	private Transform localTransform;

	public override void OnPoolDespawn()
	{
		time = 0f;
		localScale = Vector3.one;
		localRotation = Quaternion.identity;
		x = 0;
		y = 0;
		startTime = 0f;
		endTime = 0f;
		cframe = 0;
		lightRange = 1f;
		lightIntensity = 1f;
		if (localTransform == null)
		{
			localTransform = transform;
		}
		localTransform.localScale = localScale;
		if (selfEnable)
		{
			renderer.enabled = false;
			if (hasLight)
			{
				light.enabled = false;
			}
		}
		base.OnPoolDespawn();
	}

	public override void OnPoolSpawn()
	{
		time = (CW.Port.GameTime.realtimeSinceStartup);
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		endTime = (CW.Port.GameTime.realtimeSinceStartup) + alphaKeys[alphaKeys.Length - 1].time;
		localScale = localScaleCached * (minScale + Random.value * (maxScale - minScale));
		if (RandomTextureOffset)
		{
			cframe = (int)(Random.value * (float)nframes);
			x = cframe % xframes;
			y = yframes - 1 - cframe / yframes;
			mat.mainTextureOffset = new Vector2((float)x / (float)xframes, (float)y / (float)yframes);
		}
		if (randomRotation)
		{
			localRotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
		}
		if (selfDestroy && (bool)GetComponent<PoolItem>())
		{
			GetComponent<PoolItem>().AutoDespawn(alphaKeys[alphaKeys.Length - 1].time);
		}
		if (selfDestroy && GetComponent<PoolItem>() == null)
		{
			CW.Port.Invokes.Invoke(this, "Hide", alphaKeys[alphaKeys.Length - 1].time);
		}
		if (hasLight)
		{
			lightRange = minLightRange + Random.value * (maxLightRange - minLightRange);
			lightIntensity = minLightIntensity + Random.value * (maxLightIntensity - minLightIntensity);
		}
		if (selfEnable)
		{
			renderer.enabled = true;
			if (hasLight)
			{
				light.enabled = true;
			}
		}
	}

	private void Start()
	{
		OnPoolSpawn();
	}

	protected override void Awake()
	{
		if (localTransform == null)
		{
			localTransform = transform;
		}
		scaleKeys = scale.keys;
		rotationKeys = rotation.keys;
		alphaKeys = alpha.keys;
		if (!mat)
		{
			mat = new Material(renderer.material);
			renderer.material = mat;
		}
		localScaleCached = localTransform.localScale;
		if (RandomTextureOffset)
		{
			mat.mainTextureScale = new Vector2((float)xframes / (float)nframes, (float)yframes / (float)nframes);
		}
		else if (nframes != -1)
		{
			mat.mainTextureScale = new Vector2((float)xframes / (float)nframes, (float)yframes / (float)nframes);
		}
	}

	private void OnEnable()
	{
		if (scaleKeys == null)
		{
			scaleKeys = scale.keys;
		}
		if (rotationKeys == null)
		{
			rotationKeys = rotation.keys;
		}
		if (alphaKeys == null)
		{
			alphaKeys = alpha.keys;
		}
	}

	private void OnDestroy()
	{
		if ((bool)mat)
		{
			renderer.material = renderer.sharedMaterial;
			Object.DestroyImmediate(mat);
		}
	}

	[Obfuscation(Exclude = true)]
	private void Hide()
	{
		OnPoolDespawn();
	}

	private void LateUpdate()
	{
		if (rotateTowardsCamera && Camera.mainCamera != null)
		{
			localTransform.LookAt(Camera.mainCamera.transform.position);
			if (randomRotation)
			{
				if (rotationKeys.Length != 0)
				{
					localTransform.localRotation *= localRotation * Quaternion.Euler(0f, 0f, rotation.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time));
				}
				else
				{
					localTransform.localRotation *= localRotation;
				}
			}
		}
		if (!RandomTextureOffset && nframes != -1)
		{
			cframe = (int)(((CW.Port.GameTime.realtimeSinceStartup) - startTime) / (endTime - startTime) * (float)nframes);
			x = cframe % xframes;
			y = yframes - 1 - cframe / yframes;
			mat.mainTextureOffset = new Vector2((float)x / (float)xframes, (float)y / (float)yframes);
		}
		if (scaleKeys.Length != 0)
		{
			localTransform.localScale = localScale * scale.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time);
		}
		else
		{
			localTransform.localScale = localScale;
		}
		if (TintShader)
		{
			mat.SetColor("_TintColor", new Color(1f, 1f, 1f, alpha.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time)));
		}
		else
		{
			mat.color = new Color(1f, 1f, 1f, alpha.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time));
		}
		if (hasLight)
		{
			light.range = scale.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time) * lightRange;
			light.intensity = alpha.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time) * lightIntensity;
		}
	}
}
