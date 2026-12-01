using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/Game/BaseEntity")]
internal class BaseEntity : PoolableBehaviour, cwID, cwEntityType, cwNetworkSerializable
{
	public EntityState state = new EntityState();

	public static EntityState TempState = new EntityState();

	public ObscuredInt ID => state.ID;

	public EntityType EntityType => state.type;

	public override void OnPoolDespawn()
	{
		state = new EntityState();
		base.OnPoolDespawn();
	}

	public static void DummyDeserialize(eNetworkStream stream)
	{
		TempState.Deserialize(stream);
	}

	public virtual void Serialize(eNetworkStream stream)
	{
		state.Serialize(stream);
	}

	public virtual void Deserialize(eNetworkStream stream)
	{
		state.Deserialize(stream);
	}

	public virtual void CallLateUpdate()
	{
	}
}
