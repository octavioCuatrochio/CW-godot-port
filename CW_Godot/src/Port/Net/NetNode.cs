using GD = Godot;

namespace CW.Net
{
	/// REWRITE 3.6e: the network endpoint is a Godot node; messages travel as Godot RPCs (SceneMultiplayer over the ENet peer)
	/// instead of raw packets. One node at a fixed path (CWBoot/Net) on every peer: Unity routes RPCs by NetworkViewID, and
	/// the server relays to views it may not have itself, so the per-view routing stays in GameNet (Handle/NetView.Deliver).
	/// SceneMultiplayer polls the peer at the start of every process frame; the handlers only queue, GameNet.Poll delivers
	/// before Update (held while Network.isMessageQueueRunning is false), as Unity did.
	public partial class NetNode : GD.Node
	{
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		internal static NetNode I;
		public override void _EnterTree()
		{
			I = this;
			var mp = (GD.SceneMultiplayer)Multiplayer;
			mp.ServerRelay = false;   // clients talk only to the server, which relays (GameNet.Handle)
			mp.PeerConnected += id => { GameNet.Live.Add((int)id); GameNet.ConfigurePeer((int)id); GameNet.Enqueue('c', (int)id, null); };
			// ENet reports a disconnect before the packets of the same poll are dispatched: queue it after them
			mp.PeerDisconnected += id => { GameNet.Live.Remove((int)id); int s = GameNet.Session; GD.Callable.From(() => GameNet.Enqueue('d', (int)id, null, s)).CallDeferred(); };
			mp.ConnectionFailed += () => GameNet.Enqueue('f', 0, null);
		}
		/// reliable messages (welcome, kick, RPC, reliable state) on channel 0
		[GD.Rpc(GD.MultiplayerApi.RpcMode.AnyPeer, TransferMode = GD.MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 0)]
		void NetReliable(byte[] msg) => GameNet.Enqueue('m', Multiplayer.GetRemoteSenderId(), msg);
		/// Unreliable state sync on channel 1
		[GD.Rpc(GD.MultiplayerApi.RpcMode.AnyPeer, TransferMode = GD.MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
		void NetUnreliable(byte[] msg) => GameNet.Enqueue('m', Multiplayer.GetRemoteSenderId(), msg);

		internal void Send(int peer, byte[] msg, bool reliable) => RpcId(peer, reliable ? MethodName.NetReliable : MethodName.NetUnreliable, msg);
		/// HOTSPOTS S04: an already converted packet (one PackedByteArray for every receiving peer)
		internal void Send(int peer, GD.Variant msg, bool reliable) => RpcId(peer, reliable ? MethodName.NetReliable : MethodName.NetUnreliable, msg);
	}
}
