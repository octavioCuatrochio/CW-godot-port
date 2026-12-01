using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class SpectatePlayer : SpectateState
{
	private Alpha watchedAlpha = new Alpha();

	private CamSpectator controller;

	private Spectactor3D spec;

	private GameObject camera;

	private EntityNetPlayer nextPlayer;

	private int startIndex;

	public SpectatePlayer(CamSpectator controller)
	{
		this.controller = controller;
	}

	public override void next()
	{
		base.next();
		watchedAlpha.Hide(0f, 0f);
		if (startIndex >= Peer.ClientGame.AlivePlayers.Count - 1)
		{
			startIndex = 0;
		}
		for (int i = startIndex; i < Peer.ClientGame.AlivePlayers.Count; i++)
		{
			if (nextPlayer == null)
			{
				nextPlayer = Peer.ClientGame.AlivePlayers[i];
			}
			else if (nextPlayer != Peer.ClientGame.AlivePlayers[i])
			{
				nextPlayer = Peer.ClientGame.AlivePlayers[i];
				break;
			}
		}
		if (Main.IsDeathMatch && !CVars.g_allowDMSpectate && Main.UserInfo.Permission < EPermission.Admin)
		{
			nextPlayer = null;
		}
		if (nextPlayer == null || Peer.ClientGame.AlivePlayers.Count == 0)
		{
			controller.SetState(controller.spectatePlans);
		}
		else if (spec != null)
		{
			spec.LookAt(nextPlayer);
		}
		startIndex++;
	}

	public override void Enable()
	{
		base.Enable();
		watchedAlpha.Hide(0f, 0f);
		if (spec == null)
		{
			camera = PlayerMainCameraManager.GetCamera();
			spec = camera.GetComponent<Spectactor3D>();
			spec.transform.parent = Main.Trash;
			spec.enabled = true;
		}
		CameraListener.ChangeTo(camera);
		next();
	}

	public override void Disable()
	{
		base.Disable();
		if (spec != null)
		{
			spec.enabled = false;
			if (spec.transform.parent == Main.Trash)
			{
				PlayerMainCameraManager.OffCamera();
			}
			spec = null;
			nextPlayer = null;
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (watchedAlpha.visibility < 0.1f && !watchedAlpha.Showing)
		{
			watchedAlpha.Show(0.5f, 0f);
		}
		if (nextPlayer != null)
		{
			BannerGUI.I.SpectateForBanner(nextPlayer, watchedAlpha);
		}
	}
}
