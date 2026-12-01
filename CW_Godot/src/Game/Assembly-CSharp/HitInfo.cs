using System;

[Serializable]
internal class HitInfo : cwTime, ReusableClass<HitInfo>
{
	public HitInfoUnit proxy = new HitInfoUnit();

	public HitInfoUnit NPC_Pelvis = new HitInfoUnit();

	public HitInfoUnit NPC_L_Thigh = new HitInfoUnit();

	public HitInfoUnit NPC_L_Calf = new HitInfoUnit();

	public HitInfoUnit NPC_R_Thigh = new HitInfoUnit();

	public HitInfoUnit NPC_R_Calf = new HitInfoUnit();

	public HitInfoUnit NPC_Spine1 = new HitInfoUnit();

	public HitInfoUnit NPC_Head = new HitInfoUnit();

	public HitInfoUnit NPC_L_UpperArm = new HitInfoUnit();

	public HitInfoUnit NPC_L_Forearm = new HitInfoUnit();

	public HitInfoUnit NPC_R_UpperArm = new HitInfoUnit();

	public HitInfoUnit NPC_R_Forearm = new HitInfoUnit();

	private float time;

	public float Time
	{
		get
		{
			return time;
		}
		set
		{
			time = value;
		}
	}

	public void Clear()
	{
		proxy.Clear();
		NPC_Pelvis.Clear();
		NPC_L_Thigh.Clear();
		NPC_L_Calf.Clear();
		NPC_R_Thigh.Clear();
		NPC_R_Calf.Clear();
		NPC_Spine1.Clear();
		NPC_Head.Clear();
		NPC_L_UpperArm.Clear();
		NPC_L_Forearm.Clear();
		NPC_R_UpperArm.Clear();
		NPC_R_Forearm.Clear();
		time = 0f;
	}

	public void Clone(HitInfo i)
	{
		proxy.Clone(i.proxy);
		NPC_Pelvis.Clone(i.NPC_Pelvis);
		NPC_L_Thigh.Clone(i.NPC_L_Thigh);
		NPC_L_Calf.Clone(i.NPC_L_Calf);
		NPC_R_Thigh.Clone(i.NPC_R_Thigh);
		NPC_R_Calf.Clone(i.NPC_R_Calf);
		NPC_Spine1.Clone(i.NPC_Spine1);
		NPC_Head.Clone(i.NPC_Head);
		NPC_L_UpperArm.Clone(i.NPC_L_UpperArm);
		NPC_L_Forearm.Clone(i.NPC_L_Forearm);
		NPC_R_UpperArm.Clone(i.NPC_R_UpperArm);
		NPC_R_Forearm.Clone(i.NPC_R_Forearm);
		time = i.time;
	}
}
