//! `Language` strings the server sends to clients (`Language.cs` -> `BaseLanguage.cs` = Russian, `ENGLang.cs` = English).
//! The server runs with whatever `Language.CurrentLanguage` it has: the static `sL` starts as `new BaseLanguage()` (Russian,
//! Language.cs:16) and `Main` sets it from `Prefs "Language"` (default 0 = `ELanguage.RU`) or, for non-standalone realms,
//! `--ENG` on the command line (Main.cs:255, 379). So the default here is Russian and `--ENG` in the game switches picks English.
//! A client compares `QuitFromClient(reason)`'s text with *its own* `Language.UserQuited`, so the language only matters for
//! the text the clients display and for that comparison (`ServerNetPlayer.PlayerDisconnected`).
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum Lang { #[default] Ru, En }

macro_rules! strings { ($($id:ident => ($ru:expr, $en:expr)),* $(,)?) => {
    #[derive(Clone, Copy, Debug, PartialEq, Eq)]
    #[allow(clippy::enum_variant_names)]
    pub enum Str { $($id),* }
    impl Lang {
        pub fn s(self, k: Str) -> &'static str {
            match (self, k) { $( (Lang::Ru, Str::$id) => $ru, (Lang::En, Str::$id) => $en, )* }
        }
    }
}}
strings! {
    WrongPassword => ("Неверный пароль.", "Invalid password"),
    YouAreAlreadyAtServer => ("Вы уже находитесь на сервере.", "You're already on this server. Try to connect a bit later"),
    ServerRestarting => ("Внимание! Игровая сессия окончена. Сервер будет перезапущен для обеспечения стабильности.", "Attention! Game session is finished. Server will reboot to ensure stability."),
    ServerRestarted => ("Сервер перезагружается, попробуйте подключиться к другому серверу.", "Gameserver is restarting. Please, try another."),
    ClientNotMatchTheServerVersion => ("Устаревшая версия клиента. Перезагрузите игру", "Client version mismatch, please reload (refresh) the page with a game"),
    ServerFullPlayers => ("Сервер заполнен, максимальное количество пользователей достигнуто.", "Gameserver is full. Maximum amount of players is reached"),
    ServerFullSpec => ("Сервер заполнен, максимальное количество наблюдателей достигнуто.", "Gameserver is full. Maximum amount of spectators is reached"),
    ServerFullSlot => ("Сервер заполнен, максимальное количество слотов для игроков достигнуто.", "Gameserver is full. Maximum amount of gameslots is reached"),
    ServerSlotAvaliable => ("Слоты для игроков доступны.", "Gameslots are available"),
    TeamKillKick => ("Кик за убийства своих.", "Kicked for teamkilling"),
    UserQuited => ("Пользователь вышел из игры.", "Player is left the game"),
    ServerDisconnect => ("Сервер разорвал соединение.", "Connection refused"),
    ServerLoadOnFail0 => ("Сервер разорвал соединение. Вы забанены и не можете подключаться к играм.", "Gameserver closed a connection. You're banned and forbidden to join any game."),
    ServerLoadOnFail2 => ("Сервер разорвал соединение. Режим игры TargetDesignation не доступен в гостевой учетной записи.", "Gameserver closed a connection. TargetDesignation gamemode is not available for guest access."),
    ServerLoadOnFail4 => ("Сервер разорвал соединение. Ваш уровень не соответствует требованиям сервера.", "Gameserver closed a connection. Your level doesn't fit for level restrictions"),
    LevelFailure => ("Ваш уровень не соответствует требованиям данной игры", "Your level is not suitable for this game"),
    PlayerConnected => ("подключился", "connected"),
    PlayerDisconnected => ("отключился", "disconnected"),
    ChToAll => ("всем", "to all"),
    Dead => ("мертв", "is dead"),
    StatsOneDone => ("Один готов", "Enemy down"),
    StatsMinusOne => ("Минус один", "Minus one"),
    StatsThisOneDone => ("Этот сделан", "Tango down"),
    PlayerGainedAchivment => ("получил достижение", "got achievement"),
    IdleKick => ("Кик за неактивность (>90 секунд). Полученный опыт не сохранен.", "Kicked for inactivity (>90 secs). Your progress is not saved."),
    PingKickBody1 => ("Ваш пинг больше чем ", "Your ping higher than "),
    PingKickBody2 => (" выберите другой сервер", " select another server"),
    ErrorNetworkProtocol => ("Ошибка сетевого протокола.", "Network protocol error"),
    FloodKick => ("Кик за флуд.", "Kicked for flood"),
    VotedFor => ("проголосовал за", "voted for"),
    PlayerPlacedMarker => ("установил маяк", "placed beacon"),
    PlayerDifuseMarker => ("обезвредил маяк", "defused beacon"),
    AutoTeamBalance => ("Внимание! В следующем раунде будет проведена автобалансировка команд", "Attention! Team autobalance will be applied in the next round"),
    PlayerAutoBallanced => ("Вы были перекинуты в другую команду для балансировки", "Your team was changed for game ballancing"),
    Point => ("ТОЧКА", "POINT"),
    VIPInYourTeam => ("В вашей команде VIP. Защищайте его любой ценой", "There is a VIP in yout team. Protect him at all costs!"),
    VIPInEnemyTeam => ("Во вражеской команде VIP. Убейте его!", "Enemy team has a VIP. Kill him!"),
    PointBearCaptured => ("ТОЧКА ЗАХВАЧЕНА BEAR", "CAPTURED BY BEAR"),
    PointUsecCaptured => ("ТОЧКА ЗАХВАЧЕНА USEC", "CAPTURED BY USEC"),
    PointName0 => ("none", "None"),
    PointName1 => ("БАЗА", "BASE"),
    PointName2 => ("МАЯК", "LIGHTHOUSE"),
    PointName3 => ("СТАНЦИЯ", "STATION"),
    PointName4 => ("ТОННЕЛЬ", "TUNNEL"),
    ServerDisconnetKeepAliveError => ("Сервер разорвал соединение. Потеряна связь с сервером.", "Connection refused. Server connection lost."),
}
