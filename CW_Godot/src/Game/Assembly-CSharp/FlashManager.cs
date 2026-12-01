using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
public class FlashManager
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class Flash
	{
		private Vector3 _pos;

		private float _size;

		private float _fallof;

		private float _energy;

		public Flash(Vector3 pos, float size, float time)
		{
			_pos = pos;
			_size = size;
			_energy = 1f;
			_fallof = 1f / time;
		}

		public bool Draw(float delta)
		{
			Vector3 vector = _camera.WorldToScreenPoint(_pos);
			_energy -= _fallof * delta;
			if (_energy < 0f)
			{
				return true;
			}
			if (vector.z < 0f)
			{
				return false;
			}
			if (Physics.Linecast(_pos, _cameraPos, 4458496))
			{
				return false;
			}
			Vector3 vector2 = _pos - _cameraPos;
			int num = (int)(_size / vector2.magnitude);
			int num2 = num >> 1;
			Rect screenRect = new Rect(vector.x - (float)num2, (float)CW.Port.Display.height - vector.y - (float)num2, num, num);
			ui.GraphicsDrawTexture(screenRect, Texutre, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, new Color(_energy, _energy, _energy, 1f), Material);
			return false;
		}
	}

	public Texture Tex;

	public Material Mat;

	public static Texture Texutre;

	public static Material Material;

	private static Camera _camera;

	private static Vector3 _cameraPos;

	private static LinkedList<Flash> _flashs = new LinkedList<Flash>();

	public void Init()
	{
		Texutre = Tex;
		Material = Mat;
	}

	public static void Add(Vector3 pos, float size, float time)
	{
		_flashs.AddLast(new Flash(pos, size, time));
	}

	public static void Update()
	{
		if (_flashs.Count == 0)
		{
			return;
		}
		_camera = Camera.main ?? Camera.mainCamera;
		if (_camera == null)
		{
			return;
		}
		_cameraPos = _camera.transform.position;
		float deltaTime = CW.Port.GameTime.deltaTime;
		LinkedListNode<Flash> linkedListNode = _flashs.First;
		while (linkedListNode != null)
		{
			Flash value = linkedListNode.Value;
			if (value.Draw(deltaTime))
			{
				LinkedListNode<Flash> node = linkedListNode;
				linkedListNode = linkedListNode.Next;
				_flashs.Remove(node);
			}
			else
			{
				linkedListNode = linkedListNode.Next;
			}
		}
	}
}
