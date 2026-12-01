using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/Spectactor3D")]
internal class Spectactor3D : PoolableBehaviour
{
	private float changeCamDelay = 3f;

	[HideInInspector]
	public EntityNetPlayer watched;

	private Transform NPC_Neck;

	private Vector3 camEuler = new Vector3(315f, 0f, 0f);

	private Vector3 targetPoint = Vector3.zero;

	private float camRad = 2f;

	private float camRaycastRad = 5f;

	private float camMaxRad = 5f;

	private Vector3 position;

	private Vector3 euler;

	private bool refreshOnce;

	private float camBringCloserTime;

	public override void OnPoolSpawn()
	{
		position = transform.localPosition;
		euler = transform.localEulerAngles;
		base.OnPoolSpawn();
	}

	public override void OnPoolDespawn()
	{
		transform.localPosition = position;
		transform.localEulerAngles = euler;
		enabled = false;
		watched = null;
		NPC_Neck = null;
		camEuler = new Vector3(315f, 0f, 0f);
		targetPoint = Vector3.zero;
		camRad = 2f;
		camRaycastRad = 5f;
		camMaxRad = 5f;
		base.OnPoolDespawn();
	}

	[Obfuscation(Exclude = true)]
	public void OnEntityDead()
	{
		SpectactorGUI.I.camSpectator.next();
	}

	public void LookAt(EntityNetPlayer tr)
	{
		if (Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor)
		{
			CW.Port.Invokes.CancelInvoke(this);
			refreshOnce = true;
			enabled = true;
			watched = tr;
			NPC_Neck = Utility.FindHierarchy(watched.transform, "NPC_Neck");
			if (NPC_Neck != null)
			{
				targetPoint = NPC_Neck.position;
			}
		}
	}

	private void Update()
	{
		if (!Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor)
		{
			return;
		}
		if (watched.NeckPosition == Vector3.zero || watched.IsDeadOrSpectactor)
		{
			NPC_Neck = null;
		}
		if (camRad < camRaycastRad)
		{
			camMaxRad -= CW.Port.GameInput.GetAxis("Mouse ScrollWheel") * 100f * CW.Port.GameTime.deltaTime;
			if (camMaxRad < 0.5f)
			{
				camMaxRad = 0.5f;
			}
			if (camMaxRad > 10f)
			{
				camMaxRad = 10f;
			}
			if (camRad > camMaxRad)
			{
				camRad = camMaxRad;
			}
			if (camRad < camMaxRad)
			{
				camRad += CW.Port.GameTime.deltaTime * 10f;
			}
		}
		if (CW.Port.GameInput.GetMouseButton(1))
		{
			float num = CW.Port.GameInput.GetAxis("Mouse X");
			float num2 = CW.Port.GameInput.GetAxis("Mouse Y");
			if (Forms.noSpecLock)
			{
				num = 0f;
				num2 = 0f;
			}
			if (Main.UserInfo.settings.binds.invertMouse)
			{
				num2 *= -1f;
			}
			camEuler.y += Main.UserInfo.settings.binds.sens * num * 270f * CW.Port.GameTime.deltaTime;
			camEuler.x -= Main.UserInfo.settings.binds.sens * num2 * 270f * CW.Port.GameTime.deltaTime;
			if (camEuler.x < 180f)
			{
				camEuler.x = 180f;
			}
			if (camEuler.x > 360f)
			{
				camEuler.x = 360f;
			}
		}
	}

	private void LateUpdate()
	{
		if (!Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor)
		{
			return;
		}
		Quaternion quaternion = Quaternion.Euler(camEuler);
		Vector3 direction = quaternion * Vector3.up;
		Vector3 vector = quaternion * new Vector3(1f, 0f, 0f) * 0.25f;   // REWRITE 4.1b-2: Unity left (-x) is +x in Godot space
		Vector3 vector2 = quaternion * Vector3.forward * 0.25f;
		if (NPC_Neck != null)
		{
			targetPoint = NPC_Neck.position;
		}
		else if (refreshOnce)
		{
			CW.Port.Invokes.Invoke(this, "OnEntityDead", changeCamDelay);
			refreshOnce = false;
		}
		if (Physics.Raycast(new Ray(targetPoint, direction), out var hitInfo, 1000f, PhysicsUtility.level_layers) && Physics.Raycast(new Ray(targetPoint + vector, direction), 1000f, PhysicsUtility.level_layers) && Physics.Raycast(new Ray(targetPoint - vector, direction), 1000f, PhysicsUtility.level_layers) && Physics.Raycast(new Ray(targetPoint + vector2, direction), 1000f, PhysicsUtility.level_layers) && Physics.Raycast(new Ray(targetPoint - vector2, direction), 1000f, PhysicsUtility.level_layers))
		{
			camRaycastRad = (hitInfo.point - targetPoint).magnitude * 0.75f;
			if (camRaycastRad < camRad)
			{
				if (camBringCloserTime < 0f)
				{
					camBringCloserTime = CW.Port.GameTime.time + 0.3f;
				}
				else if (camBringCloserTime < CW.Port.GameTime.time)
				{
					camRad = camRaycastRad + 0.1f;
				}
			}
			else
			{
				camBringCloserTime = -1f;
			}
		}
		else
		{
			camBringCloserTime = -1f;
			camRaycastRad = 1000f;
		}
		transform.position = targetPoint + Quaternion.Euler(camEuler) * Vector3.up * camRad;
		transform.LookAt(targetPoint);
	}
}
