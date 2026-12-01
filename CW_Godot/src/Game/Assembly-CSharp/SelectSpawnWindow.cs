using System;
using System.Collections.Generic;
using Samples;
using CW.Port;
using CW.UI;

[Serializable]
internal class SelectSpawnWindow : Execute
{
	public Vector2 publicPos = default;

	private Vector2 pos = default;

	public bool CenteredX;

	public bool CenteredY;

	public UiContent homePoint = new UiContent();

	public UiContent enemyPoint = new UiContent();

	public UiContent enemyHome = new UiContent();

	public UiContent neutral = new UiContent();

	public UiContent spawnPoint = new UiContent();

	public UiContent spawnButton = new UiContent();

	public UiContent mapHint = new UiContent();

	public Texture2D mapTexture;

	protected Texture2D level;

	public Texture2D RadarTexture;

	[HideInInspector]
	public Vector3 UpperLeft = default;

	[HideInInspector]
	public Vector3 LowerRight = default;

	public bool Enabled = true;

	public float visibility;

	[HideInInspector]
	public SpawnEngine engine = new SpawnEngine();

	private TimerButton timeButton;

	private UiContent radarDescription = new UiContent();

	private List<SpawnButton> buttonsToUpdatePos = new List<SpawnButton>();

	private TacticalPoint[] tacticalPoints;

	private float BackgrOffsetX;

	private Color lastColor;

	private Alpha alpha = new Alpha();

	public Texture2D spawnMap
	{
		get
		{
			return level ?? mapTexture;
		}
		set
		{
			level = value;
		}
	}

	public bool isHidden => alpha.Hiding;

	public void Clear()
	{
		buttonsToUpdatePos.Clear();
		engine.Clear();
	}

	public void SetTacticalPoints(TacticalPoint[] points)
	{
		Clear();
		if (points == null)
		{
			return;
		}
		tacticalPoints = points;
		SpawnButton spawnButton = null;
		for (int i = 0; i < points.Length; i++)
		{
			Vector2 vector = Convert(points[i].gameObject.transform.position, UpperLeft, LowerRight, mapTexture);
			spawnButton = new SpawnButton(vector.x, vector.y, GetImg(points[i]), points[i].NumberOfPoint, !points[i].IsBasePoint);
			buttonsToUpdatePos.Add(spawnButton);
			engine.Add(spawnButton);
			if (points[i].IsHomebase(Peer.ClientGame.LocalPlayer))
			{
				spawnButton.OnClick();
			}
		}
	}

	private UiContent GetImg(TacticalPoint p)
	{
		if (p.pointState == TacticalPointState.neutral)
		{
			return neutral;
		}
		if ((p.pointState == TacticalPointState.usec_homeBase && Peer.ClientGame.LocalPlayer.IsBear) || (p.pointState == TacticalPointState.bear_homeBase && !Peer.ClientGame.LocalPlayer.IsBear))
		{
			return enemyHome;
		}
		if ((p.pointState == TacticalPointState.usec_homeBase && !Peer.ClientGame.LocalPlayer.IsBear) || (p.pointState == TacticalPointState.bear_homeBase && Peer.ClientGame.LocalPlayer.IsBear))
		{
			return homePoint;
		}
		if ((p.pointState == TacticalPointState.usec_captured && Peer.ClientGame.LocalPlayer.IsBear) || (p.pointState == TacticalPointState.bear_captured && !Peer.ClientGame.LocalPlayer.IsBear))
		{
			return enemyPoint;
		}
		if ((p.pointState == TacticalPointState.usec_captured && !Peer.ClientGame.LocalPlayer.IsBear) || (p.pointState == TacticalPointState.bear_captured && Peer.ClientGame.LocalPlayer.IsBear))
		{
			return spawnPoint;
		}
		return null;
	}

	public void execute()
	{
		if (Main.IsDeadOrSpectactor)
		{
			Peer.ClientGame.LocalPlayer.ChooseAmmunition();
			Peer.ClientGame.LocalPlayer.Spawn(engine.SelectedID);
		}
	}

	public void AddHomePoint(Vector3 pos, int ID)
	{
		if (!(spawnMap == null))
		{
			Vector2 vector = Convert(pos, UpperLeft, LowerRight, spawnMap);
			engine.Add(new SpawnButton(this.pos.x + vector.x, this.pos.y + vector.y + 50f, spawnPoint, ID));
		}
	}

	public void AddPoint(Vector3 pos, int ID)
	{
		if (!(spawnMap == null))
		{
			Vector2 vector = Convert(pos, UpperLeft, LowerRight, spawnMap);
			engine.Add(new SpawnButton(this.pos.x + vector.x, this.pos.y + vector.y + 50f, spawnPoint, ID));
		}
	}

	public void SetTimerButton(float t)
	{
		int num = 0;
		int num2 = 0;
		if (timeButton == null || tacticalPoints.Length <= engine.SelectedID)
		{
			return;
		}
		for (int i = 0; i < tacticalPoints.Length; i++)
		{
			if (tacticalPoints[i].isEnemy(Peer.ClientGame.LocalPlayer) == 0 && !tacticalPoints[i].IsBasePoint)
			{
				num2++;
			}
			if (tacticalPoints[i].isEnemy(Peer.ClientGame.LocalPlayer) == -1 && !tacticalPoints[i].IsBasePoint)
			{
				num++;
			}
		}
		if (num2 == 0 && num == 0)
		{
			t *= 3f;
		}
		if (tacticalPoints[engine.SelectedID].IsBasePoint)
		{
			timeButton.Set(t);
		}
		else
		{
			timeButton.Set(t * 1.67f);
		}
	}

	private Vector2 Convert(Vector3 pos, Vector3 UpperLeft, Vector3 LowerRight, Texture2D level)
	{
		Vector3 vector = UpperLeft - LowerRight;
		vector.x = Godot.Mathf.Abs(vector.x);
		vector.y = Godot.Mathf.Abs(vector.y);
		vector.z = Godot.Mathf.Abs(vector.z);
		return new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height);
	}

	public void SelectDefaultPoint(bool isBear)
	{
		for (int i = 0; i < tacticalPoints.Length; i++)
		{
			if (tacticalPoints[i].IsHomebase(Peer.ClientGame.LocalPlayer))
			{
				engine.ClickByID(i);
				break;
			}
		}
	}

	public void DeletePoint(int ID)
	{
		engine.DeleteByID(ID);
	}

	public void OnStart()
	{
		mapHint.text = Language.ChooseDislocate;
		spawnButton.text = Language.Dislocate;
		RefreshPos();
		if (timeButton == null)
		{
			timeButton = new TimerButton(pos.x - 5f, pos.y + 275f, spawnButton);
		}
		RefreshPos();
		BackgrOffsetX = CWGUI.CalcCentredOffset(RadarTexture.width, mapTexture.width);
		timeButton.ex = this;
	}

	private void RefreshPos()
	{
		if (CenteredX)
		{
			pos.x = (CW.Port.Display.width - RadarTexture.width) / 2 + 20;
		}
		if (CenteredY)
		{
			pos.y = (CW.Port.Display.height - RadarTexture.height) / 2 - 65;
		}
		pos += publicPos;
		if (timeButton != null)
		{
			timeButton.SetPos(pos.x - 5f, pos.y + 275f);
		}
		if (engine.SelectedID >= 0 && engine.SelectedID < tacticalPoints.Length)
		{
			radarDescription.text = tacticalPoints[engine.SelectedID].Name;
		}
		else
		{
			radarDescription.text = string.Empty;
		}
	}

	public void OnUpdate()
	{
		if (tacticalPoints == null || buttonsToUpdatePos.Count != tacticalPoints.Length)
		{
			return;
		}
		if (RadarTexture != null)
		{
			RefreshPos();
		}
		if (tacticalPoints == null)
		{
			return;
		}
		for (int i = 0; i < tacticalPoints.Length; i++)
		{
			TacticalPointState pointState = tacticalPoints[i].pointState;
			if ((pointState != TacticalPointState.usec_homeBase && Peer.ClientGame.LocalPlayer.IsBear) || (pointState != TacticalPointState.bear_homeBase && !Peer.ClientGame.LocalPlayer.IsBear))
			{
				buttonsToUpdatePos[i].isClickable = tacticalPoints[i].isEnemy(Peer.ClientGame.LocalPlayer) == 1;
				buttonsToUpdatePos[i].SetContent(GetImg(tacticalPoints[i]));
				Vector2 vector = Convert(tacticalPoints[i].Pos, UpperLeft, LowerRight, mapTexture);
				buttonsToUpdatePos[i].SetPos(pos.x + vector.x, pos.y + vector.y + 50f);
				buttonsToUpdatePos[i].Enabled = true;
			}
			else
			{
				buttonsToUpdatePos[i].Enabled = false;
			}
		}
		int selectedID = engine.SelectedID;
		if (selectedID != -1 && tacticalPoints.Length > selectedID && tacticalPoints[selectedID].isEnemy(Peer.ClientGame.LocalPlayer) != 1)
		{
			SelectDefaultPoint(Peer.ClientGame.LocalPlayer.IsBear);
		}
	}

	public void Hide()
	{
		alpha.Hide(0f, 0f);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (Enabled)
		{
			if (!alpha.Showing)
			{
				alpha.Show(0.5f, 0f);
			}
			if (alpha.visibility > 0f)
			{
				ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility * ui.GuiColor.a);
			}
			ui.GuiColor = Colors.alpha(ui.GuiColor, ui.GuiColor.a * 0.5f);
			ui.DrawTexture(new Rect(pos.x, pos.y + 25f, spawnMap.width, 25f), CWGUI.p.black, ScaleMode.StretchToFill, alphaBlend: true);
			ui.GuiColor = Colors.alpha(ui.GuiColor, ui.GuiColor.a * 2f);
			ui.Label(new Rect(pos.x, pos.y + 25f, spawnMap.width, 25f), mapHint, CWGUI.p.blackBackText);
			ui.DrawTexture(new Rect(pos.x - BackgrOffsetX, pos.y + 37f, RadarTexture.width, RadarTexture.height), RadarTexture);
			ui.DrawTexture(new Rect(pos.x, pos.y + 50f, spawnMap.height, spawnMap.height), spawnMap);
			engine.Draw(ui);
			ui.Label(new Rect(pos.x, pos.y + 50f + (float)spawnMap.height, spawnMap.width, 50f), radarDescription, CWGUI.p.standartWhiteKorataki);
			timeButton.Draw(ui);
			if (alpha.visibility > 0f)
			{
				ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility * ui.GuiColor.a);
			}
		}
	}

	public void Draw(CW.UI.UiDraw ui, float alpha)
	{
		lastColor = ui.GuiColor;
		ui.GuiColor = Colors.alpha(ui.GuiColor, alpha);
		Draw(ui);
		ui.GuiColor = Colors.alpha(ui.GuiColor, lastColor.a);
	}
}
