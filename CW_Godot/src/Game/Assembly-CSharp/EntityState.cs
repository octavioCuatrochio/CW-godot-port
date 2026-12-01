using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class EntityState : cwTime, cwNetworkSerializable, ReusableClass<EntityState>
{
	public int ID = IDUtil.NoID;

	public EntityType type = EntityType.none;

	public Vector3 pos = Vector3.zero;

	public Vector3 euler = Vector3.zero;

	public bool marker;

	public bool isBear;

	public PlacementState placementState;

	public float plaecementProgress;

	public int playerID = IDUtil.NoID;

	public int sonarTime;

	public PlacementType PointType = PlacementType.end;

	public int usecCount;

	public int bearCount;

	public int playersNeeded;

	public TacticalPointState tacticalPointState = TacticalPointState.neutral;

	public int TacticalPointNum;

	public float captureProgress;

	public float secondsForNextPointAdd;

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

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref ID);
		int v = (int)type;
		stream.Serialize(ref v);
		if (type == EntityType.placement)
		{
			stream.SerializePos(ref pos);
			stream.Serialize(ref euler);
			stream.Serialize(ref marker);
			stream.Serialize(ref isBear);
			stream.Serialize(ref playerID);
			char v2 = (char)placementState;
			stream.Serialize(ref v2);
			stream.Serialize(ref plaecementProgress);
			stream.Serialize(ref sonarTime);
			stream.Serialize(ref PointType);
		}
		if (type == EntityType.tactical_point)
		{
			int v3 = (int)tacticalPointState;
			stream.Serialize(ref TacticalPointNum);
			stream.Serialize(ref captureProgress);
			stream.Serialize(ref v3);
			stream.Serialize(ref usecCount);
			stream.Serialize(ref bearCount);
			stream.Serialize(ref playersNeeded);
		}
		if (type == EntityType.grenade || type == EntityType.mortar || type == EntityType.sonar || type == EntityType.beacon)
		{
			stream.SerializePos(ref pos);
			stream.Serialize(ref euler);
			stream.Serialize(ref marker);
			stream.Serialize(ref isBear);
			stream.Serialize(ref playerID);
			stream.Serialize(ref sonarTime);
		}
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref ID);
		int v = 0;
		stream.Serialize(ref v);
		type = (EntityType)v;
		if (type == EntityType.placement)
		{
			stream.SerializePos(ref pos);
			stream.Serialize(ref euler);
			stream.Serialize(ref marker);
			stream.Serialize(ref isBear);
			stream.Serialize(ref playerID);
			char v2 = '\0';
			stream.Serialize(ref v2);
			placementState = (PlacementState)v2;
			stream.Serialize(ref plaecementProgress);
			stream.Serialize(ref sonarTime);
			stream.Serialize(ref PointType);
		}
		if (type == EntityType.tactical_point)
		{
			int v3 = 0;
			stream.Serialize(ref TacticalPointNum);
			stream.Serialize(ref captureProgress);
			stream.Serialize(ref v3);
			tacticalPointState = (TacticalPointState)v3;
			stream.Serialize(ref usecCount);
			stream.Serialize(ref bearCount);
			stream.Serialize(ref playersNeeded);
		}
		if (type == EntityType.grenade || type == EntityType.mortar || type == EntityType.sonar || type == EntityType.beacon)
		{
			stream.SerializePos(ref pos);
			stream.Serialize(ref euler);
			stream.Serialize(ref marker);
			stream.Serialize(ref isBear);
			stream.Serialize(ref playerID);
			stream.Serialize(ref sonarTime);
		}
	}

	public void Clear()
	{
		ID = IDUtil.NoID;
		type = EntityType.none;
		pos = Vector3.zero;
		euler = Vector3.zero;
		marker = false;
		isBear = false;
		placementState = PlacementState.none;
		plaecementProgress = 0f;
		playerID = IDUtil.NoID;
		sonarTime = 0;
		PointType = PlacementType.end;
		tacticalPointState = TacticalPointState.neutral;
		captureProgress = 0f;
		time = 0f;
		usecCount = 0;
		bearCount = 0;
	}

	public void Clone(EntityState i)
	{
		ID = i.ID;
		type = i.type;
		pos = i.pos;
		euler = i.euler;
		marker = i.marker;
		isBear = i.isBear;
		placementState = i.placementState;
		plaecementProgress = i.plaecementProgress;
		playerID = i.playerID;
		sonarTime = i.sonarTime;
		PointType = i.PointType;
		time = i.time;
	}
}
