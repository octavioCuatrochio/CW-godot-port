//! `BotSettings` / `BotSkill` (BotSettings.cs)
use cw_dotnet::random::Random;

/// `BotSettings` (statics)
#[derive(Clone, Debug)]
pub struct BotSettings {
    pub quota: i32,
    pub fill_mode: bool,
    pub difficulty: i32,
    pub join_after_player: bool,
    pub chatter: bool,
    pub debug: bool,
    /// `--cw-bot-seed N` (Rust only: see the crate note)
    pub seed: Option<i32>,
    parsed: bool,
}

impl Default for BotSettings {
    fn default() -> Self { Self { quota: 0, fill_mode: true, difficulty: 1, join_after_player: true, chatter: true, debug: false, seed: None, parsed: false } }
}

/// `string.Equals(v, s, OrdinalIgnoreCase)`
fn eq_ic(a: &str, b: &str) -> bool { a.eq_ignore_ascii_case(b) }

impl BotSettings {
    /// `ParseCommandLine()` over `CmdLine.UserArgs` (pairs `--switch value`); returns the log line it prints
    pub fn parse_command_line(&mut self, args: &[String]) -> Option<String> {
        if self.parsed { return None; }
        self.parsed = true;
        for i in 0..args.len().saturating_sub(1) {
            let v = args[i + 1].as_str();
            match args[i].as_str() {
                // `int.TryParse(v, out Quota)`: a failed parse stores 0
                "--cw-bot-quota" => self.quota = v.trim().parse().unwrap_or(0),
                "--cw-bot-quota-mode" => self.fill_mode = !eq_ic(v, "normal"),
                "--cw-bot-difficulty" => self.difficulty = Self::parse_difficulty(v),
                "--cw-bot-join-after-player" => self.join_after_player = v != "0" && !eq_ic(v, "false"),
                "--cw-bot-chatter" => self.chatter = v != "0" && !eq_ic(v, "false"),
                "--cw-bot-debug" => self.debug = v == "1" || eq_ic(v, "true"),
                "--cw-bot-seed" => self.seed = v.trim().parse().ok(),
                _ => {}
            }
        }
        if self.quota > 0 {
            return Some(format!("[bots] quota {} ({}), difficulty {}, join after player {}", self.quota, if self.fill_mode { "fill" } else { "normal" },
                Self::difficulty_name(self.difficulty), if self.join_after_player { "True" } else { "False" }));
        }
        None
    }

    pub fn parse_difficulty(v: &str) -> i32 {
        match v.trim().to_lowercase().as_str() {
            "easy" => 0, "normal" => 1, "hard" => 2, "expert" => 3, "mixed" => -1,
            _ => v.parse::<i32>().map(|d| d.clamp(-1, 3)).unwrap_or(1),
        }
    }

    pub fn difficulty_name(d: i32) -> &'static str { match d { 0 => "easy", 1 => "normal", 2 => "hard", 3 => "expert", _ => "mixed" } }
}

/// `BotSkill`
#[derive(Clone, Debug, Default, PartialEq)]
pub struct BotSkill {
    pub level: i32,
    pub reaction_time: f32,
    pub spot_time: f32,
    pub perception_lag: f32,
    pub turn_speed: f32,
    pub aim_stiffness: f32,
    pub aim_error: f32,
    pub aim_error_floor: f32,
    pub headshot_bias: f32,
    pub fire_discipline: f32,
    pub recoil_control: f32,
    pub counter_strafe: f32,
    pub strafe_in_fight: f32,
    pub aggression: f32,
    pub teamwork: f32,
    pub hearing_range: f32,
    pub check_corners: f32,
}

impl BotSkill {
    /// `BotSkill.Make(level)` with its static `s_Rng`
    pub fn make(level: i32, rng: &mut Random) -> Self {
        let mut level = if level < 0 { Self::roll(rng) } else { level };
        level = level.clamp(0, 3);
        let mut s = BotSkill { level, ..Default::default() };
        // (reaction, spot, lag, turn, stiffness, error, floor, head, discipline, recoil, counter, strafe, aggression, teamwork, hearing, corners)
        let v: [f32; 16] = match level {
            0 => [0.55, 0.9, 0.20, 220.0, 30.0, 7.0, 1.6, 0.05, 0.1, 0.2, 0.2, 0.1, 0.35, 0.3, 0.8, 0.1],
            1 => [0.38, 0.6, 0.15, 330.0, 45.0, 4.5, 0.9, 0.2, 0.4, 0.5, 0.55, 0.35, 0.5, 0.6, 1.0, 0.4],
            2 => [0.27, 0.4, 0.11, 480.0, 65.0, 2.8, 0.5, 0.45, 0.7, 0.75, 0.85, 0.65, 0.6, 0.85, 1.1, 0.75],
            _ => [0.2, 0.28, 0.08, 650.0, 85.0, 1.8, 0.3, 0.65, 0.9, 0.9, 0.95, 0.8, 0.65, 1.0, 1.2, 0.95],
        };
        s.reaction_time = v[0]; s.spot_time = v[1]; s.perception_lag = v[2]; s.turn_speed = v[3]; s.aim_stiffness = v[4];
        s.aim_error = v[5]; s.aim_error_floor = v[6]; s.headshot_bias = v[7]; s.fire_discipline = v[8]; s.recoil_control = v[9];
        s.counter_strafe = v[10]; s.strafe_in_fight = v[11]; s.aggression = v[12]; s.teamwork = v[13]; s.hearing_range = v[14]; s.check_corners = v[15];
        // `j() => 0.85f + (float)s_Rng.NextDouble() * 0.3f` (personal +-15 %), in the C# statement order
        let j = |r: &mut Random| 0.85f32 + r.next_double() as f32 * 0.3f32;
        s.reaction_time *= j(rng); s.spot_time *= j(rng); s.perception_lag *= j(rng); s.turn_speed *= j(rng); s.aim_error *= j(rng);
        let a = s.aggression * j(rng);
        s.aggression = (a + (rng.next_double() as f32 - 0.5) * 0.3).clamp(0.05, 0.95);
        s
    }

    fn roll(rng: &mut Random) -> i32 {
        let r = rng.next_double();
        if r < 0.2 { 0 } else if r < 0.55 { 1 } else if r < 0.85 { 2 } else { 3 }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn settings_switches() {
        let mut s = BotSettings::default();
        let a: Vec<String> = ["--cw-bot-quota", "4", "--cw-bot-quota-mode", "Normal", "--cw-bot-difficulty", "hard", "--cw-bot-chatter", "false"].iter().map(|x| x.to_string()).collect();
        let line = s.parse_command_line(&a).unwrap();
        assert_eq!((s.quota, s.fill_mode, s.difficulty, s.chatter), (4, false, 2, false));
        assert_eq!(line, "[bots] quota 4 (normal), difficulty hard, join after player True");
        assert_eq!(BotSettings::parse_difficulty("9"), 3);
        assert_eq!(BotSettings::parse_difficulty("x"), 1);
    }
    #[test]
    fn skill_ranges() {
        let mut r = Random::new(1);
        for lvl in -1..4 {
            let s = BotSkill::make(lvl, &mut r);
            assert!((0..=3).contains(&s.level));
            assert!(s.aggression >= 0.05 && s.aggression <= 0.95);
        }
    }
}
