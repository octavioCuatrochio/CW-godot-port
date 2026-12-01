using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/HitBody")]
public class HitBody : PoolableBehaviour
{
	private ClassArray<HitInfo> infos = new ClassArray<HitInfo>(CVars.g_tickrate);

	public Transform proxy;

	public CapsuleCollider NPC_Pelvis;

	public CapsuleCollider NPC_L_Thigh;

	public CapsuleCollider NPC_L_Calf;

	public CapsuleCollider NPC_R_Thigh;

	public CapsuleCollider NPC_R_Calf;

	public CapsuleCollider NPC_Spine1;

	public CapsuleCollider NPC_Head;

	public CapsuleCollider NPC_L_UpperArm;

	public CapsuleCollider NPC_L_Forearm;

	public CapsuleCollider NPC_R_UpperArm;

	public CapsuleCollider NPC_R_Forearm;

	public override void OnPoolDespawn()
	{
		infos.Clear();
		base.OnPoolDespawn();
	}

	public void Add(float time)
	{
		eCache.HitInfo.Clear();
		eCache.HitInfo.Time = time;
		GetHitInfoUnit(ref eCache.HitInfo.proxy, proxy);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_Pelvis, NPC_Pelvis.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_L_Thigh, NPC_L_Thigh.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_L_Calf, NPC_L_Calf.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_R_Thigh, NPC_R_Thigh.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_R_Calf, NPC_R_Calf.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_Spine1, NPC_Spine1.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_L_UpperArm, NPC_L_UpperArm.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_L_Forearm, NPC_L_Forearm.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_R_UpperArm, NPC_R_UpperArm.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_R_Forearm, NPC_R_Forearm.transform);
		GetHitInfoUnit(ref eCache.HitInfo.NPC_Head, NPC_Head.transform);
		infos.Add(eCache.HitInfo);
	}

	public void RaycastAll(Ray ray, float time, List<eRaycastHit> hits)
	{
		if (infos.Length != 0)
		{
			HitInfo father = null;
			HitInfo child = null;
			float k = 0f;
			ArrayUtility.Interpolate(infos, out child, out father, time, out k);
			Vector3 point = Vector3.Lerp(child.proxy.pos, father.proxy.pos, k);
			if (!(Utility.DistancePointLine(point, ray.origin, ray.origin + ray.direction * 1000f) > 1f))
			{
				SetHitInfoUnit(father.NPC_Pelvis, child.NPC_Pelvis, k, NPC_Pelvis, ray, ref hits);
				SetHitInfoUnit(father.NPC_L_Thigh, child.NPC_L_Thigh, k, NPC_L_Thigh, ray, ref hits);
				SetHitInfoUnit(father.NPC_L_Calf, child.NPC_L_Calf, k, NPC_L_Calf, ray, ref hits);
				SetHitInfoUnit(father.NPC_R_Thigh, child.NPC_R_Thigh, k, NPC_R_Thigh, ray, ref hits);
				SetHitInfoUnit(father.NPC_R_Calf, child.NPC_R_Calf, k, NPC_R_Calf, ray, ref hits);
				SetHitInfoUnit(father.NPC_Spine1, child.NPC_Spine1, k, NPC_Spine1, ray, ref hits);
				SetHitInfoUnit(father.NPC_L_UpperArm, child.NPC_L_UpperArm, k, NPC_L_UpperArm, ray, ref hits);
				SetHitInfoUnit(father.NPC_L_Forearm, child.NPC_L_Forearm, k, NPC_L_Forearm, ray, ref hits);
				SetHitInfoUnit(father.NPC_R_UpperArm, child.NPC_R_UpperArm, k, NPC_R_UpperArm, ray, ref hits);
				SetHitInfoUnit(father.NPC_R_Forearm, child.NPC_R_Forearm, k, NPC_R_Forearm, ray, ref hits);
				SetHitInfoUnit(father.NPC_Head, child.NPC_Head, k, NPC_Head, ray, ref hits);
			}
		}
	}

	private void GetHitInfoUnit(ref HitInfoUnit unit, Transform capsule)
	{
		unit.pos = capsule.position;
		unit.euler = capsule.rotation.eulerAngles;
	}

	private void SetHitInfoUnit(HitInfoUnit father, HitInfoUnit child, float k, CapsuleCollider capsule, Ray ray, ref List<eRaycastHit> hits)
	{
		Vector3 position = Vector3.Lerp(child.pos, father.pos, k);
		Quaternion rotation = Quaternion.Lerp(Quaternion.Euler(child.euler), Quaternion.Euler(father.euler), k);
		if (CVars.g_hitsShowTime != 0f)
		{
			Utility.DrawCapsule(capsule, position, rotation, Color.red, CVars.g_hitsShowTime);
		}
		eRaycastHit[] array = PhysicsUtility.CapsuleCastAll(ray, capsule, position, rotation);
		if (array.Length == 2)
		{
			array[0].transform = capsule.transform;
			array[1].transform = capsule.transform;
			array[0].MaterialName = "blood";
			array[1].MaterialName = "blood";
			if ((array[0].point - ray.origin).magnitude > (array[1].point - ray.origin).magnitude)
			{
				hits.Add(array[1]);
			}
			else
			{
				hits.Add(array[0]);
			}
		}
		else if (array.Length == 1)
		{
			array[0].transform = capsule.transform;
			array[0].MaterialName = "blood";
			hits.Add(array[0]);
		}
	}
}
