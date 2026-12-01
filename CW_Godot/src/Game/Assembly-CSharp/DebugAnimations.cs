using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/DebugAnimations")]
internal class DebugAnimations : MonoBehaviour, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private int oneFrame;

	private AnimationState stateRef;

	private AnimationState gunRef;

	private BaseAmmunitions Ammo;

	private BaseWeapon CurrentWeapon;

	private Animation handsAnimation;

	private Animation CurrentWeaponAnimation;

	private void FixedUpdate()
	{
		if (!Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor)
		{
			EventFactory.Call("ShowTeamChoose", 0.5f);
			SingletoneComponent<Main>.Instance.enabled = false;
			CW.Port.Display.lockCursor = false;
			if (Ammo == null)
			{
				Ammo = Peer.ClientGame.LocalPlayer.Ammo;
				handsAnimation = Peer.ClientGame.LocalPlayer.Animations.handsAnimation;
				handsAnimation.Stop();
				CurrentWeapon = GetComponent<BaseAmmunitions>().CurrentWeapon;
				CurrentWeaponAnimation = CurrentWeapon.GetComponentInChildren<Animation>();
				CurrentWeaponAnimation.Stop();
			}
			CurrentWeapon.Tick(CW.Port.GameTime.fixedDeltaTime);
			if (handsAnimation[CurrentWeapon.type.ToString() + "_reload"].normalizedTime == 0f)
			{
				handsAnimation.Stop();
				handsAnimation.Play(CurrentWeapon.type.ToString() + "_reload");
				CurrentWeapon.state.clips = 99;
				CurrentWeapon.state.bagSize = 100;
				CurrentWeapon.Cancel();
				CurrentWeapon.Reload();
			}
		}
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		UiState.depth = -100;
		if (Ammo == null || CurrentWeapon == null || CurrentWeaponAnimation == null || handsAnimation == null)
		{
			return;
		}
		string empty = string.Empty;
		empty = empty + "Object " + name + ":\n";
		foreach (AnimationState item in handsAnimation)
		{
			if (handsAnimation.IsPlaying(item.name))
			{
				stateRef = item;
			}
		}
		foreach (AnimationState item2 in CurrentWeaponAnimation)
		{
			if (CurrentWeaponAnimation.IsPlaying(item2.name))
			{
				gunRef = item2;
			}
		}
		empty = empty + GetTextDesc(stateRef) + "\n";
		ui.Box(new Rect(50f, 50f, 250f, 250f), string.Empty);
		ui.Layout.BeginArea(new Rect(50f, 50f, 250f, 250f));
		ui.Layout.BeginVertical();
		ui.Layout.Box(empty);
		ui.Layout.EndVertical();
		ui.Layout.EndArea();
		ui.Box(new Rect(50f, 320f, 250f, 85f), string.Empty);
		ui.Layout.BeginArea(new Rect(55f, 325f, 240f, 75f));
		ui.Layout.BeginVertical();
		ui.Layout.BeginHorizontal();
		ui.Layout.Label("Local Time");
		if (oneFrame != 0 && stateRef.enabled)
		{
			stateRef.enabled = false;
			gunRef.enabled = false;
			oneFrame = 0;
		}
		float time = stateRef.time;
		stateRef.time = ui.Layout.HorizontalSlider(stateRef.time, 0f, stateRef.length);
		gunRef.time = stateRef.time;
		if (time != stateRef.time)
		{
			stateRef.enabled = true;
			gunRef.enabled = true;
			oneFrame = 1;
		}
		ui.Layout.EndHorizontal();
		ui.Layout.BeginHorizontal();
		ui.Layout.Label("Time Scale");
		CW.Port.GameTime.timeScale = ui.Layout.HorizontalSlider(CW.Port.GameTime.timeScale, 0f, 1f);
		ui.Layout.EndHorizontal();
		ui.Layout.BeginHorizontal();
		if (ui.Layout.Button("Play/Stop"))
		{
			stateRef.enabled = !stateRef.enabled;
			gunRef.enabled = !stateRef.enabled;
		}
		ui.Layout.EndHorizontal();
		ui.Layout.EndVertical();
		ui.Layout.EndArea();
	}

	private string GetTextDesc(AnimationState st)
	{
		return $"{st.name}: {st.wrapMode} {st.time:0.00} / {st.length:0.00} {st.speed}";
	}
}
