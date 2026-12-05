using System;
using G = Godot;

namespace CW.Bots
{
	/// Server-side bot settings. Set from the command line (the match server's `match.env` BOTS_* values become these
	/// switches in `MatchServerRs/run.sh`) or at run time from the server console (CVars bot_*).
	///   --cw-bot-quota N            bots to keep in the match (0 = no bots)
	///   --cw-bot-quota-mode M       fill   = humans + bots = N (a bot leaves when a human joins; the default)
	///                               normal = always N bots (still leaves room for humans when the server is full)
	///   --cw-bot-difficulty D       0 easy, 1 normal, 2 hard, 3 expert, -1 mixed (each bot rolls 0..3 around the average)
	///   --cw-bot-join-after-player B 1 = bots only play while at least one human is in (default), 0 = bots play alone
	///   --cw-bot-chatter B          1 = bots use the team radio (default)
	///   --cw-bot-debug B            1 = log bot decisions
	internal static class BotSettings
	{
		public static int Quota;
		public static bool FillMode = true;
		public static int Difficulty = 1;
		public static bool JoinAfterPlayer = true;
		public static bool Chatter = true;
		public static bool Debug;

		static bool s_Parsed;
		internal static void ParseCommandLine()
		{
			if (s_Parsed) return;
			s_Parsed = true;
			string[] a = CW.Port.CmdLine.UserArgs;
			for (int i = 0; i + 1 < a.Length; i++)
			{
				string v = a[i + 1];
				switch (a[i])
				{
					case "--cw-bot-quota": int.TryParse(v, out Quota); break;
					case "--cw-bot-quota-mode": FillMode = !v.Equals("normal", StringComparison.OrdinalIgnoreCase); break;
					case "--cw-bot-difficulty": Difficulty = ParseDifficulty(v); break;
					case "--cw-bot-join-after-player": JoinAfterPlayer = v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase); break;
					case "--cw-bot-chatter": Chatter = v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase); break;
					case "--cw-bot-debug": Debug = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
					// reproducible bots (MatchServerRs's oracle replays): BotManager's generator from N, BotSkill's from N + 1
					case "--cw-bot-seed": if (int.TryParse(v, out int seed)) { BotManager.Reseed(seed); BotSkill.Reseed(seed + 1); } break;
				}
			}
			if (Quota > 0)
				CW.Port.Log.Info($"[bots] quota {Quota} ({(FillMode ? "fill" : "normal")}), difficulty {DifficultyName(Difficulty)}, join after player {JoinAfterPlayer}");
		}

		/// offline play (ServerGUI's "Play locally"): always `bots` bots in the match the player hosts, while they are in it
		internal static void SetLocal(int bots, int difficulty)
		{
			ParseCommandLine();
			Quota = Math.Max(0, bots);
			Difficulty = Math.Clamp(difficulty, -1, 3);
			FillMode = false;
			JoinAfterPlayer = true;
			CW.Port.Log.Info($"[bots] local match: {Quota} bots, difficulty {DifficultyName(Difficulty)}");
		}

		internal static int ParseDifficulty(string v)
		{
			switch (v.Trim().ToLowerInvariant())
			{
				case "easy": return 0;
				case "normal": return 1;
				case "hard": return 2;
				case "expert": return 3;
				case "mixed": return -1;
			}
			return int.TryParse(v, out int d) ? Math.Clamp(d, -1, 3) : 1;
		}

		internal static string DifficultyName(int d) => d switch { 0 => "easy", 1 => "normal", 2 => "hard", 3 => "expert", _ => "mixed" };
	}

	/// Per-bot skill. Every number is what a human of that level does, not a cheat knob: bots never see through walls and
	/// never know where an enemy is without seeing, hearing, being shot by, or being told about him.
	internal sealed class BotSkill
	{
		public int Level;                 // 0..3
		public float ReactionTime;        // s from first clear sight to the first deliberate action
		public float SpotTime;            // s of continuous sight needed to notice a still enemy at 30 m in the centre of view
		public float PerceptionLag;       // s the aim tracks behind the target (eye-hand latency)
		public float TurnSpeed;           // deg/s top flick speed
		public float AimStiffness;        // spring constant of the aim (higher = snappier settle)
		public float AimError;            // deg of error on first acquisition, decays while tracking
		public float AimErrorFloor;       // deg of error left after a long track
		public float HeadshotBias;        // 0..1 how often the bot aims for the head
		public float FireDiscipline;      // 0..1 how much it waits for the spread to recover before the next shot
		public float RecoilControl;       // 0..1 fraction of the weapon kick pulled back down
		public float CounterStrafe;       // 0..1 stops before shooting at range
		public float StrafeInFight;       // 0..1 dodges between bursts
		public float Aggression;          // 0..1 pushes and chases vs holds angles
		public float Teamwork;            // 0..1 trades, calls out, spreads lanes
		public float HearingRange;        // multiplier of how far shots/footsteps are heard
		public float CheckCorners;        // 0..1 pre-aims angles while moving

		static Random s_Rng = new Random();
		internal static void Reseed(int seed) => s_Rng = new Random(seed);

		public static BotSkill Make(int level)
		{
			if (level < 0) level = Roll();
			level = Math.Clamp(level, 0, 3);
			float j() => 0.85f + (float)s_Rng.NextDouble() * 0.3f;   // personal +-15 %
			var s = new BotSkill { Level = level };
			switch (level)
			{
				case 0:
					s.ReactionTime = 0.55f; s.SpotTime = 0.9f; s.PerceptionLag = 0.20f; s.TurnSpeed = 220f; s.AimStiffness = 30f;
					s.AimError = 7f; s.AimErrorFloor = 1.6f; s.HeadshotBias = 0.05f; s.FireDiscipline = 0.1f; s.RecoilControl = 0.2f;
					s.CounterStrafe = 0.2f; s.StrafeInFight = 0.1f; s.Aggression = 0.35f; s.Teamwork = 0.3f; s.HearingRange = 0.8f; s.CheckCorners = 0.1f;
					break;
				case 1:
					s.ReactionTime = 0.38f; s.SpotTime = 0.6f; s.PerceptionLag = 0.15f; s.TurnSpeed = 330f; s.AimStiffness = 45f;
					s.AimError = 4.5f; s.AimErrorFloor = 0.9f; s.HeadshotBias = 0.2f; s.FireDiscipline = 0.4f; s.RecoilControl = 0.5f;
					s.CounterStrafe = 0.55f; s.StrafeInFight = 0.35f; s.Aggression = 0.5f; s.Teamwork = 0.6f; s.HearingRange = 1f; s.CheckCorners = 0.4f;
					break;
				case 2:
					s.ReactionTime = 0.27f; s.SpotTime = 0.4f; s.PerceptionLag = 0.11f; s.TurnSpeed = 480f; s.AimStiffness = 65f;
					s.AimError = 2.8f; s.AimErrorFloor = 0.5f; s.HeadshotBias = 0.45f; s.FireDiscipline = 0.7f; s.RecoilControl = 0.75f;
					s.CounterStrafe = 0.85f; s.StrafeInFight = 0.65f; s.Aggression = 0.6f; s.Teamwork = 0.85f; s.HearingRange = 1.1f; s.CheckCorners = 0.75f;
					break;
				default:
					s.ReactionTime = 0.2f; s.SpotTime = 0.28f; s.PerceptionLag = 0.08f; s.TurnSpeed = 650f; s.AimStiffness = 85f;
					s.AimError = 1.8f; s.AimErrorFloor = 0.3f; s.HeadshotBias = 0.65f; s.FireDiscipline = 0.9f; s.RecoilControl = 0.9f;
					s.CounterStrafe = 0.95f; s.StrafeInFight = 0.8f; s.Aggression = 0.65f; s.Teamwork = 1f; s.HearingRange = 1.2f; s.CheckCorners = 0.95f;
					break;
			}
			s.ReactionTime *= j(); s.SpotTime *= j(); s.PerceptionLag *= j(); s.TurnSpeed *= j(); s.AimError *= j();
			s.Aggression = Math.Clamp(s.Aggression * j() + ((float)s_Rng.NextDouble() - 0.5f) * 0.3f, 0.05f, 0.95f);   // personalities differ most here
			return s;
		}

		static int Roll()
		{
			// mixed: centred on the configured average (normal if none), spread one step either way
			double r = s_Rng.NextDouble();
			return r < 0.2 ? 0 : r < 0.55 ? 1 : r < 0.85 ? 2 : 3;
		}
	}
}
