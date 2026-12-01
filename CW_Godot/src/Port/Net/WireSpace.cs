namespace CW.Port
{
	/// The RakNet wire is the original game's world: Unity space, x as in the map files. The port's own world is x-mirrored
	/// (UnitySpace.Point negates x when a scene loads), so a real server's positions land in empty space on the port side
	/// (live `lighthouse`: the server spawns the player at x=+171.6 on terrain that the port has at x=-171.6, the capsule
	/// falls through and the server snaps it back twice a second). Every position, velocity and direction the game sends or
	/// reads over RakNet goes through Pos(): MoveState (pos, velocity, moveDir), EntityState (pos) and the position/force
	/// arguments of the RPCs (UnityNet.WireVector). An x reflection is its own inverse, so one function serves both
	/// directions. ENet and the in-process virtual players stay in the port's space.
	///
	/// NOT converted, on purpose: Euler angles and the strafe key bits. BaseMoveController.Move already builds the mirror image
	/// (its REWRITE 4.1b-2 compensation); measured with the port's own formula, the same yaw gives forward (-sin, 0, cos) and
	/// right (-cos, 0, -sin), the exact x-mirror of Unity's (sin, 0, cos) and (cos, 0, -sin). Reversing yaw or swapping
	/// left/right (the first attempt) made the client walk the wrong way in x.
	internal static class WireSpace
	{
		/// only the RakNet transport speaks the original world
		internal static bool On => CW.Net.GameNet.Raknet;

		/// positions, velocities, directions
		internal static Vector3 Pos(Vector3 v) => new Vector3(-v.x, v.y, v.z);
	}
}
