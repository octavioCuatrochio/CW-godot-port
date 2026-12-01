using CW.Port;
using CW.UI;

internal class BinocularHighLighting
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class CenterArea
	{
		private Texture _texture;

		private Rect _reticleRect;

		private Rect _viewFrame;

		private float _texSizeRelativeToScreen;

		private float _sizeRelativeToTexture;

		private Vector2 _center;

		private float _sqrRadius;

		private UiStyle _distanceStyle;

		private UiStyle _multiplicityStyle;

		private Rect _distanceRect;

		private Rect _multiplicityRect;

		public string DistanceText;

		public string MultiplicityText;

		public CenterArea(Texture texture, float texSizeRelativeToScreen, float sizeRelativeToTexture)
		{
			_texture = texture;
			_texSizeRelativeToScreen = texSizeRelativeToScreen;
			_sizeRelativeToTexture = sizeRelativeToTexture;
			_distanceStyle = new UiStyle
			{
				alignment = TextAnchor.UpperLeft,
				normal = 
				{
					textColor = new Color(0f, 0f, 0f, 0.58f)
				},
				font = MainGUI.Instance.fontMicra
			};
			_multiplicityStyle = new UiStyle
			{
				alignment = TextAnchor.LowerRight,
				normal = 
				{
					textColor = new Color(0f, 0f, 0f, 0.58f)
				},
				font = MainGUI.Instance.fontMicra
			};
			UtilsScreen.OnScreenChange += UpdateSize;
			UpdateSize();
		}

		private void UpdateSize()
		{
			_center = UtilsScreen.Size * 0.5f;
			float num = UtilsScreen.Size.y * _texSizeRelativeToScreen;
			float num2 = num * ((float)_texture.width / (float)_texture.height);
			float num3 = num * 0.5f;
			_sqrRadius = num3 * _sizeRelativeToTexture;
			_viewFrame = new Rect(_center.x - _sqrRadius, _center.y - _sqrRadius, _sqrRadius * 2f, _sqrRadius * 2f);
			_sqrRadius *= _sqrRadius;
			_reticleRect = new Rect(_center.x - num2 * 0.5f, _center.y - num3, num2, num);
			_distanceRect = new Rect(_reticleRect.xMin + _reticleRect.width * 0.007f, _reticleRect.y + _reticleRect.height * 0.5f, _reticleRect.width * 0.5f, 40f);
			_multiplicityRect = new Rect(_reticleRect.xMin + _reticleRect.width * 0.5f, _reticleRect.y + _reticleRect.height * 0.475f - 40f, _reticleRect.width * 0.495f, 40f);
			UiStyle multiplicityStyle = _multiplicityStyle;
			int fontSize = (int)(num * 0.05f);
			_distanceStyle.fontSize = fontSize;
			multiplicityStyle.fontSize = fontSize;
		}

		public void Draw()
		{
			ui.DrawTexture(_reticleRect, _texture);
			ui.Label(_distanceRect, DistanceText, _distanceStyle);
			ui.Label(_multiplicityRect, MultiplicityText, _multiplicityStyle);
		}

		private bool RadiusContains(Vector2 point)
		{
			return _sqrRadius > (_center - point).sqrMagnitude;
		}

		public bool Contains(Rect rect)
		{
			if (!ContainsRect(rect))
			{
				return false;
			}
			if (rect.Contains(_center))
			{
				return true;
			}
			if (_center.x < rect.xMin)
			{
				if (_center.y < rect.yMin)
				{
					return RadiusContains(new Vector2(rect.xMin, rect.yMin));
				}
				if (_center.y > rect.yMax)
				{
					return RadiusContains(new Vector2(rect.xMin, rect.yMax));
				}
			}
			else if (_center.x > rect.xMax)
			{
				if (_center.y < rect.yMin)
				{
					return RadiusContains(new Vector2(rect.xMax, rect.yMin));
				}
				if (_center.y > rect.yMax)
				{
					return RadiusContains(new Vector2(rect.xMax, rect.yMax));
				}
			}
			return true;
		}

		private bool ContainsRect(Rect rect)
		{
			if (_viewFrame.xMin > rect.xMax)
			{
				return false;
			}
			if (_viewFrame.xMax < rect.xMin)
			{
				return false;
			}
			if (_viewFrame.yMin > rect.yMax)
			{
				return false;
			}
			if (_viewFrame.yMax < rect.yMin)
			{
				return false;
			}
			return true;
		}
	}

	private static UiStyle _style;

	private static Camera _camera;

	private float _progressVal;

	private CenterArea _centerArea;

	private bool _process;

	private float _nextTime;

	private float _delay;

	private float _duration = 3f;

	public string DistanceText
	{
		set
		{
			_centerArea.DistanceText = value;
		}
	}

	public string MultiplicityText
	{
		set
		{
			_centerArea.MultiplicityText = value;
		}
	}

	public bool Enable { get; set; }

	public BinocularHighLighting()
	{
		_centerArea = new CenterArea(StartData.binocular.Reticle, 32f / 135f, 0.3f);
	}

	public void Start(float delay)
	{
		if (Enable && !_process)
		{
			_process = true;
			_nextTime = CW.Port.GameTime.time + delay;
			_delay = delay;
			_progressVal = 0f;
		}
	}

	public void Stop()
	{
		if (Enable && _process)
		{
			_process = false;
		}
	}

	public void Update()
	{
		if (_camera == null)
		{
			_camera = Camera.mainCamera ?? Camera.main;
			if (_camera == null)
			{
				return;
			}
		}
		if (Enable && _process)
		{
			if (_nextTime < CW.Port.GameTime.time)
			{
				_process = false;
				MarkObjects();
				_nextTime = CW.Port.GameTime.time + _duration;
			}
			else
			{
				_progressVal = 1f - (_nextTime - CW.Port.GameTime.time) / _delay;
			}
		}
	}

	private void MarkObjects()
	{
		EntityMoveController[] array = (EntityMoveController[])Object.FindObjectsOfType(typeof(EntityMoveController));
		EntityMoveController[] array2 = array;
		foreach (EntityMoveController entityMoveController in array2)
		{
			SkinnedMeshRenderer[] componentsInChildren = entityMoveController.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: false);
			SkinnedMeshRenderer[] array3 = componentsInChildren;
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in array3)
			{
				if (skinnedMeshRenderer.enabled && CalculateAndGetRect(skinnedMeshRenderer, out var rect) && _centerArea.Contains(rect))
				{
					int id = entityMoveController.transform.parent.GetComponent<EntityNetPlayer>().ID;
					MarkPlayer(id);
				}
			}
		}
	}

	public bool CalculateAndGetRect(Renderer renderer, out Rect rect)
	{
		rect = default;
		Bounds bounds = renderer.bounds;
		Vector3 center = bounds.center;
		Vector3 position = _camera.transform.position;
		float magnitude = (center - position).magnitude;
		if (magnitude < 2f)
		{
			return false;
		}
		if (Physics.Linecast(center, position, 4458496))
		{
			return false;
		}
		center.y += bounds.extents.y;
		Vector3 vector = _camera.WorldToScreenPoint(center);
		center.y -= bounds.size.y;
		Vector3 vector2 = _camera.WorldToScreenPoint(center) - vector;
		vector2.x = (0f - vector2.y) / bounds.size.y;
		rect = new Rect(vector.x - vector2.x * 0.5f, (float)CW.Port.Display.height - vector.y, vector2.x, 0f - vector2.y);
		return true;
	}

	private void MarkPlayer(int id)
	{
		if (Main.IsGameLoaded)
		{
			if (Peer.ClientGame.IsTeamGame)
			{
				Peer.ClientGame.LocalPlayer.ToServer("PlayerHilight", id);
			}
			else
			{
				EventFactory.Call("AddEnemy", id);
			}
		}
	}

	public void Draw()
	{
		_centerArea.Draw();
		if (Enable && _process)
		{
			Rect position = new Rect(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 30, 200f, BannerGUI.I.placement_progressbar[0].height);
			Texture image = BannerGUI.I.placement_progressbar[1];
			ui.GuiColor = new Color(1f, 1f, 1f, 0.15f);
			ui.DrawTexture(position, image);
			position.width *= _progressVal;
			ui.GuiColor = Color.white;
			ui.DrawTexture(position, image);
		}
	}
}
