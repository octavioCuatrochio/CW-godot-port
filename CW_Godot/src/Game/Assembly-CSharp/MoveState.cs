using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class MoveState : cwNetworkSerializable, ReusableClass<MoveState>
{
	public Vector3 pos = Vector3.zero;

	public Vector3 euler = new Vector3(270f, 0f, 0f);

	public Vector3 velocity = Vector3.zero;

	public float jumpReducer = 1f;

	public float speedReducer = 1f;

	public float sprintDelay = 1f;

	public bool isSprint;

	public bool isWalk;

	public bool isSeat;

	public bool isGrounded;

	public bool isFly;

	public float sitTime = 0.1f;

	public Vector3 moveDir = Vector3.zero;

	public float hiPos = float.NaN;

	public JumpState jumpState = JumpState.None;

	public Vector3 wind = Vector3.zero;

	public void Serialize(eNetworkStream stream)
	{
		BoolToInt boolToInt = new BoolToInt(0);
		stream.SerializePos(ref pos);
		stream.Serialize(ref euler);
		stream.SerializePos(ref velocity);
		stream.Serialize(ref jumpReducer);
		boolToInt.Push(isSprint);
		boolToInt.Push(isSeat);
		boolToInt.Push(isWalk);
		boolToInt.Push(isGrounded);
		boolToInt.Push(isFly);
		stream.Serialize(ref boolToInt.Compressed);
		stream.Serialize(ref sitTime);
		stream.SerializePos(ref moveDir);
		stream.Serialize(ref hiPos);
		int v = (int)jumpState;
		stream.Serialize(ref v);
	}

	public void Deserialize(eNetworkStream stream)
	{
		BoolToInt boolToInt = new BoolToInt(5);
		stream.SerializePos(ref pos);
		stream.Serialize(ref euler);
		stream.SerializePos(ref velocity);
		stream.Serialize(ref jumpReducer);
		stream.Serialize(ref boolToInt.Compressed);
		isFly = boolToInt.Pop();
		isGrounded = boolToInt.Pop();
		isWalk = boolToInt.Pop();
		isSeat = boolToInt.Pop();
		isSprint = boolToInt.Pop();
		stream.Serialize(ref sitTime);
		stream.SerializePos(ref moveDir);
		stream.Serialize(ref hiPos);
		int v = 0;
		stream.Serialize(ref v);
		jumpState = (JumpState)v;
	}

	public void Clear()
	{
		pos = Vector3.zero;
		euler = new Vector3(270f, 0f, 0f);
		velocity = Vector3.zero;
		jumpReducer = 1f;
		speedReducer = 1f;
		sprintDelay = 1f;
		isSprint = false;
		isWalk = false;
		isSeat = false;
		isGrounded = false;
		isFly = false;
		sitTime = 0.1f;
		moveDir = Vector3.zero;
		hiPos = float.NaN;
		jumpState = JumpState.None;
		wind = Vector3.zero;
	}

	public void Clone(MoveState i)
	{
		pos = i.pos;
		euler = i.euler;
		velocity = i.velocity;
		jumpReducer = i.jumpReducer;
		speedReducer = i.speedReducer;
		sprintDelay = i.sprintDelay;
		isSprint = i.isSprint;
		isWalk = i.isWalk;
		isSeat = i.isSeat;
		isGrounded = i.isGrounded;
		isFly = i.isFly;
		sitTime = i.sitTime;
		moveDir = i.moveDir;
		hiPos = i.hiPos;
		jumpState = i.jumpState;
		wind = i.wind;
	}
}
