using System;
using CW.Port;
using CW.UI;

internal class ClientTacticalConquestGame : BaseClientGame
{
	private static ClientTacticalConquestGame _game;

	public TacticalPoint[] TacticalPoints;

	public override bool IsTeamGame => true;

	public override void OnConnected()
	{
		_game = this;
		base.OnConnected();
		InitTacticalPoint();
	}

	public override void OnDisconnect()
	{
		base.OnDisconnect();
		TacticalPoints = null;
	}

	public static void InitTP()
	{
		if (_game != null)
		{
			_game.InitTacticalPoint();
		}
	}

	private void InitTacticalPoint()
	{
		TacticalPoints = (TacticalPoint[])CW.Port.Object.FindSceneObjectsOfType(typeof(TacticalPoint));
		SortTP(TacticalPoints);
		TacticalPoint[] tacticalPoints = TacticalPoints;
		foreach (TacticalPoint tacticalPoint in tacticalPoints)
		{
			tacticalPoint.SetAsClientEntity();
		}
	}

	private void SortTP(TacticalPoint[] ob)
	{
		for (int i = 0; i < ob.Length; i++)
		{
			for (int j = 0; j < ob.Length; j++)
			{
				if (ob[i].NumberOfPoint < ob[j].NumberOfPoint)
				{
					TacticalPoint tacticalPoint = ob[i];
					ob[i] = ob[j];
					ob[j] = tacticalPoint;
				}
			}
		}
	}

	public void GetTCSound(string name, PoolItem poolItem)
	{
		if (poolItem != null)
		{
			AudioClip[] tacticalConquestSounds = SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds;
			foreach (AudioClip audioClip in tacticalConquestSounds)
			{
				if (audioClip.name.Contains(name))
				{
					Audio.PlayTyped(poolItem, SoundType.radio, audioClip, forcePlay: true, 0f, 1000000f);
					return;
				}
			}
		}
		CW.Port.Log.Warning("Missing sound: " + name);
	}

	public override void OnMatchEnd()
	{
		LocalPlayer.InPoint = -1;
		base.OnMatchEnd();
	}

	public override void Deserialize(eNetworkStream stream)
	{
		base.Deserialize(stream);
		int v = 0;
		stream.Serialize(ref v);
		state = (MatchState)v;
		float v2 = 0f;
		stream.Serialize(ref v2);
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + v2;
		stream.Serialize(ref bearWinCount);
		stream.Serialize(ref usecWinCount);
		short v3 = 0;
		stream.Serialize(ref v3);
		try
		{
			for (int i = 0; i < v3; i++)
			{
				if (TacticalPoints == null || i >= TacticalPoints.Length)
				{
					ZaglushkaTactiaclPoint(stream);
				}
				else
				{
					TacticalPoints[i].Deserialize(stream);
				}
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	protected void ZaglushkaTactiaclPoint(eNetworkStream stream)
	{
		short v = 0;
		short v2 = 0;
		int v3 = 0;
		float v4 = 0f;
		stream.Serialize(ref v);
		stream.Serialize(ref v2);
		stream.Serialize(ref v4);
		stream.Serialize(ref v3);
	}
}
