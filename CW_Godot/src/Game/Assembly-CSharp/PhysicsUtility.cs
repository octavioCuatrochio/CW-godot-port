using CW.Port;
using CW.UI;

internal class PhysicsUtility
{
	private const float ZERO_TOLERANCE = 1E-06f;

	public static int level_layers => (1 << LayerMask.NameToLayer("physics")) | (1 << LayerMask.NameToLayer("indoor")) | (1 << LayerMask.NameToLayer("indoor_culling")) | (1 << LayerMask.NameToLayer("outdoor")) | (1 << LayerMask.NameToLayer("outdoor_culling")) | (1 << LayerMask.NameToLayer("terrain"));

	public static int physics_layers => (1 << LayerMask.NameToLayer("physics")) | (1 << LayerMask.NameToLayer("physics_move")) | (1 << LayerMask.NameToLayer("terrain"));

	private static void GenerateComplementBasis(ref Vector3 vec0, ref Vector3 vec1, ref Vector3 vec2)
	{
		if (Godot.Mathf.Abs(vec2[0]) >= Godot.Mathf.Abs(vec2[1]))
		{
			float num = 1f / Godot.Mathf.Sqrt(vec2[0] * vec2[0] + vec2[2] * vec2[2]);
			vec0[0] = (0f - vec2[2]) * num;
			vec0[1] = 0f;
			vec0[2] = vec2[0] * num;
			vec1[0] = vec2[1] * vec0[2];
			vec1[1] = vec2[2] * vec0[0] - vec2[0] * vec0[2];
			vec1[2] = (0f - vec2[1]) * vec0[0];
		}
		else
		{
			float num = 1f / Godot.Mathf.Sqrt(vec2[1] * vec2[1] + vec2[2] * vec2[2]);
			vec0[0] = 0f;
			vec0[1] = vec2[2] * num;
			vec0[2] = (0f - vec2[1]) * num;
			vec1[0] = vec2[1] * vec0[2] - vec2[2] * vec0[1];
			vec1[1] = (0f - vec2[0]) * vec0[2];
			vec1[2] = vec2[0] * vec0[1];
		}
	}

	public static RaycastHit[] SphereCastAll(Ray ray, Vector3 center, float radius)
	{
		int num = 0;
		float[] array = new float[2];
		Vector3[] array2 = new Vector3[2];
		RaycastHit[] result = new RaycastHit[0];
		Vector3 vector = ray.origin - center;
		float num2 = Vector3.Dot(vector, vector) - radius * radius;
		float num3;
		float f;
		if (num2 <= 0f)
		{
			num3 = Vector3.Dot(ray.direction, vector);
			f = num3 * num3 - num2;
			float num4 = Godot.Mathf.Sqrt(f);
			array[0] = 0f - num3 + num4;
			ref Vector3 reference = ref array2[0];
			reference = ray.origin + array[0] * ray.direction;
			num = 1;
			result = new RaycastHit[1];
			result[0].point = array2[0];
			return result;
		}
		num3 = Vector3.Dot(ray.direction, vector);
		if (num3 >= 0f)
		{
			num = 0;
			return result;
		}
		f = num3 * num3 - num2;
		if (f < 0f)
		{
			num = 0;
		}
		else if (f >= 1E-06f)
		{
			float num4 = Godot.Mathf.Sqrt(f);
			array[0] = 0f - num3 - num4;
			array[1] = 0f - num3 + num4;
			ref Vector3 reference2 = ref array2[0];
			reference2 = ray.origin + array[0] * ray.direction;
			ref Vector3 reference3 = ref array2[1];
			reference3 = ray.origin + array[1] * ray.direction;
			num = 2;
		}
		else
		{
			array[0] = 0f - num3;
			ref Vector3 reference4 = ref array2[0];
			reference4 = ray.origin + array[0] * ray.direction;
			num = 1;
		}
		result = new RaycastHit[num];
		for (int i = 0; i < num; i++)
		{
			result[i].point = array2[i];
		}
		return result;
	}

	public static eRaycastHit[] CapsuleCastAll(Ray ray, CapsuleCollider capsule, Vector3 position, Quaternion rotation)
	{
		Vector3 vector = position + rotation * capsule.center;
		Vector3 vector2 = Vector3.up;
		if (capsule.direction == 0)
		{
			vector2 = Vector3.left;
		}
		if (capsule.direction == 1)
		{
			vector2 = Vector3.up;
		}
		if (capsule.direction == 2)
		{
			vector2 = Vector3.forward;
		}
		Vector3 vector3 = rotation * vector2;
		float radius = capsule.radius;
		float height = capsule.height;
		float[] array = new float[2];
		Vector3 vec = Vector3.zero;
		Vector3 vec2 = Vector3.zero;
		Vector3 vec3 = vector3;
		GenerateComplementBasis(ref vec, ref vec2, ref vec3);
		float num = radius * radius;
		float num2 = Mathf.Max(height / 2f - radius, 0f);
		Vector3 rhs = ray.origin - vector;
		Vector3 vector4 = new Vector3(Vector3.Dot(vec, rhs), Vector3.Dot(vec2, rhs), Vector3.Dot(vec3, rhs));
		float num3 = Vector3.Dot(vec3, ray.direction);
		if (Godot.Mathf.Abs(num3) >= 0.999999f)
		{
			float num4 = num - vector4.x * vector4.x - vector4.y * vector4.y;
			if (num4 < 0f)
			{
				return new eRaycastHit[0];
			}
			float num5 = Godot.Mathf.Sqrt(num4) + num2;
			if (num3 > 0f)
			{
				array[0] = 0f - vector4.z - num5;
				array[1] = 0f - vector4.z + num5;
			}
			else
			{
				array[0] = vector4.z - num5;
				array[1] = vector4.z + num5;
			}
			eRaycastHit[] array2;
			if (array[0] <= 0f)
			{
				array2 = new eRaycastHit[1];
				array2[0].point = ray.origin + ray.direction * array[1];
				array2[0].distance = array[1];
			}
			else if (array[1] <= 0f)
			{
				array2 = new eRaycastHit[1];
				array2[0].point = ray.origin + ray.direction * array[0];
				array2[0].distance = array[0];
			}
			else
			{
				array2 = new eRaycastHit[2];
				array2[0].point = ray.origin + ray.direction * array[0];
				array2[1].point = ray.origin + ray.direction * array[1];
				array2[0].distance = array[0];
				array2[1].distance = array[1];
			}
			return array2;
		}
		Vector3 vector5 = new Vector3(Vector3.Dot(vec, ray.direction), Vector3.Dot(vec2, ray.direction), num3);
		float num6 = vector4.x * vector4.x + vector4.y * vector4.y - num;
		float num7 = vector4.x * vector5.x + vector4.y * vector5.y;
		float num8 = vector5.x * vector5.x + vector5.y * vector5.y;
		float num9 = num7 * num7 - num6 * num8;
		if (num9 < 0f)
		{
			return new eRaycastHit[0];
		}
		int num10 = 0;
		if (num9 > 1E-06f)
		{
			float num11 = Godot.Mathf.Sqrt(num9);
			float num12 = 1f / num8;
			float num13 = (0f - num7 - num11) * num12;
			float f = vector4.z + num13 * vector5.z;
			if (Godot.Mathf.Abs(f) <= num2)
			{
				array[num10++] = num13;
			}
			num13 = (0f - num7 + num11) * num12;
			f = vector4.z + num13 * vector5.z;
			if (Godot.Mathf.Abs(f) <= num2)
			{
				array[num10++] = num13;
			}
			if (num10 == 2)
			{
				eRaycastHit[] array3 = new eRaycastHit[2];
				array3[0].point = ray.origin + ray.direction * array[0];
				array3[1].point = ray.origin + ray.direction * array[1];
				array3[0].distance = array[0];
				array3[1].distance = array[1];
				return array3;
			}
		}
		else
		{
			float num13 = (0f - num7) / num8;
			float f = vector4.z + num13 * vector5.z;
			if (Godot.Mathf.Abs(f) <= num2)
			{
				array[0] = num13;
				eRaycastHit[] array4 = new eRaycastHit[1];
				array4[0].point = ray.origin + ray.direction * array[0];
				return array4;
			}
		}
		float num14 = vector4.z + num2;
		num7 += num14 * vector5.z;
		num6 += num14 * num14;
		num9 = num7 * num7 - num6;
		if (num9 > 1E-06f)
		{
			float num11 = Godot.Mathf.Sqrt(num9);
			float num13 = 0f - num7 - num11;
			float f = vector4.z + num13 * vector5.z;
			if (f <= 0f - num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num15 = array[0];
						array[0] = array[1];
						array[1] = num15;
					}
					eRaycastHit[] array5 = new eRaycastHit[2];
					array5[0].point = ray.origin + ray.direction * array[0];
					array5[1].point = ray.origin + ray.direction * array[1];
					array5[0].distance = array[0];
					array5[1].distance = array[1];
					return array5;
				}
			}
			num13 = 0f - num7 + num11;
			f = vector4.z + num13 * vector5.z;
			if (f <= 0f - num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num16 = array[0];
						array[0] = array[1];
						array[1] = num16;
					}
					eRaycastHit[] array6 = new eRaycastHit[2];
					array6[0].point = ray.origin + ray.direction * array[0];
					array6[1].point = ray.origin + ray.direction * array[1];
					array6[0].distance = array[0];
					array6[1].distance = array[1];
					return array6;
				}
			}
		}
		else if (Godot.Mathf.Abs(num9) <= 1E-06f)
		{
			float num13 = 0f - num7;
			float f = vector4.z + num13 * vector5.z;
			if (f <= 0f - num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num17 = array[0];
						array[0] = array[1];
						array[1] = num17;
					}
					eRaycastHit[] array7 = new eRaycastHit[2];
					array7[0].point = ray.origin + ray.direction * array[0];
					array7[1].point = ray.origin + ray.direction * array[1];
					array7[0].distance = array[0];
					array7[1].distance = array[1];
					return array7;
				}
			}
		}
		num7 -= 2f * num2 * vector5.z;
		num6 -= 4f * num2 * vector4.z;
		num9 = num7 * num7 - num6;
		if (num9 > 1E-06f)
		{
			float num11 = Godot.Mathf.Sqrt(num9);
			float num13 = 0f - num7 - num11;
			float f = vector4.z + num13 * vector5.z;
			if (f >= num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num18 = array[0];
						array[0] = array[1];
						array[1] = num18;
					}
					eRaycastHit[] array8 = new eRaycastHit[2];
					array8[0].point = ray.origin + ray.direction * array[0];
					array8[1].point = ray.origin + ray.direction * array[1];
					array8[0].distance = array[0];
					array8[1].distance = array[1];
					return array8;
				}
			}
			num13 = 0f - num7 + num11;
			f = vector4.z + num13 * vector5.z;
			if (f >= num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num19 = array[0];
						array[0] = array[1];
						array[1] = num19;
					}
					eRaycastHit[] array9 = new eRaycastHit[2];
					array9[0].point = ray.origin + ray.direction * array[0];
					array9[1].point = ray.origin + ray.direction * array[1];
					array9[0].distance = array[0];
					array9[1].distance = array[1];
					return array9;
				}
			}
		}
		else if (Godot.Mathf.Abs(num9) <= 1E-06f)
		{
			float num13 = 0f - num7;
			float f = vector4.z + num13 * vector5.z;
			if (f >= num2)
			{
				array[num10++] = num13;
				if (num10 == 2)
				{
					if (array[0] > array[1])
					{
						float num20 = array[0];
						array[0] = array[1];
						array[1] = num20;
					}
					eRaycastHit[] array10 = new eRaycastHit[2];
					array10[0].point = ray.origin + ray.direction * array[0];
					array10[1].point = ray.origin + ray.direction * array[1];
					array10[0].distance = array[0];
					array10[1].distance = array[1];
					return array10;
				}
			}
		}
		eRaycastHit[] array11 = new eRaycastHit[num10];
		for (int i = 0; i < num10; i++)
		{
			array11[i].point = ray.origin + ray.direction * array[i];
			array11[i].distance = array[i];
		}
		return array11;
	}

	public static void SetCollisionMatrix()
	{
		CW.Port.Log.Warning("Should not use this!!!");
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				Physics.IgnoreLayerCollision(i, j, ignore: true);
			}
		}
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_capsules"), LayerMask.NameToLayer("terrain"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_capsules"), LayerMask.NameToLayer("physics"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_capsules"), LayerMask.NameToLayer("physics_move"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_capsules"), LayerMask.NameToLayer("terrain"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_capsules"), LayerMask.NameToLayer("physics"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_capsules"), LayerMask.NameToLayer("physics_move"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("physics"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("indoor"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("indoor_culling"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("outdoor"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("outdoor_culling"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("client_ragdoll"), LayerMask.NameToLayer("terrain"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("physics"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("indoor"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("indoor_culling"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("outdoor"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("outdoor_culling"), ignore: false);
		Physics.IgnoreLayerCollision(LayerMask.NameToLayer("server_ragdoll"), LayerMask.NameToLayer("terrain"), ignore: false);
	}
}
