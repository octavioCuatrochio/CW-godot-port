using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

[Serializable]
internal class TutorContainer
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public enum HintPosition
	{
		doubleHint,
		emptyHint,
		bottomRight,
		bottomLeft,
		upperLeft,
		middleRight
	}

	private bool enabled = true;

	private Alpha alpha = new Alpha();

	public bool tutorialAborted;

	public bool tutorialComplete;

	public bool SelfClosing = true;

	public byte HintCounter;

	public Rectangle border = new Rectangle();

	public Arrow arrow = new Arrow();

	public Text content = new Text();

	public Animate animate;

	public Button button = new Button();

	public List<string> Hints = new List<string>();

	public List<Rect> BorderPosition = new List<Rect>();

	public List<HintPosition> Position = new List<HintPosition>();

	private eTimer timer = new eTimer();

	public void DrawAt(Rect borderRect, HintPosition position)
	{
		if (!enabled && !(alpha.visibility > 0f))
		{
			return;
		}
		if (animate == null)
		{
			animate = new Animate(arrow);
			animate.fadePeriod = 0.4f;
		}
		ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility);
		border.DrawAt(borderRect);
		if (timer.Disabled && SelfClosing && !tutorialAborted)
		{
			timer.Start();
		}
		if (tutorialAborted)
		{
			timer.Stop();
		}
		if ((borderRect.Contains(ui.MousePosition) && CW.Port.GameInput.GetMouseButtonDown(0)) || timer.Elapsed > 6f)
		{
			timer.Stop();
			Hide();
		}
		switch (position)
		{
		case HintPosition.middleRight:
			if (animate != null)
			{
				animate.DrawAt(borderRect.xMax - 10f, borderRect.y - borderRect.height / 2f);
			}
			content.DrawAt(borderRect.xMax + arrow.Rect.width + 2f, borderRect.y + borderRect.height + 3f);
			break;
		case HintPosition.bottomRight:
			CWGUI.RotateGUI(90f, new Vector2(borderRect.x + (float)(arrow.arrow.width / 2), borderRect.y + (float)(arrow.arrow.height / 2)));
			if (animate != null)
			{
				animate.DrawAt(borderRect.x + borderRect.height - 15f, borderRect.y - borderRect.width + 20f);
			}
			CWGUI.RotateGUI(0f, Vector2.zero);
			content.DrawAt(borderRect.xMax - arrow.Rect.width, borderRect.y + borderRect.height + 30f);
			break;
		case HintPosition.bottomLeft:
			CWGUI.RotateGUI(90f, new Vector2(borderRect.x + (float)(arrow.arrow.width / 2), borderRect.y + (float)(arrow.arrow.height / 2)));
			if (animate != null)
			{
				animate.DrawAt(borderRect.x + borderRect.height - 15f, borderRect.y - 10f);
			}
			CWGUI.RotateGUI(0f, Vector2.zero);
			content.DrawAt(borderRect.x, borderRect.y + borderRect.height + 30f);
			break;
		case HintPosition.upperLeft:
			CWGUI.RotateGUI(270f, new Vector2(borderRect.x + (float)(arrow.arrow.width / 2), borderRect.y + (float)(arrow.arrow.height / 2)));
			if (animate != null)
			{
				animate.DrawAt(borderRect.x + 30f, borderRect.y + 10f);
			}
			CWGUI.RotateGUI(0f, Vector2.zero);
			content.DrawAt(borderRect.x, borderRect.y - borderRect.height);
			break;
		case HintPosition.doubleHint:
			CWGUI.RotateGUI(90f, new Vector2(borderRect.x + (float)(arrow.arrow.width / 2), borderRect.y + (float)(arrow.arrow.height / 2)));
			if (animate != null)
			{
				animate.DrawAt(borderRect.x - 18f, borderRect.y + 220f);
			}
			CWGUI.RotateGUI(0f, Vector2.zero);
			CWGUI.RotateGUI(180f, new Vector2(borderRect.x + (float)(arrow.arrow.width / 2), borderRect.y + (float)(arrow.arrow.height / 2)));
			if (animate != null)
			{
				animate.DrawAt(borderRect.x + 20f, borderRect.y - 25f);
			}
			CWGUI.RotateGUI(0f, Vector2.zero);
			content.DrawAt(borderRect.x - 250f, borderRect.y + borderRect.height - 40f);
			break;
		}
		if (tutorialAborted)
		{
			button.DrawAt(borderRect.xMax + 250f, borderRect.yMax);
			if (alpha.Hiding)
			{
				MainGUI.Instance.tutorialComplete = true;
				tutorialAborted = false;
			}
		}
	}

	public void Show(string Hint)
	{
		enabled = true;
		if (!alpha.Showing)
		{
			alpha.Show(1f, 0f);
		}
		content.content.text = Hint;
	}

	public void Hide()
	{
		HintCounter++;
		enabled = false;
		if (!alpha.Hiding)
		{
			alpha.Hide(0.25f, 0f);
		}
	}

	public void OnStart()
	{
		button.action = () =>
		{
			Hide();
		};
	}

	public void InitHintList()
	{
		Hints.Add(Language.TutorNickname);
		Hints.Add(Language.TutorExpBar);
		Hints.Add(Language.TutorContracts);
		Hints.Add(Language.TutorBalance);
		Hints.Add(Language.TutorFullScreen);
		Hints.Add(Language.TutorBuyWeapon);
		Hints.Add(Language.TutorConfirmPayment);
		Hints.Add(Language.TutorEquipPrimary);
		Hints.Add(Language.TutorInstallWtask);
		Hints.Add(Language.TutorEquipSecondary);
		Hints.Add(Language.TutorSaveWeaponKit);
		Hints.Add(Language.TutorSelectedKit);
		Hints.Add(Language.TutorQuickMatchOpen);
		Hints.Add(Language.TutorQuickMatchGo);
		Hints.Add(Language.TutorHintFitstTime);
		BorderPosition.Add(new Rect(7f, 207f, 150f, 46f));
		BorderPosition.Add(new Rect(6f, 256f, 195f, 29f));
		BorderPosition.Add(new Rect(4f, 282f, 200f, 54f));
		BorderPosition.Add(new Rect(2f, 350f, 200f, 65f));
		BorderPosition.Add(new Rect(7f, 10f, 39f, 32f));
		BorderPosition.Add(new Rect(306f, 52f, 234f, 70f));
		BorderPosition.Add(new Rect(409f, 349f, 84f, 26f));
		BorderPosition.Add(new Rect(540f, 124f, 234f, 70f));
		BorderPosition.Add(new Rect(216f, 93f, 25f, 25f));
		BorderPosition.Add(new Rect(213f, 55f, 90f, 65f));
		BorderPosition.Add(new Rect(7f, 444f, 31f, 22f));
		BorderPosition.Add(new Rect(212f, 525f, 564f, 75f));
		BorderPosition.Add(new Rect(4f, 52f, 192f, 23f));
		BorderPosition.Add(new Rect(462f, 295f, 107f, 42f));
		BorderPosition.Add(new Rect(4f, 148f, MainGUI.Instance.mainMenuButtons[0].width, MainGUI.Instance.mainMenuButtons[0].height));
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.bottomLeft);
		Position.Add(HintPosition.bottomLeft);
		Position.Add(HintPosition.doubleHint);
		Position.Add(HintPosition.bottomLeft);
		Position.Add(HintPosition.bottomLeft);
		Position.Add(HintPosition.bottomLeft);
		Position.Add(HintPosition.upperLeft);
		Position.Add(HintPosition.middleRight);
		Position.Add(HintPosition.bottomRight);
		Position.Add(HintPosition.middleRight);
	}
}
