using System;
using CW.Port;
using CW.UI;

public static class FastRndom
{
	internal class Unrepeated
	{
		private int _lastRandom;

		private int _maxRandom;

		public Unrepeated(int maxRandom)
		{
			_maxRandom = maxRandom;
		}

		public int Get()
		{
			_rnd1 ^= _rnd1 << 7;
			_rnd1 ^= _rnd1 >> 3;
			int num = ((_rnd1 >= 0) ? _rnd1 : (-_rnd1)) % _maxRandom;
			if (num == _lastRandom)
			{
				num++;
			}
			_lastRandom = num;
			return num % _maxRandom;
		}
	}

	private const int Count = 256;

	private static int _rnd1;

	private static uint _rnd2;

	private static int _rndI;

	private static float[] _floats;

	private static Vector3[] _vectors;

	private static Vector3[] _hemisphereVectors;

	private static Vector3[] _circleVectors;

	private static float[] _fRotations;

	static FastRndom()
	{
		_rnd1 = 242313459;
		_rnd2 = 242313459u;
		_floats = RandomsF(256);
		_fRotations = RandomsF(256, 360f);
		_vectors = RandomsV(256, () => CW.Port.Random.onUnitSphere);
		_hemisphereVectors = RandomsV(256, () =>
		{
			Vector3 insideUnitSphere = CW.Port.Random.insideUnitSphere;
			if (insideUnitSphere.y < 0f)
			{
				insideUnitSphere.y = 0f - insideUnitSphere.y;
			}
			insideUnitSphere.y += 0.3f;
			return insideUnitSphere.normalized;
		});
		_circleVectors = RandomsV(256, () =>
		{
			Vector2 normalized = new Vector2(0.5f - CW.Port.Random.value, 0.5f - CW.Port.Random.value).normalized;
			return new Vector3(normalized.x, 0f, normalized.y);
		});
	}

	public static int Int()
	{
		_rnd1 ^= _rnd1 << 7;
		_rnd1 ^= _rnd1 >> 3;
		return _rnd1;
	}

	public static int Int(int max)
	{
		if (max == 0)
		{
			return 0;
		}
		_rnd1 ^= _rnd1 << 7;
		_rnd1 ^= _rnd1 >> 3;
		return ((_rnd1 >= 0) ? _rnd1 : (-_rnd1)) % max;
	}

	public static int Int(int start, int diapazone)
	{
		_rnd1 ^= _rnd1 << 7;
		_rnd1 ^= _rnd1 >> 3;
		return start + ((_rnd1 >= 0) ? _rnd1 : (-_rnd1)) % diapazone;
	}

	public static uint Uint()
	{
		_rnd2 ^= _rnd2 << 7;
		_rnd2 ^= _rnd2 >> 3;
		return _rnd2;
	}

	public static float Float()
	{
		if (--_rndI < 0)
		{
			_rndI = 255;
		}
		return _floats[_rndI];
	}

	public static float FloatRotation()
	{
		if (--_rndI < 0)
		{
			_rndI = 255;
		}
		return _fRotations[_rndI];
	}

	public static Vector3 VectorNormalized()
	{
		if (--_rndI < 0)
		{
			_rndI = 255;
		}
		return _vectors[_rndI];
	}

	public static Vector3 VectorHemisphere()
	{
		if (--_rndI < 0)
		{
			_rndI = 255;
		}
		return _hemisphereVectors[_rndI];
	}

	public static Vector3 VectorCircle()
	{
		if (--_rndI < 0)
		{
			_rndI = 255;
		}
		return _circleVectors[_rndI];
	}

	private static float[] RandomsF(int length, float mult = 1f)
	{
		float[] array = new float[length];
		if (mult == 1f)
		{
			for (int i = 0; i < length; i++)
			{
				array[i] = CW.Port.Random.value;
			}
		}
		else
		{
			for (int j = 0; j < length; j++)
			{
				array[j] = CW.Port.Random.value * mult;
			}
		}
		return array;
	}

	private static Vector3[] RandomsV(int length, Func<Vector3> func)
	{
		Vector3[] array = new Vector3[length];
		for (int i = 0; i < length; i++)
		{
			ref Vector3 reference = ref array[i];
			reference = func();
		}
		return array;
	}
}
