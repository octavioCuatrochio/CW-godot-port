using CW.Port;
using CW.UI;

public class Flicker : MonoBehaviour
{
	public enum CurveType
	{
		SelectTypeForGenerate,
		Random,
		Sin,
		Triangle,
		Saw,
		Square
	}

	public float Frequency = 1f;

	public float Intensity = 1f;

	public float IntensityShift;

	public float TimeShift;

	public AnimationCurve Curve;

	public CurveType Generate;

	public bool RandomTimeShift;

	public bool FullRandomCurve;

	private Light _light;

	private float _rndSeed;

	private void Awake()
	{
		if (RandomTimeShift)
		{
			TimeShift = Random.value * 300f;
		}
		_light = light;
		_rndSeed = Random.value * 10f;
	}

	private void OnValidate()
	{
		if (Generate != CurveType.SelectTypeForGenerate)
		{
			Curve = GetCurve(Generate);
			AnimationCurve curve = Curve;
			WrapMode wrapMode = WrapMode.Loop;
			Curve.preWrapMode = wrapMode;
			curve.postWrapMode = wrapMode;
			Generate = CurveType.SelectTypeForGenerate;
		}
	}

	private AnimationCurve GetCurve(CurveType type)
	{
		switch (type)
		{
		case CurveType.Sin:
			return new AnimationCurve(new Keyframe(0f, 0.5f, 4f, 4f), new Keyframe(0.5f, 0.5f, -4f, -4f), new Keyframe(1f, 0.5f, 4f, 4f));
		case CurveType.Random:
		{
			Keyframe[] array4 = new Keyframe[24];
			float value;
			for (int i = 2; i < array4.Length; i++)
			{
				value = Random.value;
				value = value * value * 30f;
				ref Keyframe reference = ref array4[i];
				reference = new Keyframe(Random.value, 0.5f + Random.value * 0.5f, value, value);
			}
			float value2 = Random.value;
			value = Random.value;
			value = value * value * 90f;
			ref Keyframe reference2 = ref array4[0];
			reference2 = new Keyframe(0f, value2, value, value);
			ref Keyframe reference3 = ref array4[1];
			reference3 = new Keyframe(1f, value2, value, value);
			return new AnimationCurve(array4);
		}
		case CurveType.Saw:
		{
			Keyframe[] array3 = new Keyframe[2]
			{
				new Keyframe(0f, 0f, 1f, 1f),
				new Keyframe(1f, 1f, 1f, 1f)
			};
			array3[0].tangentMode = 10;
			array3[1].tangentMode = 10;
			return new AnimationCurve(array3);
		}
		case CurveType.Square:
		{
			Keyframe[] array2 = new Keyframe[3]
			{
				new Keyframe(0f, 0f, float.PositiveInfinity, float.PositiveInfinity),
				new Keyframe(0.5f, 1f, float.PositiveInfinity, float.PositiveInfinity),
				new Keyframe(1f, 1f, float.PositiveInfinity, float.PositiveInfinity)
			};
			array2[0].tangentMode = 31;
			array2[1].tangentMode = 31;
			array2[2].tangentMode = 31;
			return new AnimationCurve(array2);
		}
		case CurveType.Triangle:
		{
			Keyframe[] array = new Keyframe[3]
			{
				new Keyframe(0f, 0f, -2f, 2f),
				new Keyframe(0.5f, 1f, 2f, -2f),
				new Keyframe(1f, 0f, -2f, 2f)
			};
			array[0].tangentMode = 10;
			array[1].tangentMode = 10;
			array[2].tangentMode = 10;
			return new AnimationCurve(array);
		}
		default:
			return new AnimationCurve();
		}
	}

	private void Update()
	{
		float num = TimeShift + CW.Port.GameTime.time * Frequency;
		if (FullRandomCurve)
		{
			_light.intensity = IntensityShift + Mathf.PerlinNoise(num, _rndSeed) * Intensity;
		}
		else
		{
			_light.intensity = IntensityShift + Curve.Evaluate(num) * Intensity;
		}
	}
}
