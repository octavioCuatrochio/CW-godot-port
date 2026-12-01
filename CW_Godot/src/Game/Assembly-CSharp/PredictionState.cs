using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class PredictionState : ReusableClass<PredictionState>
{
	public CWInput UInput = new CWInput();

	public bool client;

	public bool predicted;

	public bool server;

	public bool inMinThreshold;

	public EntityPacket clientState = new EntityPacket();

	public EntityPacket predictedState = new EntityPacket();

	public EntityPacket serverState = new EntityPacket();

	public void Clear()
	{
		UInput.Clear();
		client = false;
		predicted = false;
		server = false;
		inMinThreshold = false;
		clientState.Clear();
		predictedState.Clear();
		serverState.Clear();
	}

	public void Clone(PredictionState i)
	{
		UInput.Clone(i.UInput);
		client = i.client;
		predicted = i.predicted;
		server = i.server;
		inMinThreshold = i.inMinThreshold;
		clientState.Clone(i.clientState);
		predictedState.Clone(i.predictedState);
		serverState.Clone(i.serverState);
	}

	public void SetUInput(CWInput UInput)
	{
		this.UInput.Clone(UInput);
	}

	public void SetClient(PlayerInfo playerInfo, AmmoState ammoState, MoveState moveState)
	{
		client = true;
		clientState.playerInfo.Clone(playerInfo);
		clientState.ammoState.Clone(ammoState);
		clientState.moveState.Clone(moveState);
	}

	public void SetPredicted(PlayerInfo playerInfo, AmmoState ammoState, MoveState moveState)
	{
		predicted = true;
		predictedState.playerInfo.Clone(playerInfo);
		predictedState.ammoState.Clone(ammoState);
		predictedState.moveState.Clone(moveState);
	}

	public void SetServer(PlayerInfo playerInfo, AmmoState ammoState, MoveState moveState)
	{
		server = true;
		serverState.playerInfo.Clone(playerInfo);
		serverState.ammoState.Clone(ammoState);
		serverState.moveState.Clone(moveState);
	}

	public void ClearPredicted()
	{
		predicted = false;
		predictedState.Clear();
	}

}
