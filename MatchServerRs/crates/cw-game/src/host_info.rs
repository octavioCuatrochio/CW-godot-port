//! `HostInfo` (HostInfo.cs) and its JSON (`Convertible.ToJSON` = `Write` into a `Dictionary` then `JsonWriter.Serialize`).
use crate::cvars;
use crate::json::{serialize, J};
use indexmap::IndexMap;

#[derive(Clone, Debug)]
pub struct HostInfo {
    pub name: String,
    pub ranked: bool,
    pub hardcore: bool,
    pub hidden: bool,
    pub force_nat: bool,
    pub password: bool,
    pub skip_in_quick_game: bool,
    pub test_vip: bool,
    pub player_count: i32,
    pub spectator_count: i32,
    pub load_player_count: i32,
    max_players: i32,
    pub min_level: i32,
    pub max_level: i32,
    pub map_index: i32,
    pub game_mode: i32,
    pub debug: String,
    pub ip: String,
    pub port: i32,
    pub external_ip: String,
    /// `CVars.realm` (`Utility.IntPlatform()` writes it as `platform`)
    pub realm: String,
}

impl Default for HostInfo {
    /// the field initializers (HostInfo.cs:10-70; `HostData.port = 27015`, `ip = ""`)
    fn default() -> Self {
        Self { name: "New Game".into(), ranked: true, hardcore: false, hidden: false, force_nat: false, password: false, skip_in_quick_game: false,
               test_vip: false, player_count: 0, spectator_count: 0, load_player_count: 0, max_players: 30, min_level: 0, max_level: 70, map_index: 0,
               game_mode: crate::globals::MODE_DONT_KNOW, debug: String::new(), ip: String::new(), port: 27015, external_ip: String::new(),
               realm: cvars::REALM_DEFAULT.into() }
    }
}

/// `Utility.IntPlatform()` (Utility.cs:538)
pub fn int_platform(realm: &str) -> i32 {
    match realm { "standalone" => 0, "vk" => 1, "kg" | "ag" | "mc" | "fb" => 2, "ok" => 3, "mailru" => 4, "omega" => -1, _ => -2 }
}

/// `Main.ParseCommandLineArgs`'s realm switches (Main.cs:306-372): `commandLineIn.Contains(...)` substrings, first match wins
pub fn realm_from_command_line(cmd: &str) -> &'static str {
    let c = |s: &str| cmd.contains(s);
    if c("--standalone") { "standalone" } else if c("--mailru") { "mailru" } else if c("--omega") || c("--alfa2") { "local" }
    else if c("--ok") { "ok" } else if c("--kg") { "kg" } else if c("--ag") { "ag" } else if c("--mc") { "mc" } else if c("--yg") { "yg" }
    else if c("--fb") { "fb" } else if c("--local") || c("--admin") { "local" } else if c("--fr") { "fr" } else if c("--vk") { "vk" }
    else { cvars::REALM_DEFAULT }
}

impl HostInfo {
    pub fn max_players(&self) -> i32 { self.max_players }
    /// `HostInfo.MaxPlayers` setter: clamped to 30
    pub fn set_max_players(&mut self, v: i32) { self.max_players = v.min(cvars::HOST_MAX_PLAYERS_CAP); }
    /// `HostInfo.MyLevelRange`
    pub fn my_level_range(&self, level: i32, is_hardcore: bool) -> bool {
        if level < self.min_level && !is_hardcore { return false; }
        level <= self.max_level
    }
    /// `HostInfo.Convert(dict, isWrite: true)` order, then `JsonWriter.Serialize`. `raknet` is `GameNet.Raknet` (never here).
    /// `HostInfo.ToJSON` (JSONExtensions.cs:16)
    pub fn to_json(&self) -> String {
        let mut d: IndexMap<&str, J> = IndexMap::new();
        d.insert("name", J::Str(self.name.clone()));
        d.insert("playerCount", J::Int(self.player_count as i64));
        d.insert("spectatorCount", J::Int(self.spectator_count as i64));
        d.insert("loadPlayerCount", J::Int(self.load_player_count as i64));
        d.insert("maxPlayers", J::Int(self.max_players as i64));
        d.insert("minLevel", J::Int(self.min_level as i64));
        d.insert("maxLevel", J::Int(self.max_level as i64));
        d.insert("mapIndex", J::Int(self.map_index as i64));
        d.insert("gameMode", J::Int(self.game_mode as i64)); // JSON.ReadWriteEnum writes (int)
        d.insert("ranked", J::Bool(self.ranked));
        d.insert("hardcore", J::Bool(self.hardcore));
        d.insert("skip", J::Bool(self.skip_in_quick_game));
        d.insert("testVip", J::Bool(self.test_vip));
        d.insert("hidden", J::Bool(self.hidden));
        d.insert("forceNAT", J::Bool(self.force_nat));
        d.insert("password", J::Bool(self.password));
        d.insert("debug", J::Str(self.debug.clone()));
        d.insert("ip", J::Str(self.ip.clone()));
        d.insert("port", J::Int(self.port as i64));
        d.insert("proto", J::Str(cvars::PROTOCOL.into())); // `if (!GameNet.Raknet)`
        d.insert("platform", J::Int(int_platform(&self.realm) as i64));
        serialize(&d)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn json_shape() {
        let mut h = HostInfo::default();
        h.name = "CW <1>".into(); h.game_mode = 1; h.port = 27015; h.realm = "standalone".into();
        assert_eq!(h.to_json(), "{\"name\":\"CW \\u003C1>\",\"playerCount\":0,\"spectatorCount\":0,\"loadPlayerCount\":0,\"maxPlayers\":30,\"minLevel\":0,\"maxLevel\":70,\"mapIndex\":0,\"gameMode\":1,\"ranked\":true,\"hardcore\":false,\"skip\":false,\"testVip\":false,\"hidden\":false,\"forceNAT\":false,\"password\":false,\"debug\":\"\",\"ip\":\"\",\"port\":27015,\"proto\":\"cw-enet/1\",\"platform\":0}");
        h.set_max_players(99);
        assert_eq!(h.max_players(), 30);
        assert!(h.to_json().contains("\"proto\":\"cw-enet/1\""));
    }
    #[test]
    fn realms() { assert_eq!(realm_from_command_line("--map=x --standalone"), "standalone"); assert_eq!(realm_from_command_line("--map=x"), "release"); assert_eq!(int_platform("release"), -2); }
}
