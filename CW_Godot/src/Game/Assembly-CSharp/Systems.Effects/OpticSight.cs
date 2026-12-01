using System;
using CW.Port;
using CW.UI;

namespace Systems.Effects;

public class OpticSight : MonoBehaviour
{
	public enum Direction
	{
		X_negative,
		Y_negative,
		Z_negative,
		X_positive,
		Y_positive,
		Z_positive
	}

	public Material CameraFrontWindow;

	public Camera OpticCamera;

	public Direction SightDirection;

	private float _minDot;

	public float Angle;

	private Mesh _mesh;

	private void Awake()
	{
		_mesh = GetMesh();
		UpdateMinDot();
	}

	private static Mesh GetMesh()
	{
		Vector3[] vertices = new Vector3[4]
		{
			new Vector3(1f, -1f, 0f),   // REWRITE 4.1b-2: literal Unity-local vertices, x mirrored (keeps the faces Unity's: mesh data is Godot-local)
			new Vector3(1f, 1f, 0f),
			new Vector3(-1f, -1f, 0f),
			new Vector3(-1f, 1f, 0f)
		};
		Vector2[] uv = new Vector2[4]
		{
			new Vector2(0f, 0f),
			new Vector2(0f, 1f),
			new Vector2(1f, 0f),
			new Vector2(1f, 1f)
		};
		int[] triangles = new int[6] { 0, 2, 3, 3, 1, 0 };
		Mesh mesh = new Mesh();
		mesh.vertices = vertices;
		mesh.uv = uv;
		mesh.triangles = triangles;
		return mesh;
	}

	private void Update()
	{
		if (!(OpticCamera == null))
		{
			if (OpticCamera.enabled)
			{
				Graphics.DrawMesh(_mesh, Vector3.zero, Quaternion.identity, CameraFrontWindow, 0, OpticCamera, 0, null, castShadows: false, receiveShadows: true);
			}
			if (!(Camera.current == null))
			{
				float dot = GetDot();
			}
		}
	}

	private void UpdateMinDot()
	{
		_minDot = Godot.Mathf.Cos(Angle * ((float)Math.PI / 180f));
	}

	private float GetDot()
	{
		Transform transform = Camera.current.transform;
		Transform transform2 = base.transform;
		Vector3 normalized = (transform.position - transform2.position).normalized;
		Vector3 direction = transform2.forward;
		switch (SightDirection)
		{
		case Direction.X_positive:
			direction = new Vector3(-1f, 0f, 0f);   // REWRITE 4.1b-2: Unity local +x is -x in Godot space
			break;
		case Direction.X_negative:
			direction = new Vector3(1f, 0f, 0f);
			break;
		case Direction.Y_positive:
			direction = new Vector3(0f, 1f, 0f);
			break;
		case Direction.Y_negative:
			direction = new Vector3(0f, -1f, 0f);
			break;
		case Direction.Z_positive:
			direction = new Vector3(0f, 0f, 1f);
			break;
		case Direction.Z_negative:
			direction = new Vector3(0f, 0f, -1f);
			break;
		}
		return Vector3.Dot(normalized, transform2.TransformDirection(direction));
	}
}
