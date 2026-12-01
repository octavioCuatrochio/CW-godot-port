using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Prediction
{
	private class Qeue<T> where T : class, ReusableClass<T>, new()
	{
		private int _firstindex;

		private int _size;

		private int _lenght;

		public T[] Data;

		public int Lenght => _lenght;

		public T this[int index] => Data[(_firstindex + index) % _size];

		public Qeue(int size)
		{
			_size = size;
			Data = new T[size];
			for (int i = 0; i < Data.Length; i++)
			{
				Data[i] = new T();
			}
		}

		private void FirstInc()
		{
			_firstindex++;
			if (_firstindex >= _size)
			{
				_firstindex = 0;
			}
		}

		public bool RemoveFromFirstTo(int position)
		{
			if (position < 0)
			{
				return false;
			}
			if (position > _lenght)
			{
				return false;
			}
			_firstindex += position;
			_firstindex %= _size;
			_lenght -= position;
			return true;
		}

		public bool RemoveFromLastTo(int position)
		{
			if (position < 0)
			{
				return false;
			}
			if (position > _lenght)
			{
				return false;
			}
			_lenght = position;
			return true;
		}

		public void Add(T val)
		{
			Data[(_firstindex + _lenght) % _size].Clone(val);
			if (_lenght == _size)
			{
				FirstInc();
			}
			_lenght++;
			if (_lenght > _size)
			{
				_lenght = _size;
			}
		}

		public void Clear()
		{
			_firstindex = 0;
			_lenght = 0;
		}
	}

	private const float teleportationMinDist = 1.2f;

	/// The original ran on the same physics engine as the server, so 1 mm was worth correcting. The port simulates with Godot and the live
	/// servers with PhysX, which agree only to a few millimetres at rest; below this the client keeps its own state instead of nudging the view
	/// at every server packet. Walls, falls and real mismatches are far above it.
	private const float MinCorrection = 0.03f;

	private Qeue<PredictionState> qstates = new Qeue<PredictionState>(CVars.g_tickrate);

	public PredictionState currentState;

	private PredictionState clientCurrentState;

	public bool NeedFullUpdate;

	public bool NeedMoveDrop;

	private Vector3 _delta;

	private float _inerpolating;

	private bool _predicting;

	public bool Instantly;

	public Vector3 Target;

	private float ConnectionProblemTimer;

	private int PacketsCount;

	private int LostCount;

	public PredictionState StateOf(int number)
	{
		for (int i = 0; i < qstates.Lenght; i++)
		{
			if (qstates[i].clientState.playerInfo.number == number)
			{
				return qstates[i];
			}
		}
		return null;
	}

	public int IndexOf(int number)
	{
		for (int i = 0; i < qstates.Lenght; i++)
		{
			if (qstates[i].clientState.playerInfo.number == number)
			{
				return i;
			}
		}
		return IDUtil.NoID;
	}

	public int IndexOf(PredictionState state)
	{
		for (int i = 0; i < qstates.Lenght; i++)
		{
			if (qstates[i].clientState.playerInfo.number == state.clientState.playerInfo.number)
			{
				return i;
			}
		}
		return IDUtil.NoID;
	}

	public void Clear()
	{
		qstates.Clear();
		currentState = null;
		NeedFullUpdate = false;
		NeedMoveDrop = false;
	}

	public void AddClient(PredictionState client)
	{
		if (!_predicting)
		{
			if (currentState == null || currentState.inMinThreshold)
			{
				client.inMinThreshold = true;
				client.SetPredicted(client.clientState.playerInfo, client.clientState.ammoState, client.clientState.moveState);
			}
			clientCurrentState = client;
			qstates.Add(client);
			if (currentState == null || currentState.inMinThreshold)
			{
				currentState = StateOf(client.clientState.playerInfo.number);
			}
		}
	}

	public void AddServer(EntityPacket serverState)
	{
		if (_predicting || serverState.playerInfo.number == IDUtil.NoID)
		{
			return;
		}
		int num = IndexOf(serverState.playerInfo.number);
		if (num != IDUtil.NoID)
		{
			PredictionState predictionState = qstates[num];
			if (num > 1)
			{
				qstates.RemoveFromFirstTo(num - 1);
			}
			if (predictionState.server)
			{
				return;
			}
			predictionState.SetServer(serverState.playerInfo, serverState.ammoState, serverState.moveState);
			Vector3 vector = predictionState.clientState.moveState.pos - serverState.moveState.pos;
			float magnitude = vector.magnitude;
			if (CW.CWBoot.DebugMode && magnitude > s_DivThreshold)
			{
				LogDivergence(predictionState.clientState.moveState, serverState.moveState, magnitude);
			}
			if (CW.CWBoot.DebugMode)
			{
				LogCorrection(vector, magnitude, qstates.Lenght, serverState.moveState.pos, predictionState.clientState.moveState.pos);
			}
			if (magnitude > MinCorrection)
			{
				Instantly = magnitude > 1.2f;
				if (Instantly)
				{
					Target = serverState.moveState.pos;
				}
				_delta = -vector;
				_inerpolating = 0f;
				_predicting = true;
				for (int i = 0; i < qstates.Lenght; i++)
				{
					qstates[i].ClearPredicted();
					qstates[i].inMinThreshold = false;
				}
				currentState = predictionState;
				currentState.SetPredicted(serverState.playerInfo, serverState.ammoState, serverState.moveState);
			}
			predictionState.clientState.ammoState.OnChange(predictionState.serverState.ammoState);
		}
		else
		{
			if (!(ConnectionProblemTimer < CW.Port.GameTime.time))
			{
				return;
			}
			ConnectionProblemTimer = CW.Port.GameTime.time + 5f;
			Vector3 vector2 = clientCurrentState.clientState.moveState.pos - serverState.moveState.pos;
			float magnitude2 = vector2.magnitude;
			if (magnitude2 > 6f)
			{
				Instantly = magnitude2 > 6f;
				if (Instantly)
				{
					Target = serverState.moveState.pos;
				}
				_delta = -vector2;
				_inerpolating = 0f;
				_predicting = true;
			}
		}
	}

	// --cw-debug diagnostics: how far the server's state is from what this client predicted for the same command
	// (client - server). Summarised once a second so a per-packet log does not itself cause stalls.
	private static float _logAt;
	private static int _logPackets, _logCorrections, _logSnaps;
	private static float _logMaxMag;
	private static Vector3 _logSum, _logWorst;

	private static float _divAt;
	// port debug: CW_PRED_DIV=<metres> lowers the divergence log threshold (default 0.15)
	private static readonly float s_DivThreshold = float.TryParse(System.Environment.GetEnvironmentVariable("CW_PRED_DIV"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float dv) ? dv : 0.15f;

	// what the two sides' movement state looked like when they disagreed by more than 15 cm (at most twice a second)
	private static void LogDivergence(MoveState c, MoveState s, float magnitude)
	{
		if (CW.Port.GameTime.realtimeSinceStartup < _divAt)
		{
			return;
		}
		_divAt = CW.Port.GameTime.realtimeSinceStartup + (s_DivThreshold < 0.15f ? 0f : 0.5f);
		CW.Port.Log.Info($"[pred-diverge] {magnitude:F2}: cli pos=({c.pos.x:F4},{c.pos.y:F4},{c.pos.z:F4}) vel=({c.velocity.x:F2},{c.velocity.y:F2},{c.velocity.z:F2}) dir=({c.moveDir.x:F4},{c.moveDir.y:F4},{c.moveDir.z:F4}) eul={c.euler.y:F4} sprint={c.isSprint} walk={c.isWalk} seat={c.isSeat} ground={c.isGrounded} jump={c.jumpState} spdRed={c.speedReducer:F4} jmpRed={c.jumpReducer:F2} | srv pos=({s.pos.x:F4},{s.pos.y:F4},{s.pos.z:F4}) vel=({s.velocity.x:F2},{s.velocity.y:F2},{s.velocity.z:F2}) dir=({s.moveDir.x:F4},{s.moveDir.y:F4},{s.moveDir.z:F4}) eul={s.euler.y:F4} sprint={s.isSprint} walk={s.isWalk} seat={s.isSeat} ground={s.isGrounded} jump={s.jumpState} spdRed={s.speedReducer:F4} jmpRed={s.jumpReducer:F2}");
		if (magnitude > 0.15f) CW.Port.Px.PxController.DumpGeometry("pred-diverge");   // port debug: what the PhysX controllers were touching
	}

	private static Vector3 _logSrv, _logCli;

	private static void LogCorrection(Vector3 delta, float magnitude, int queued, Vector3 server, Vector3 client)
	{
		_logSrv = server;
		_logCli = client;
		_logPackets++;
		if (magnitude > 0.001f)
		{
			_logCorrections++;
			_logSum += delta;
			if (magnitude > 1.2f)
			{
				_logSnaps++;
			}
			if (magnitude > _logMaxMag)
			{
				_logMaxMag = magnitude;
				_logWorst = delta;
			}
		}
		if (CW.Port.GameTime.realtimeSinceStartup < _logAt)
		{
			return;
		}
		_logAt = CW.Port.GameTime.realtimeSinceStartup + 1f;
		float n = Math.Max(1, _logCorrections);
		CW.Port.Log.Info($"[pred] 1s: packets={_logPackets} corrections={_logCorrections} snaps(>1.2)={_logSnaps} max={_logMaxMag:F3} srv=({_logSrv.x:F2},{_logSrv.y:F2},{_logSrv.z:F2}) cli=({_logCli.x:F2},{_logCli.y:F2},{_logCli.z:F2}) worst(c-s)=({_logWorst.x:F3},{_logWorst.y:F3},{_logWorst.z:F3}) meanDelta(c-s)=({_logSum.x / n:F4},{_logSum.y / n:F4},{_logSum.z / n:F4}) queued={queued}");
		_logPackets = 0;
		_logCorrections = 0;
		_logSnaps = 0;
		_logMaxMag = 0f;
		_logSum = Vector3.zero;
		_logWorst = Vector3.zero;
	}

	public Vector3 AddPredictedDelta()
	{
		if (currentState == null || !currentState.predicted)
		{
			return Vector3.zero;
		}
		return Vector3.zero;
	}

	public Vector3 SmoothDir(MoveState current)
	{
		if (!_predicting)
		{
			return Vector3.zero;
		}
		if (Instantly)
		{
			Instantly = false;
			_predicting = false;
			qstates.Clear();
			return Vector3.zero;
		}
		_inerpolating += CW.Port.GameTime.deltaTime * 12f;
		if (_inerpolating >= 1f)
		{
			_predicting = false;
			qstates.Clear();
			return Vector3.zero;
		}
		return _delta * 12f;
	}

}
