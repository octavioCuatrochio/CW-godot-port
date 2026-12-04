using CW.Port;
using CW.UI;
using System;

namespace CW.Port
{
	/// The game clock (phase 5.7): Unity Time semantics, advanced by UnityRuntime each frame and fixed step.
	public static class GameTime
	{
		public static float time { get; internal set; }
		/// Unity: the fixed step inside FixedUpdate, else the frame's delta. (Until 2026-12-04 the port returned the frame delta
		/// inside FixedUpdate too: 0.05 s at 20 fps, which made CharacterController.velocity / isMoving 2.5x too small.)
		public static float deltaTime { get => inFixedTimeStep ? fixedDeltaTime : s_DeltaTime; internal set => s_DeltaTime = value; }
		static float s_DeltaTime = 0.02f;
		public static float unscaledDeltaTime { get; internal set; }
		public static float unscaledTime { get; internal set; }
		public static float fixedUnscaledTime { get; internal set; }
		public static float fixedUnscaledDeltaTime => fixedDeltaTime;
		public static float realtimeSinceStartup => TicksUsec() / 1e6f;   // since engine start, like Unity (REWRITE 3.9)
		// perf: Godot's ticks are CLOCK_MONOTONIC minus the engine start, as is Stopwatch on Linux: the offset is taken once,
		// then the clock is read without an engine call (the menus read it thousands of times a frame)
		static readonly long s_TickBase = CalibrateTicks();
		static long CalibrateTicks() { ulong g = Godot.Time.GetTicksUsec(); long sw = System.Diagnostics.Stopwatch.GetTimestamp(); return sw - (long)(g * (System.Diagnostics.Stopwatch.Frequency / 1e6)); }
		internal static ulong TicksUsec() => CW.Dev.Oracle.Clock ? (ulong)(CW.Dev.Oracle.VirtualSeconds * 1e6) : (ulong)((System.Diagnostics.Stopwatch.GetTimestamp() - s_TickBase) * (1e6 / System.Diagnostics.Stopwatch.Frequency));
		public static float timeSinceLevelLoad => time - s_LevelLoad;
		public static float fixedTime { get; internal set; }
		public static float fixedDeltaTime { get; set; } = CW.Dev.Oracle.Clock ? 1f / 55f : 0.02f;   // Unity default TimeManager (--cw-oracle-clock: CVars.g_tickrate 55 from frame 0, as MatchServerRs)
		public static float maximumDeltaTime { get; set; } = 0.3333333f;
		public static float smoothDeltaTime => deltaTime;
		public static float timeScale { get; set; } = 1f;
		public static int frameCount { get; internal set; }
		public static int renderedFrameCount => frameCount;
		static int s_CaptureFramerate;
		/// Unity: captureFramerate also paces rendering at that rate; 0 = no cap.
		public static int captureFramerate { get => s_CaptureFramerate; set { s_CaptureFramerate = value; Godot.Engine.MaxFps = value > 0 ? value : 0; } }
		internal static bool inFixedTimeStep;
		static float s_LevelLoad;
		internal static void LevelLoaded() => s_LevelLoad = time;
		internal static void Advance(float realDelta)
		{
			unscaledDeltaTime = realDelta;
			// Time.captureFramerate: the player runs at that frame rate and deltaTime is exactly 1/captureFramerate
			unscaledTime += realDelta;
			float d = (captureFramerate > 0 ? 1f / captureFramerate : Math.Min(realDelta, maximumDeltaTime)) * timeScale;
			deltaTime = d; time += d; frameCount++;
		}
	}
}
