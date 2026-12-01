using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/TutorialGUI")]
internal class TutorialGUI : Form, CW.UI.INativeDraw
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D background;

	private List<TrainingTrigger> triggers = new List<TrainingTrigger>();

	private TrainingTrigger trigger;

	private Rect TextRect = new Rect(60f, (float)CW.Port.Display.height * 0.61f, 380f, 160f);

	public Texture2D TextTexture;

	public override int Width => background.width;

	public override int Height => background.height;

	[Obfuscation(Exclude = true)]
	private void ShowTutorialGUI(object[] obj)
	{
		Clear();
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideTutorialGUI(object obj)
	{
		Hide();
	}

	[Obfuscation(Exclude = true)]
	private void TrainingTrigger(object obj)
	{
		TrainingTrigger item = (TrainingTrigger)obj;
		if (triggers.Contains(item))
		{
			return;
		}
		if (Visible)
		{
			Hide();
			if (triggers.Count > 0)
			{
				for (int i = 0; i < triggers[triggers.Count - 1].events.Length; i++)
				{
					triggers[triggers.Count - 1].events[i].SetTaskEnd();
				}
			}
		}
		else
		{
			Show(0.5f, 0f);
			trigger = item;
			triggers.Add(item);
		}
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		isRendering = true;
		isGameHandler = true;
		base.MainInitialize();
	}

	public override void Clear()
	{
		base.Clear();
	}

	public override void Register()
	{
		EventFactory.Register("ShowTutorialGUI", this);
		EventFactory.Register("HideTutorialGUI", this);
		EventFactory.Register("TrainingTrigger", this);
	}

	public override void OnUpdate()
	{
	}

	public override void OnLateUpdate()
	{
	}

	public override void OnConnected()
	{
		Clear();
		base.OnConnected();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
	}

	private bool ShowTMessage(int n)
	{
		if (!trigger.events[n].TaskEnd())
		{
			DrawTextTexture(trigger.events[n].description);
			ui.TextField(TextRect, trigger.events[n].description, 18, "#FFFFFF", TextAnchor.UpperCenter);
			if (trigger.events[n].isTimered && !trigger.events[n].isTimerEnabled())
			{
				trigger.events[n].TimerOn();
			}
			if (trigger.events[n].isTimered && trigger.events[n].TimerElapsed() > 5f)
			{
				trigger.events[n].SetTaskEnd();
			}
			for (int i = 0; i < trigger.events[n].keys.Length; i++)
			{
				if (!trigger.events[n].TaskEnd() && Peer.ClientGame.LocalPlayer.PlayerInput.Current.GetKeyDown(trigger.events[n].keys[i]))
				{
					trigger.events[n].Click(i);
				}
			}
			return true;
		}
		return false;
	}

	private void DrawTextTexture(string text)
	{
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		if ((bool)TextTexture)
		{
			num = ui.CalcWidth(text, gui.fontDNC57, 18);
			num2 = num / ((float)TextTexture.width * 0.8f);
			num3 = ((float)TextTexture.width - TextRect.width) / 2f;
			if (num3 < 0f)
			{
				num3 *= -1f;
			}
			if (num2 < 1f)
			{
				num2 = 1f;
			}
			for (int i = 0; (float)i < num2; i++)
			{
				ui.Picture(new Vector2(TextRect.xMin - num3, TextRect.yMin + (float)(TextTexture.height * i)), TextTexture);
			}
		}
	}
}
