using System.Reflection;
using CW.Port;
using CW.UI;

internal class BaseLanguage
{
	public string[] GameModeDescription = new string[4] { "Deathmatch (DM) - режим игры Все Против Всех. Побеждает набравший максимальное количество очков опыта.", "TargetDesignation (TDS) - режим игры Засветка Цели. Одна команда должна уничтожить цель, установив маяк. Другая должна не дать его установить.", "TeamElimination (TE) - режим игры Командное Уничтожение. Противостояние одной команды против другой с участием VIP бойцов.", "TacticalConquest (TC) - режим игры Завоевание. Удержание тактических точек." };

	public string[] CarrClassName = new string[6] { "РАЗВЕДЧИК", "ШТУРМОВИК", "РАЗРУШИТЕЛЬ", "СНАЙПЕР", "ОРУЖЕЙНИК", "КАРЬЕРИСТ" };

	public string[] QuickGameDescrCutted = new string[2] { "Выберите предпочитаемый режим и(или) карту, либо оставьте все как", "есть и подключитесь к случайной игре." };

	public string[] MHGtabs = new string[4] { "МЕНЮ", "ОРУЖИЕ", "УМЕНИЯ", "БОЙ" };

	public string[] MHGDescr = new string[86]
	{
		"Блок кнопок главного меню", "Карьера это главное в жизни каждого бойца ЧВК", "Звание, псевдоним игрока", "Текущий показатель опыта", "Прокачивайтесь и получайте новые звания", "Проценты выполнения контрактов", "Получайте награды за выполнение ежедневных заданий", "Текущий баланс игрока", "SP - это очки умений", "Кнопка сохранения комплекта",
		"Не забывайте на нее жать после выбора оружия!", "Кнопка-сигнализатор умений", "Когда она мигает значит у вас есть доступные очки умений. По клику открывает окно умений в карьере", "Прогресс оружейных заданий (W-TASK) выбранного оружейного сета", "Выбранный комплект снаряжения", "В бою вы не сможете свободно менять оружие. Выбирайте и сохраняйте необходимые комплекты снаряжения заранее", "Кнопка режима “Задания”", "Нажмите для просмотра текущих оружейных заданий и их прогресса выполнения", "“Социальное” оружие", "Приглашайте друзей, чтобы получить особое оружие",
		"Время до истечения аренды", "Выбранное основное оружие", "Премиумное оружие, покупаемое за валюту GP", "Кнопки переключения оружейных наборов (сетов)", "Заблокированное оружие (необходиы кредиты для покупки)", "Выбранное вторичное оружие (пистолет)", "Кнопка перехода в полноэкранный режим", "Также, чтобы перейти в полноэкранный режим, вы можете нажать клавишу F12", "Кнопка вкл/выкл обвеса", "После того, как оружейное заданий выполнено, вы можете активировать модифицированную версию оружия",
		"Характеристики оружия", "Цветными полосками показаны влияния обвесов (зеленые) и умений (синие) на базовые характеристики. Красной полоской обозначается отрицательное влияние от обвесов (ухудшение точности, урона и т.п.)", "Характеристика боевой дальности оружия", "По вертикальной оси - единицы урона, по горизонтальной - расстояние. График характеризует падение урона от расстояния", "Прогресс оружейного задания", "Характеристики обвеса", "Всплывающее окно W-TASK’a", "Полоса прогресса выполнения", "Кнопка досрочного выполнения W-TASK’а", "Оружие в режиме отображения заданий W-TASK’ов",
		"Кнопка ремонта", "Кнопка трехмерного просмотра оружия", "Техническое состояние оружия в единицах прочности", "Полоса технического состояния оружия", "Информация о ходе матча", "Зона текстовых оповещений", "Здесь показывается чат, информация о первенстве в матче, значимых событиях у игроков и т.п.", "Отображении позиции врага", "Необходимо умение “Гарантированное определение”", "Зона различных влияний на игрока",
		"Здесь показываюстя значки эффектов-бафферов - регенерация, урон от огня ,временная неуязвимость и т.п.", "Здоровье", "Броня", "Отображение позиции брошенной гранаты", "Необходимо умение “Сигнализатор опасности”", "Зона отображения информации о том, кто вас убил, или кого вы убили", "Название оружия в руках", "Количество патронов в магазине", "Индикатор режима огня/поломки", "Количество патронов в запасе",
		"Кол-во доступных гранат", "Необходимо умение “Осколочная граната EFD”", "Зона отображения доступных средств поддержки", "Для выбора средства нажмите клавишу “3”", "Зона отображения информации о прогрессе выполнения W-TASK, достижений и контрактов", "Сводка по убийствам", "Показываются никнеймы, оружие из которого убили и тип убийства", "Событие", "Убийства, хедшоты, лонгшоты, серии убийств, награды", "Кол-во полученного опыта",
		"Сектор обстрела", "Необходим навык “Внимательность”", "Тактическая миникарта", "Кнопки-переключатели веток умений различных классов", "Умение, доступное для разблокировки", "Разблокированное умение", "Умение, недоступное для покупки", "Премиумное умение", "Детальная информация о выбранном умении", "Прогресс прокачки персонажа",
		"Выделенный синей полосой класс определяет специализацию вашего бойца ( в данном случае Разведчик)", "Кнопка сброса умений", "Возвращает потраченные очки умений SP", "Кнопка пополнения баланса", "Доступные очки умений", "Зарабатывайте очки умений, получая новые звания, выполняя контракты"
	};

	public string[] PointName = new string[5] { "none", "БАЗА", "МАЯК", "СТАНЦИЯ", "ТОННЕЛЬ" };

	public string[] ClassName = new string[6] { "РАЗВЕДЧИК", "ШТУРМОВИК", "РАЗРУШИТЕЛЬ", "СНАЙПЕР", "ОРУЖЕЙНИК", "КАРЬЕРИСТ" };

	public string[,] GameModeDescrCutted = new string[4, 2]
	{
		{ "Deathmatch (DM) - режим игры Все Против Всех. Побеждает набравший", "максимальное количество очков опыта." },
		{ "TargetDesignation (TDS) - режим игры Засветка Цели. Одна команда должна", "уничтожить цель, установив маяк. Другая должна не дать его установить." },
		{ "TeamElimination (TE) - режим игры Командное Уничтожение. Противостояние", "одной команды против другой с участием VIP бойцов." },
		{ "TacticalConquest (TC) - режим игры Завоевание.", "Захват и удержание тактических точек" }
	};

	public string[] HallOfFameHeader = new string[12]
	{
		"ЛУЧШИЙ ПО ОЧКАМ", "ЛУЧШИЙ ПО ПОБЕДАМ", "ЛУЧШИЙ ПО ДОСТИЖЕНИЯМ", "ЛУЧШИЙ ПО ХЕДШОТАМ", "ЛУЧШИЙ ПО K/D", "ЛУЧШИЙ ПО ТОЧНОСТИ", "САМЫЙ ПРОКАЧЕННЫЙ", "ЛУЧШИЙ ПОКУПАТЕЛЬ", "ЛУЧШИЙ ПО ВРЕМЕНИ В ИГРЕ", "ЛУЧШИЙ ПО КОНТРАКТАМ",
		"ЛУЧШИЙ ПО PRO-KILL'АМ", "ЛУЧШИЙ ПОМОЩНИК"
	};

	public string CWMainLoading = "Загрузка";

	public string CWMainGlobalInfoLoading = "Загружаются глобальные данные";

	public string CWMainGlobalInfoLoadingFinished = "Глобальные данные успешно загрузились";

	public string CWMainLoginDesc = "Соединяемся с социальной сетью";

	public string CWMainLoginFinishedDesc = "Соединение прошло успешно";

	public string CWMainInitUserDesc = "Соединяемся с базой данных";

	public string CWMainInitUserFinishedDesc = "Соединение прошло успешно";

	public string CWMainLoad = "Загружаем профиль";

	public string CWMainLoadDesc = "Загружаем данные профиля из базы";

	public string CWMainLoadFinishedDesc = "Загрузка прошла успешно";

	public string CWMainLoadError = "Ошибка";

	public string CWMainLoadErrorDesc = "Загрузка профиля не удалось";

	public string CWMainSave = "Сохраняем профиль";

	public string CWMainSaveDesc = "Сохраняем данные профиля в базу";

	public string CWMainSaveFinishedDesc = "Сохранение прошло успешно";

	public string CWMainSaveError = "Ошибка";

	public string CWMainSaveErrorDesc = "Сохранение профиля не удалось";

	public string CWMainWeaponUnlock = "Покупка";

	public string CWMainWeaponUnlockDesc = "Идет доставка снаряжения";

	public string CWMainWeaponUnlockFinishedDesc = "Снаряжение доставлено";

	public string CWMainWeaponUnlockError = "Ошибка";

	public string CWMainWeaponUnlockErrorDesc = "Отказ в доставке";

	public string CWMainSkillUnlock = "Покупка";

	public string CWMainSkillUnlockDesc = "Идет доставка учебных материалов";

	public string CWMainSkillUnlockFinishedDesc = "Учебные материалы доставлены";

	public string CWMainSkillUnlockError = "Ошибка";

	public string CWMainSkillUnlockErrorDesc = "Отказ в доставке";

	public string CWMainLoadRating = "Загружаем рейтинг";

	public string CWMainLoadRatingDesc = "Идет загрузка топ 300";

	public string CWMainLoadRatingFinishedDesc = "Рейтинг загружен";

	public string CWMainLoadRatingError = "Ошибка";

	public string CWMainLoadRatingErrorDesc = "Рейтинг не загружен";

	public string DownloadAdditionalGameDataDesc = "Загружается оружие";

	public string Error = "Ошибка";

	public string Connection = "Соединение";

	public string TryingConnection = "Попытка подключения к серверу";

	public string ConnectionFailed = "Подключение не удалось";

	public string ConnectionFailedOnDelay = "Подключение не удалось. Связь не установлена.";

	public string ConnectionCompleted = "Подключение к серверу прошло удачно";

	public string ServerDisconnectYou = "Сервер разорвал соединение";

	public string FailedToConnectToMasterServer = "Не удалось подключиться к мастер серверу.\nБез мастер сервера не будут видны игры других игроков.\n";

	public string ServerCreation = "Создание сервера";

	public string ServerCreationFailed = "Неудалось создать сервер";

	public string LoadingProfile = "ЗАГРУЖАЕТСЯ ПРОФИЛЬ";

	public string LoadingBuild = "ЗАГРУЖАЕТСЯ ИГРА";

	public string LoadingProfileFailed = "ЗАГРУЗКА ПРОФИЛЯ НЕ УДАЛАСЬ";

	public string LoadingProfileCheckConnection = "Проверьте соединение c Интернет";

	public string LoadingProfileCheckSoftware = "(прокси, порты, антивирус/файервол)";

	public string LoadingProfileReloadApplication = "или перезагрузите приложение";

	public string BannerGUIKnife = "нож";

	public string BannerGUIGrenade = "граната";

	public string BannerGUIMortarStrike = "mortar strike";

	public string Push = "Нажмите";

	public string NeedMoreWarrior = "НЕДОСТАТОЧНО БОЙЦОВ ДЛЯ ЗАХВАТА";

	public string CapturingPoint = "ПРОИСХОДИТ ЗАХВАТ ТОЧКИ";

	public string EnemyCapturingYourPoint = "ВАШУ ТОЧКУ ЗАХВАТЫВАЮТ!";

	public string NeutralizePoint = "ПРОИСХОДИТ НЕЙТРАЛИЗАЦИЯ ТОЧКИ";

	public string FriendCaptured = "ТОЧКА НАХОДИТСЯ ПОД ВАШИМ КОНТРОЛЕМ";

	public string EnemyCaptured = "ТОЧКА НАХОДИТСЯ ПОД ВРАЖЕСКИМ КОНТРОЛЕМ";

	public string PlayerRecieveSonar = "получил сонар";

	public string PlayerRecieveMortar = "получил минометный удар";

	public string PlayerPlacedMarker = "установил маяк";

	public string PlayerDifuseMarker = "обезвредил маяк";

	public string PlayerMakeStormKill = "сделал stormkill";

	public string PlayerMakeProKill = "сделал prokill";

	public string PlayerMakeLegendaryKill = "сделал legendarykill";

	public string PlayerGainedAchivment = "получил достижение";

	public string PlayerCapturedPoint = "захватил точку";

	public string AutoTeamBalance = "Внимание! В следующем раунде будет проведена автобалансировка команд";

	public string ServerRestarting = "Внимание! Игровая сессия окончена. Сервер будет перезапущен для обеспечения стабильности.";

	public string PlayerConnected = "подключился";

	public string PlayerDisconnected = "отключился";

	public string SpecChangeCam_Spacebar = "Нажмите ПРОБЕЛ для циклической смены камер";

	public string SpecChangeCam_MidleButton = "Нажмите СКМ для смены режима камеры";

	public string SpecPressMToSelectTeam = "Нажмите М для выбора команды";

	public string SpecViewaAt = "ВЫ НАБЛЮДАЕТЕ ЗА:";

	public string SpecChooseTeam = "ВЫБЕРИТЕ КОМАНДУ";

	public string SpecPremium = "PREMIUM";

	public string SpecGamers = " игроков";

	public string SpecSpectator = "НАБЛЮДАТЕЛЬ";

	public string SpecAutobalance = "АВТОРАСПРЕДЕЛЕНИЕ";

	public string SpecBEARWins = "ПОБЕДА BATTLE ENCOUNTER ASSAULT REGIMENT";

	public string SpecUSECWins = "ПОБЕДА UNITED SECURITY";

	public string SpecWin = "ВЫ ВЫИГРАЛИ";

	public string SpecLoose = "ВЫ ПРОИГРАЛИ";

	public string SpecServerIsFull = "Сервер заполнен, ожидайте освобождения места";

	public string SpecRessurectAfter = "Возрождение через: ";

	public string Space = "ПРОБЕЛ";

	public string SpecForCycleCamChanged = "для циклической смены камер";

	public string MMB = "СКМ";

	public string ForCamChanged = "для смены режима камеры";

	public string LMB = "ЛКМ";

	public string SpecForBeginGame = "для вступления в игру";

	public string SpecForChooseTeam = "для выбора команды";

	public string SpecCantChangeTeam = "Вы не можете сейчас выбрать другую команду";

	public string SpecTeamIsOverpowered = "Слишком сильная команда";

	public string SpecWaitForBeginRound = "Ожидайте начала следующего раунда! ";

	public string No = "НЕТ";

	public string NoSmall = "нет";

	public string StartGame = "НАЧАТЬ ИГРУ";

	public string PlayerAutoBallanced = "Вы были перекинуты в другую команду для балансировки";

	public string killedVIP = "убил VIP";

	public string VIPInYourTeam = "В вашей команде VIP. Защищайте его любой ценой";

	public string VIPInEnemyTeam = "Во вражеской команде VIP. Убейте его!";

	public string GameModeDescription_DM = "Deathmatch (DM) - режим игры Все Против Всех. Побеждает набравший максимальное количество очков опыта.";

	public string GameModeDescription_TDS = "TargetDesignation (TDS) - режим игры Засветка Цели. Одна команда должна уничтожить цель, установив маяк. Другая должна не дать его установить.";

	public string GameModeDescription_TE = "TeamElimination (TE) - режим игры Командное Уничтожение. Противостояние одной команды против другой с участием VIP бойцов.";

	public string GameModeDescription_TC = "TacticalConquest (TC) - режим игры Завоевание. Удержание тактических точек.";

	public string GameModeDescrCutted_DM_0 = "Deathmatch (DM) - режим игры Все Против Всех. Побеждает набравший";

	public string GameModeDescrCutted_DM_1 = "максимальное количество очков опыта.";

	public string GameModeDescrCutted_TDS_0 = "TargetDesignation (TDS) - режим игры Засветка Цели. Одна команда должна";

	public string GameModeDescrCutted_TDS_1 = "уничтожить цель, установив маяк. Другая должна не дать его установить.";

	public string GameModeDescrCutted_TE_0 = "TeamElimination (TE) - режим игры Командное Уничтожение. Противостояние";

	public string GameModeDescrCutted_TE_1 = "одной команды против другой с участием VIP бойцов.";

	public string GameModeDescrCutted_TC_0 = "TacticalConquest (TC) - режим игры Завоевание.";

	public string GameModeDescrCutted_TC_1 = "Захват и удержание тактических точек";

	public string QuickGameDescrCutted_0 = "Выберите предпочитаемый режим и(или) карту, либо оставьте все как";

	public string QuickGameDescrCutted_1 = "есть и подключитесь к случайной игре.";

	public string PlayerQuit = "Пользователь вышел из игры.";

	public string HallOfFameHeader_BestPoints = "ЛУЧШИЙ ПО ОЧКАМ";

	public string HallOfFameHeader_BestWins = "ЛУЧШИЙ ПО ПОБЕДАМ";

	public string HallOfFameHeader_BestAchievements = "ЛУЧШИЙ ПО ДОСТИЖЕНИЯМ";

	public string HallOfFameHeader_BestHeadshots = "ЛУЧШИЙ ПО ХЕДШОТАМ";

	public string HallOfFameHeader_BestKD = "ЛУЧШИЙ ПО K/D";

	public string HallOfFameHeader_BestAccuracy = "ЛУЧШИЙ ПО ТОЧНОСТИ";

	public string HallOfFameHeader_BestPumped = "САМЫЙ ПРОКАЧЕННЫЙ";

	public string HallOfFameHeader_BestBuyer = "ЛУЧШИЙ ПОКУПАТЕЛЬ";

	public string HallOfFameHeader_BestOnlineTime = "ЛУЧШИЙ ПО ВРЕМЕНИ В ИГРЕ";

	public string HallOfFameHeader_BestContracts = "ЛУЧШИЙ ПО КОНТРАКТАМ";

	public string HallOfFameHeader_BestProKills = "ЛУЧШИЙ ПО PRO-KILL'АМ";

	public string HallOfFameHeader_BestAssistant = "ЛУЧШИЙ ПОМОЩНИК";

	public string anyMale = "ЛЮБОЙ";

	public string anyFemale = "ЛЮБАЯ";

	public string Completed = "ВЫПОЛНЕНО";

	public string magazPo = " магаз. по ";

	public string patr = " патр.";

	public string ReturnToTheGame = "ВЕРНУТЬСЯ В ИГРУ";

	public string ExitFromTheServer = "ВЫЙТИ С СЕРВЕРА";

	public string QuickPlay = "БЫСТРАЯ ИГРА";

	public string SearchGames = "ПОИСК ИГР";

	public string Settings = "НАСТРОЙКИ";

	public string Career = "КАРЬЕРА";

	public string Help = "ПОМОЩЬ";

	public string GatherTheTeam = "Собери команду";

	public string GetGoldPoints = "Получи GP";

	public string GetGpNow = "Получи GP";

	public string FriendsInvited = "ДРУЗЕЙ ПРИГЛАШЕНО";

	public string ThePurchaseOfModification = "Покупка модификации ";

	public string ProgressDailyContracts = "Прогресс ежедневных контрактов";

	public string SetWeapons = "cет оружия";

	public string LockedRequired = "ЗАБЛОКИРОВАН. НЕОБХОДИМ ";

	public string Level = " УРОВЕНЬ";

	public string EarlyAccessCaps = "РАННИЙ ДОСТУП";

	public string EarlyAccess = "Ранний доступ";

	public string TextToOpenLastSet = "Для открытия этого набора предыдущий должен быть разблокирован";

	public string UnlockingTheSet = "Разблокировка набора";

	public string ProfileNotLoaded = "Профиль не загружен";

	public string FillUpBalance = "ПОПОЛНИТЬ БАЛАНС";

	public string Set = "КОМПЛЕКТ ";

	public string Votes = "Голосов: ";

	public string BonusString0 = "Добро пожаловать в ваш личный аккаунт Contract Wars! В связи с началом карьеры контрактора ЧВК, командование выделяет вам следующие ресурсы:";

	public string BonusString3 = "Заказчик доволен вашим прогрессом и обеспечивает вас дополнительными ресурсами.";

	public string BonusString10 = "Поздравлям с взятием 10-го уровня и разблокировкой второго блока оружия! Заказчик очень доволен и обеспечивает вас следующими полезными ресурсами";

	public string BonusString20 = "Поздравлям с взятием 20-го уровня и разблокировкой третьего блока! Заказчик доволен вашей работой и обеспечивает вас дополнительным финансированием и премиумным оружием";

	public string BonusString60 = "Заказчик поздравляет вас с первым легендарным званием и обеспечивает дополнительными ресурсами:";

	public string BonusString61 = "Поздравляем с получением легендарного звания the Death Grim! Заказчик обеспечивает вас дополнительными ресурсами:";

	public string BonusString62 = "Поздравляем с получением легендарного звания the Dog of War! Заказчик обеспечивает вас дополнительными ресурсами:";

	public string BonusString63 = "Поздравляем с получением легендарного звания the Reaver! Заказчик обеспечивает вас дополнительными ресурсами:";

	public string BonusString64 = "Поздравляем с получением легендарного звания the Predator! Заказчик обеспечивает вас дополнительными ресурсами:";

	public string BonusString65 = "Поздравляем с получением легендарного звания the Warblessed! Заказчик обеспечивает вас дополнительными ресурсами:";

	public string BonusString66 = "Поздравляем с получением легендарного звания the Knight-Protector! Заказчик ценит вашу лояльность и перечисляет вам награду:";

	public string BonusString67 = "Поздравляем с получением легендарного звания the Lone Reaper! Заказчик ценит вашу лояльность и перечисляет вам награду:";

	public string BonusString68 = "Поздравляем с получением легендарного звания the Sharkkiller! Заказчик ценит вашу лояльность и перечисляет вам награду:";

	public string BonusString69 = "Поздравляем с получением легендарного звания the Overlord! Заказчик ценит вашу лояльность и перечисляет вам награду:";

	public string BonusString70 = "Добро пожаловать к лучшим из лучших! Вам присуждается легендарное звание Contract Warrior! Архангел свяжется с вами";

	public string TheTerm = "Срок:";

	public string Day = "день";

	public string Days_dnya = "дня";

	public string Days_dney = "дней";

	public string D = "д ";

	public string H = "ч ";

	public string M = "м ";

	public string S = "с";

	public string Reason = "Причина:";

	public string FriendText = "Вступай в бои плечом к плечу с друзьями! Сплоченная боевая группа - залог победы";

	public string FollowByLink = "ПЕРЕЙТИ ПО ССЫЛКЕ";

	public string InOtherNews = "К ДРУГИМ НОВОСТЯМ";

	public string TextUnlockKit = "Новый комплект снаряжения позволяет сохранить выбор оружия и спецсредств. Во время боя возможен только выбор комплектов.";

	public string UnlockFor = "Разблокировать за:";

	public string InsufficientFunds = "недостаточно средств";

	public string TextUnlockSet = "Ранний доступ к оружейному набору позволяет открыть его без достижения необходимого уровня. Оружие разблокированного блока необходимо также покупать за кредиты или GP!";

	public string InsufficientFundsNeed = "недостаточно средств, требуется:";

	public string TextUnlockWTask = "Вместо выполнения оружейного задания (W-Task) вы можете купить необходимую модификацию мгновенно.";

	public string BuyModFor = "Купить модификацию за:";

	public string RentSkill = "Арендовать?";

	public string Price = "ЦЕНА:";

	public string Cost = "Стоимость:";

	public string UnlockQuestion = "Разблокировать?";

	public string Yes = "ДА";

	public string TextResetSkills = "Вы действительно хотите сбросить имеющиеся умения, чтобы получить использованные очки умения обратно?";

	public string ResetSkillYouGet = "Вы получите: ";

	public string ResetSkillsFor = "Сбросить умения за:";

	public string Or = "или";

	public string ResetSkillAttention = "Внимание! Расчет стоимости ведется исходя из потраченных SP";

	public string EnterPassword = "Enter password:";

	public string OK = "OK";

	public string PromoHello = "Приветствую тебя, боец";

	public string PromoHelloForResourse0 = "Заказчик рад видеть тебя всегда";

	public string PromoHelloForResourse1 = "готовым к бою  и переводит на твой счет следующие ресурсы: ";

	public string PromoHelloForResourse2 = "Боец! Только сегодня лично для тебя особая персональная скидка на";

	public string HundredsOfOil = "СОТНИ НЕФТИ";

	public string Forever = " НАВСЕГДА";

	public string WellcomeToCWandGetBonus = "Заходи в Contract Wars и получай случайный бонус";

	public string CRGPSPEveryDay = "- кредиты, оружие, GP и даже SP каждый день!";

	public string Map = "Карта:";

	public string Mode = "Режим:";

	public string BuySPAttention = "Внимание! Необходимо подтверждение покупки очка умений (SP)";

	public string BuySPFor = "Купить 1 SP за:";

	public string GoToTheBattle = "В БОЙ!";

	public string GamesNotFound = "ИГР НЕ НАЙДЕНО!";

	public string tventyMinutes = "20 минут";

	public string discount = "СКИДКА";

	public string discountGreeteng2 = "Уникальные скидки действуют до 00:00 каждый день!";

	public string NoSeats = "Все сервера заняты";

	public string Later = "ПОЗЖЕ";

	public string JoinFight = "В БОЙ!";

	public string AchievementWillNotCount = "ДОСТИЖЕНИЕ НЕ ЗАСЧИТАНО";

	public string DMHeader = "ВСЕ ПРОТИВ ВСЕХ";

	public string DMDescription = "Уничтожайте вражеских бойцов";

	public string VIPHeader = "ВЫ VIP!";

	public string VIPDescription = "Теперь вражеская команда охотится за вами";

	public string TDSHeader = "ЗАСВЕТКА ЦЕЛИ";

	public string TDSDescriptionB = "Уничтожьте объект, установив маяк в одной из целевых точек";

	public string TDSDescriptionU = "Не дайте вражеской команде уничтожить объект";

	public string TEHeader = "КОМАНДНОЕ УНИЧТОЖЕНИЕ";

	public string TEDescription = "Уничтожайте бойцов вражеской команды";

	public string TCHeader = "ЗАВОЕВАНИЕ";

	public string TCDescription = "Захватите тактические точки";

	public string YouKill = "ВЫ УБИЛИ:";

	public string YouKilled = "ВЫ УБИТЫ:";

	public string WTaskProgress = "W-TASK ПРОГРЕСС";

	public string ProgressTowards = "ПРОГРЕСС ДОСТИЖЕНИЯ";

	public string CallForSupport = "для вызова поддержки";

	public string BeginInstallingTheBeacon = "чтобы начать установку маяка";

	public string ClearanceToStartBeacon = "чтобы начать обезвреживание маяка";

	public string CompletedSmall = "Выполнен";

	public string CarrClassName_Scout = "РАЗВЕДЧИК";

	public string CarrClassName_Shtormtrooper = "ШТУРМОВИК";

	public string CarrClassName_Destroyer = "РАЗРУШИТЕЛЬ";

	public string CarrClassName_Sniper = "СНАЙПЕР";

	public string CarrClassName_Armorer = "ОРУЖЕЙНИК";

	public string CarrClassName_Careerist = "КАРЬЕРИСТ";

	public string CarrClassified = "Информация засекречена";

	public string CarrUserForbidYourself = "Пользователь запретил просматривать информацию о себе.";

	public string CarrLVL = "Ур.";

	public string CarrNameSet = "НАЗВАНИЕ КОМПЛЕКТА";

	public string CarrToTheNextRank = "до следующего звания: ";

	public string CarrRank = "текущее звание";

	public string CarrNextRank = "следующее звание";

	public string CarrPlaceRanking = "место в общем рейтинге";

	public string CarrAchievementComplete = "достижений выполнено";

	public string CarrAchievementNext = "ближайшее достижение";

	public string CarrCollectCards = "собрано карт";

	public string CarrLastCollectedCard = "последняя полученная карта";

	public string CarrWTaskComplete = "W-task'ов выполнено";

	public string CarrContractsComplete = "контрактов выполнено";

	public string CarrCurrentContract = "текущий контракт";

	public string CarrSpecialBadges = "специальные знаки отличия";

	public string CarrSpecialBadge = "знак отличия";

	public string CarrProfile = "ПРОФИЛЬ";

	public string CarrTopFriends = "ТОР СРЕДИ ДРУЗЕЙ";

	public string CarrTopClans = "ТОР ПО КЛАНАМ";

	public string CarrClans = "КЛАНЫ";

	public string CarrPlace = "Место";

	public string CarrTOP = "ТОП";

	public string CarrTAG = "Тэг";

	public string CarrPlayers = "Игроки";

	public string CarrName = "Название";

	public string CarrEXP = "Опыт";

	public string CarrTop100lvl = "ТОП 300 ПО УРОВНЮ";

	public string CarrItemName = "Имя";

	public string CarrPoints = "Очки";

	public string CarrTop100EXP = "ТОП 300 ПО ОПЫТУ";

	public string CarrKills = "Убийства";

	public string CarrTop100Kills = "ТОП 300 ПО УБИЙСТВАМ";

	public string CarrDeath = "Смерти";

	public string CarrTop100Death = "ТОП 300 ПО СМЕРТЯМ";

	public string CarrTop100KD = "ТОП 300 ПО K/D";

	public string CarrReputation = "Репутация";

	public string SeasonReward = "Сезонная награда";

	public string CarrTop100Rep = "ТОП 300 ПО РЕПУТАЦИИ";

	public string CarrCardDescr = "Убить слона, засунув ему в хобот гранату";

	public string CarrAvaliableAt = "ДОСТУПНО НА";

	public string CarrMapName = "НАЗВАНИЕ КАРТЫ";

	public string CarrDaily = "ЕЖЕДНЕВНЫЕ";

	public string CarrCurrentContractsCAPS = "ТЕКУЩИЕ КОНТРАКТЫ";

	public string CarrNextContractsCAPS = "СЛЕДУЮЩИЕ КОНТРАКТЫ";

	public string CarrSkipContract = "ПРОПУСТИТЬ";

	public string CarrUpdateContractsPopupHeader = "Обновление контрактов";

	public string CarrUpdateContractsPopupBody0 = "Вы действительно хотите обновить контракты?";

	public string CarrUpdateContractsPopupBody1 = "Внимание! Невыполненные контракты будут обнулены!";

	public string CarrSkipContractPopupHeader = "Пропуск контракта";

	public string CarrSkipContractPopupBody0 = "Вы действительно хотите пропустить контракт?";

	public string CarrSkipContractPopupBody1 = "Внимание! Награду за пропущенный контракт вы не получите!";

	public string CarrSkipContractPopupBody2 = "Внимание! Вы не сможете вернуться к этому контракту!";

	public string CarrContractRefreshDescr0 = "ОБНОВЛЯЮТСЯ РАЗ В 24 ЧАСА";

	public string CarrContractRefreshDescr1 = "Выдача следующего контракта возможна только после выполнения текущего. ";

	public string CarrContractRefreshDescr2 = "Обновление и выдача новых контрактов происходит раз в 24 часа.";

	public string CarrContractRefreshDescr3 = "Если текущий контракт не выполнен за 24 часа, то он обнуляется и его нужно выполнять снова.";

	public string CarrOnlineTime = "Время в онлайн";

	public string CarrHardcoreTime = "Время в hardcore";

	public string CarrWins = "Побед";

	public string CarrLoose = "Поражений";

	public string CarrDamage = "Нанесено повреждений";

	public string CarrUsedBullets = "Использовано патронов";

	public string CarrHeadShots = "Выстрелов в голову";

	public string CarrDoubleHeadShots = "Двойных хедшотов";

	public string CarrLongHeadShots = "Дальних хедшотов";

	public string CarrDoubleKills = "Двойных убийств";

	public string CarrTripleKills = "Тройных убийств";

	public string CarrAssists = "Помощь в устранении";

	public string CarrCreditSpend = "Потрачено кредитов";

	public string CarrWTaskOpened = "W-task открыто";

	public string CarrAchievingGetted = "Достижений получено";

	public string CarrArmstreakGetted = "Армстриков получено";

	public string CarrSupportCaused = "Поддержки вызвано";

	public string CarrKnifeKill = "Убийств ножом";

	public string CarrGrenadeKill = "Убийств гранатой";

	public string CarrTeammateKill = "Убийств своих";

	public string CarrSuicides = "Самоубийств";

	public string CarrBEARKills = "Убийств бойцов B.E.A.R";

	public string CarrUsecKills = "Убийств бойцов USEC";

	public string CarrFavoriteWeapon = "Любимое оружие";

	public string CarrTotalAccuracy = "Общая меткость";

	public string CarrMatchesCompleted = "Матчей сыграно";

	public string CarrStormtrooper = "ШТУРМОВИК";

	public string CarrDestroyer = "РАЗРУШИТЕЛЬ";

	public string CarrSniper = "СНАЙПЕР";

	public string CarrArmorer = "ОРУЖЕЙНИК";

	public string CarrCareerist = "КАРЬЕРИСТ";

	public string CarrCurrentBalance = "ТЕКУЩИЙ БАЛАНС";

	public string CarrResetSkills = "Cброс умений";

	public string CarrBootSkills = "УМЕНИЯ БОЙЦА";

	public string CarrBonus = "Бонус:";

	public string CarrRentTime = "Время аренды:";

	public string CarrUnlocked = "Разблокировано.";

	public string CarrYouInTheBattle = "ВЫ НАХОДИТЕСЬ В БОЮ";

	public string CarrTemporarilyUnavailable = "ВРЕМЕННО НЕДОСТУПЕН";

	public string CarrSkills = "УМЕНИЯ";

	public string CarrRating = "РЕЙТИНГ";

	public string CarrSummary = "СВОДКА";

	public string CarrAchievements = "ДОСТИЖЕНИЯ";

	public string CarrContracts = "КОНТРАКТЫ";

	public string CarrStatistics = "СТАТИСТИКА";

	public string BankGet = "ПОЛУЧИТЬ";

	public string BankAvaliable = "ДОСТУПНО";

	public string BankCostCAPS = "СТОИМОСТЬ";

	public string BankBuySP = "Покупка очков умений (SP)";

	public string BankFor = "ЗА";

	public string BankVote = "ГОЛОС";

	public string BankVote_golosov = "ГОЛОСОВ";

	public string BankVote_golosa = "ГОЛОСA";

	public string BankDiscount = "СКИДКА";

	public string BankCurrency = "РУБ.";

	public string BankCurFS = "ФМ";

	public string BankCurMailru = "МЭЙЛИКОВ";

	public string BankCurOK = "ОК";

	public string CWSAUpdateBalance = "ОБНОВИТЬ БАЛАНС";

	public string BankSPTitle = "ПОКУПКА ДОПОЛНИТЕЛЬНЫХ ОЧКОВ УМЕНИЙ (SP)";

	public string BankMPTitle = "ПОКУПКА MP (MODIFICATION POINTS)";

	public string BankCRTitle = "ПОКУПКА КРЕДИТОВ (CREDITS)";

	public string BankVKTitle0 = "ДЛЯ ДОСТУПА К PREMIUM КОНТЕНТУ НЕОБХОДИМО ИМЕТЬ GP, КОТОРЫЕ МОЖНО ПОЛУЧИТЬ ПЕРЕВОДОМ ГОЛОСОВ";

	public string BankVKTitle1 = "ДЛЯ ПОЛУЧЕНИЯ ДОПОЛНИТЕЛЬНЫХ КРЕДИТОВ МОЖНО ТАКЖЕ ПЕРЕВЕСТИ ГОЛОСА ВКОНТАКТЕ";

	public string BankFRTitle0 = string.Empty;

	public string BankFRTitle1 = string.Empty;

	public string BankFBTitle0 = string.Empty;

	public string BankFBTitle1 = string.Empty;

	public string BankFSTitle0 = "ДЛЯ ДОСТУПА К PREMIUM КОНТЕНТУ НЕОБХОДИМО ИМЕТЬ GP, КОТОРЫЕ МОЖНО ПОЛУЧИТЬ ПЕРЕВОДОМ ФМ";

	public string BankFSTitle1 = "ДЛЯ ПОЛУЧЕНИЯ ДОПОЛНИТЕЛЬНЫХ КРЕДИТОВ МОЖНО ТАКЖЕ ПЕРЕВЕСТИ ФМ";

	public string BankMailruTitle0 = "ДЛЯ ДОСТУПА К PREMIUM КОНТЕНТУ НУЖНО ИМЕТЬ GP, КОТОРЫЕ МОЖНО ПОЛУЧИТЬ ПЕРЕВОДОМ МЭЙЛИКОВ";

	public string BankMailruTitle1 = "ДЛЯ ПОЛУЧЕНИЯ ДОПОЛНИТЕЛЬНЫХ КРЕДИТОВ МОЖНО ТАКЖЕ ПЕРЕВЕСТИ МЭЙЛИКИ";

	public string BankOKTitle0 = "ДЛЯ ДОСТУПА К PREMIUM КОНТЕНТУ НЕОБХОДИМО ИМЕТЬ GP, КОТОРЫЕ МОЖНО ПОЛУЧИТЬ ПЕРЕВОДОМ ОК";

	public string BankOKTitle1 = "ДЛЯ ПОЛУЧЕНИЯ ДОПОЛНИТЕЛЬНЫХ КРЕДИТОВ МОЖНО ТАКЖЕ ПЕРЕВЕСТИ ОК";

	public string BankTransaction = "ПЕРЕВОД";

	public string BankHistory = "ИСТОРИЯ";

	public string BankServices = "УСЛУГИ";

	public string BankOperationHistory = "ИСТОРИЯ ОПЕРАЦИЙ";

	public string BankQuantity = "Количество";

	public string BankValuta = "Валюта";

	public string BankComment = "Комментарий";

	public string BankDate = "Дата";

	public string TabLoading = "ЗАГРУЖАЕТСЯ";

	public string TabLeadingOnPoints = "лидирует по очкам";

	public string TabPing = "Пинг";

	public string TabSuspectPlayer = "пожаловаться";

	public string TabAlreadySuspectedPlayer = "Вы уже пожаловались на этого игрока";

	public string TabSuspected = "(подозреваемый)";

	public string TabSuspectCheat = "Подозрение на чит";

	public string TabSuspectBugUse = "Использование багов";

	public string TabSuspectAbuse = "Нецензурное общение";

	public string TabNeedReputation = "Необходимо " + CVars.MinReportReputation + " репутации для отправки жалобы";

	public string SettingsHigh = "Высокое";

	public string SettingsMiddle = "Среднее";

	public string SettingsLow = "Низкое";

	public string SettingsMax = "Максимальное";

	public string SettingsNickAllow = "ник доступен";

	public string SettingsNickNotAllow = "ник недоступен";

	public string SettingsGame = "ИГРА";

	public string SettingsVideoAudio = "ВИДЕО/АУДИО";

	public string SettingsControl = "УПРАВЛЕНИЕ";

	public string SettingsNetwork = "СЕТЬ";

	public string SettingsBonuses = "БОНУСЫ";

	public string SettingsApply = "ПРИМЕНИТЬ";

	public string SettingsClan = "Клан";

	public string SettingsNickCheck = "идет проверка ника";

	public string SettingsNickMaxLenght = "мин. длина ника 4 символа";

	public string SettingsYourNickUsedInGame = "Ваш ник, используемый в игре:";

	public string SettingsYouAllowToChangeNick = "Вы можете сменить ник ";

	public string SettingsTimes = " раз";

	public string SettingsBuyNickChange = "Купить 1 смену";

	public string SettingsBuyChange = "Покупка смены ника";

	public string SettingsBuyColorChange = "Покупка смены цвета ника";

	public string SettingsBuyChangePopUp = "Вы уверены, что хотите купить смену ника?";

	public string SettingsBuyChangeColorPopUp = "Вы уверены, что хотите купить смену цвета ника?";

	public string SettingsHopsBonus = "ВАШ ПЕРСОНАЛЬНЫЙ КОД ДЛЯ ПОЛУЧЕНИЯ БОНУСА В HIRED OPS";

	public string SettingsHopsBonusHint = "НАЖМИТЕ, ЧТОБЫ СКОПИРОВАТЬ В БУФЕР ОБМЕНА";

	public string SettingsHopsKey = "КЛЮЧ ДЛЯ АКТИВАЦИИ HIRED OPS В STEAM";

	public string SettingsTransoprentyRadar = "Прозрачность радара:";

	public string SettingsShowProgressContract = "Показывать прогресс контрактов";

	public string SettingsSimpleShowContract = "Упрощенный показ прогресса контрактов";

	public string SettingsAlwaysShowHpDef = "Показывать всегда здоровье и броню";

	public string SettingsAutorespawn = "Автовозрождение";

	public string SettingsSwitchOffChat = "Выключить чат";

	public string SettingsSecondaryEquiped = "Начинать с пистолетом";

	public string SettingsHideInterface = "Скрыть интерфейс";

	public string SettingsEnableFullScreenInBattle = "Включать полноэкранный режим в бою";

	public string SettingsScreenRez = "Разрешение экрана (при полноэкранном режиме):";

	public string SettingsModelQuality = "Модели низкого качества";

	public string SettingsPostEffect = "Эффекты пост-обработки";

	public string LimitFrameRate = "Ограничить FPS до 60";

	public string SettingsGraphicQuality = "Качество графики:";

	public string SettingsVeryLow = "Очень низкое (Сверхнизкое)";

	public string SettingsLowMiddle = "Ниже среднего";

	public string SettingsCustom = "Пользовательские";

	public string SettingsAdvancedSettingsGr = "Продвинутые настройки графики:";

	public string SettingsShadowRadius = "Радиус прорисовки теней:";

	public string SettingsPaltryObjects = "Радиус прорисовки мелких объектов:";

	public string SettingsAudioMusic = "Настройки звука и музыки";

	public string SettingsOverallVolume = "Общая громкость:";

	public string SettingsSoundVolume = "Громкость звуков:";

	public string SettingsRadioVolume = "Громкость радио:";

	public string SettingsTextureQuality = "Качество текстур:";

	public string SettingsShadowQuality = "Качество теней:";

	public string SettingsLightningQuality = "Качество освещения:";

	public string SettingsPhysicsQuality = "Качество физики:";

	public string SettingsDefaultValue = "ЗНАЧЕНИЯ ПО-УМОЛЧАНИЮ";

	public string SettingsAction = "Действие";

	public string SettingsContolButton = "Клавиша управления";

	public string SettingsMouseSensitivity = "Чувствительность мыши:";

	public string SettingsInvertMouse = "Инверсия мыши";

	public string SettingsHold = "По зажатию:";

	public string SettingsMoveForward = "Движение вперед";

	public string SettingsMoveBack = "Движение назад";

	public string SettingsMoveLeft = "Движение влево";

	public string SettingsMoveRight = "Движение вправо";

	public string SettingsJump = "Прыжок";

	public string SettingsWalk = "Ходьба";

	public string SettingsSit = "Приседание";

	public string SettingsFire = "Огонь";

	public string SettingsAim = "Прицеливание";

	public string SettingsRecharge = "Перезарядка";

	public string SettingsGrenade = "Бросок гранаты";

	public string SettingsKnife = "Удар ножом";

	public string SettingsFireMode = "Смена режима стрельбы";

	public string SettingsSwitchWeapon = "Переключение оружия";

	public string SettingsSelectPistol = "Выбор пистолета";

	public string SettingsSelectMainWeapon = "Выбор основного оружия";

	public string SettingsUse = "Взаимодействие";

	public string SettingsCallSupport = "Вызов поддержки";

	public string SettingsMatchStatistics = "Статистика матча";

	public string SettingsExitToMainMenu = "Выход в главное меню";

	public string SettingsFullScreen = "Полноэкранный режим";

	public string SettingsTeamChange = "Смена команды";

	public string SettingsTeamMessage = "Сообщение команде";

	public string SettingsMessageToAll = "Сообщение всем";

	public string SettingsRadioCommand = "Радиокоманды";

	public string SettingsScreenshot = "Снимок экрана";

	public string SettingsNetworkDescr0 = "Приведенные ниже опции настройки сети помогут ускорить загрузку игры в зависимости от пропускной способности вашего интернета. Также для ускорения загрузки рекомендуется увеличить кеш браузера до 150-200 Мб.";

	public string SettingsNetworkDescr1 = "Перед началом матча загружается весь игровой контент. Используйте этот режим при минимальной скорости интернета от 30 Мбит/с. При данном режиме отсутствуют все артефакты, возникающие при подгрузке контента.";

	public string SettingsNetworkDescr2 = "РЕЖИМ ЧАСТИЧНОЙ ПРЕДВАРИТЕЛЬНОЙ ЗАГРУЗКИ (РЕКОМЕНД.)";

	public string SettingsNetworkDescr3 = "Перед началом матча загружаются только модели и текстуры уровня в высоком качестве. Модели и текстуры оружия подгружаются динамически после начала игры. Возможно запаздывание отображения подобранного оружия всвязи с его подгрузкой в реальном времени";

	public string SettingsNetworkDescr4 = "Перед началом матча загружаются только базовый контент уровня и текстуры низкого разрешения. Все остальное подгружается в реальном времени динамически. Возможно запаздывание отображения подобранного оружия и текстур уровня всвязи с их подгрузкой в реальном времени. Данный режим рекомендуется пользователям с низкой скоростью интернета";

	public string SettingsNetworkDescr5 = "РЕЖИМ ПОЛНОЙ ПРЕДВАРИТЕЛЬНОЙ ЗАГРУЗКИ";

	public string SettingsNetworkDescr6 = "РЕЖИМ ДИНАМИЧЕСКОЙ ПОДГРУЗКИ";

	public string SGGlobal = "ОБЩИЙ";

	public string SGWhithoutRating = "БЕЗ РЕЙТИНГА";

	public string SGFritends = "ДРУЗЬЯ";

	public string SGFavorites = "ИЗБРАННЫЕ";

	public string SGLatests = "НЕДАВНИЕ";

	public string SGServer = "Сервер";

	public string SGMap = "Карта";

	public string SGRate = "Рейт";

	public string SGPlayers = "Игроки";

	public string SGMode = "Режим";

	public string SGEmpty = "Пустые";

	public string SGFull = "Полные";

	public string SGLevel = "Уровень";

	public string SGCreateServer = "СОЗДАТЬ СЕРВЕР";

	public string SGConnect = "ПОДКЛЮЧИТЬСЯ";

	public string ChToAll = "всем";

	public string ChToTeam = "команде";

	public string GrenadeThrowMessage1 = "Бандероль";

	public string GrenadeThrowMessage2 = "Своя пошла";

	public string Task = "ЗАДАНИЯ";

	public string Packages = "БОКСЫ";

	public string SetOfEquipment = "КОМПЛЕКТЫ СНАРЯЖЕНИЯ";

	public string SelectedSet = "ВЫБРАННЫЙ КОМПЛЕКТ";

	public string CharacterCamouflage = "КАМУФЛЯЖ ПЕРСОНАЖА";

	public string Select = "ВЫБРАТЬ";

	public string CamouflageSelection = "ВЫБОР КАМУФЛЯЖА ПЕРСОНАЖА";

	public string IdleKick = "Кик за неактивность (>90 секунд). Полученный опыт не сохранен.";

	public string PingKickHeader = "Высокий пинг";

	public string PingKickBody1 = "Ваш пинг больше чем ";

	public string PingKickBody2 = " выберите другой сервер";

	public string TeamKillKick = "Кик за убийства своих.";

	public string TeamKillBan = "Убийство своих в Hardcore режиме";

	public string ErrorNetworkProtocol = "Ошибка сетевого протокола.";

	public string FloodKick = "Кик за флуд.";

	public string ServerFullPlayers = "Сервер заполнен, максимальное количество пользователей достигнуто.";

	public string ServerFullSpec = "Сервер заполнен, максимальное количество наблюдателей достигнуто.";

	public string ServerFullSlot = "Сервер заполнен, максимальное количество слотов для игроков достигнуто.";

	public string ServerSlotAvaliable = "Слоты для игроков доступны.";

	public string ServerRestarted = "Сервер перезагружается, попробуйте подключиться к другому серверу.";

	public string UserQuited = "Пользователь вышел из игры.";

	public string ServerDisconnect = "Сервер разорвал соединение.";

	public string Dead = "мертв";

	public string ServerDisconnetProfileLoadError = "Сервер разорвал соединение. Сбой загрузки вашего профиля из базы данных контракторов.";

	public string ServerDisconnetKeepaliveError = "Сервер разорвал соединение. Потеряна связь с сервером.";

	public string ProjectNews = "Новости проекта";

	public string BadlyFinishedBoy = "Доигрался, сынок?";

	public string ExittingFromServer = "Происходит выход с сервера";

	public string WrongPassword = "Неверный пароль.";

	public string YouAreAlreadyAtServer = "Вы уже находитесь на сервере.";

	public string ClientNotMatchTheServerVersion = "Устаревшая версия клиента. Перезагрузите игру";

	public string ConnetionDropped = "Соединение разорвано";

	public string ServerForciblyClosed = "Сервер был принудительно закрыт";

	public string VotedFor = "проголосовал за";

	public string SuspectedUser = "Вы пожаловались на";

	public string PromoCodeAlreadyActivated = "Код уже активирован";

	public string PromoObsolete = "Код устарел";

	public string PromoCodeAlreadyActivatedThisMember = "Код этого выпуска уже активирован этим пользователем";

	public string PromoUnknownCode = "Неизвестный код";

	public string PromoUnknownError = "Неизвестная ошибка активации промо-кода";

	public string PromoErrorActivation = "Ошибка активации";

	public string PromoActivated = "Промокод активирован";

	public string ProcessingRequest = "Обработка запроса";

	public string FundsDelivery = "Идет доставка средств";

	public string FundsDeliveryFailed = "Доставка средств не удалась";

	public string ClanTransactionLoading = "Загрузка истории платежей";

	public string ClanTransactionLoadingFailed = "Загрузка истории платежей не удалась";

	public string BuyKit = "Покупка комплекта";

	public string BuyKitProcessing = "Производится покупка снаряжения";

	public string KitDelivered = "Снаряжение доставлено";

	public string BuySet = "Покупка набора";

	public string BuyBox = "Покупка бокса";

	public string BuyBoxRequest = "Вы уверены, что хотите купить";

	public string BuyBoxProcessing = "Производится покупка бокса";

	public string BoxDelivered = "Бокс доставлен";

	public string BuyBoxAttention = "Время уже арендованных навыков или оружия будет продлено";

	public string BuyNick = "Покупка смены ника";

	public string BuyNickColor = "Покупка цвета ника";

	public string BuyNickProcessing = "Производится покупка смены ника";

	public string BuyNickColorProcessing = "Производится покупка цвета ника";

	public string NickDelivered = "Покупка завершена";

	public string CrrierBonus = "Карьерный бонус";

	public string GetLevel0 = "Я взял";

	public string GetLevel1 = "уровень в игре Contract Wars! Присоединяйся!";

	public string Modification = "Модификация";

	public string ModificationProcessing = "Производится модификация снаряжения";

	public string Repair = "Ремонт";

	public string EquipmentRepaired = "Снаряжение отремонтировано";

	public string RepairFailure = "Отказ в ремонте";

	public string RepairProcessing = "Производится ремонт снаряжения";

	public string ServerLoadOnFail0 = "Сервер разорвал соединение. Вы забанены и не можете подключаться к играм.";

	public string ServerLoadOnFail1 = "Сервер разорвал соединение. У вас недостаточно прав доступа.";

	public string ServerLoadOnFail2 = "Сервер разорвал соединение. Режим игры TargetDesignation не доступен в гостевой учетной записи.";

	public string ServerLoadOnFail3 = "Сервер разорвал соединение. У вас недостаточно репутации для входа.";

	public string ServerLoadOnFail4 = "Сервер разорвал соединение. Ваш уровень не соответствует требованиям сервера.";

	public string DailyBonus = "ЕЖЕДНЕВНЫЙ БОНУС";

	public string StatsOneDone = "Один готов";

	public string StatsMinusOne = "Минус один";

	public string StatsThisOneDone = "Этот сделан";

	public string SUITE = "НАБОР";

	public string WTaskNotCount = "W-TASK НЕ ЗАСЧИТАН";

	public string ClassName_Scout = "РАЗВЕДЧИК";

	public string ClassName_Shtormtrooper = "ШТУРМОВИК";

	public string ClassName_Destroyer = "РАЗРУШИТЕЛЬ";

	public string ClassName_Sniper = "СНАЙПЕР";

	public string ClassName_Armorer = "ОРУЖЕЙНИК";

	public string ClassName_Careerist = "КАРЬЕРИСТ";

	public string HGUnlock = "Разблокировка";

	public string HGUnlockQuestion = "Разблокировать?";

	public string RepairQuestion = "Ремонтировать?";

	public string HGState = "Состояние";

	public string HGWeaponBrokenNeedRepair = "Оружие полностью сломано. Необходим полный ремонт";

	public string HGIndestructible = "Сделать оружие неломаемым";

	public string HGPayQuestion = "Оплатить?";

	public string HGRent = "Аренда";

	public string HGRentQuestion = "Арендовать?";

	public string HGWeapon = "оружия";

	public string HGPremiumBuy = "Премиум-покупка ";

	public string HGBuyQuestion = "Купить?";

	public string ForeverNormal = "Навсегда";

	public string HGAvaliable = "Осталось в наличии";

	public string HGNotAvaliable = "НЕТ В НАЛИЧИИ";

	public string MHGtabs_Menu = "МЕНЮ";

	public string MHGtabs_Weapons = "ОРУЖИЕ";

	public string MHGtabs_Skills = "УМЕНИЯ";

	public string MHGtabs_Battle = "БОЙ";

	public string MHGDescr_0 = "Блок кнопок главного меню";

	public string MHGDescr_1 = "Карьера это главное в жизни каждого бойца ЧВК";

	public string MHGDescr_2 = "Звание, псевдоним игрока";

	public string MHGDescr_3 = "Текущий показатель опыта";

	public string MHGDescr_4 = "Прокачивайтесь и получайте новые звания";

	public string MHGDescr_5 = "Проценты выполнения контрактов";

	public string MHGDescr_6 = "Получайте награды за выполнение ежедневных заданий";

	public string MHGDescr_7 = "Текущий баланс игрока";

	public string MHGDescr_8 = "SP - это очки умений";

	public string MHGDescr_9 = "Кнопка сохранения комплекта";

	public string MHGDescr_10 = "Не забывайте на нее жать после выбора оружия!";

	public string MHGDescr_11 = "Кнопка-сигнализатор умений";

	public string MHGDescr_12 = "Когда она мигает значит у вас есть доступные очки умений. По клику открывает окно умений в карьере";

	public string MHGDescr_13 = "Прогресс оружейных заданий (W-TASK) выбранного оружейного сета";

	public string MHGDescr_14 = "Выбранный комплект снаряжения";

	public string MHGDescr_15 = "В бою вы не сможете свободно менять оружие. Выбирайте и сохраняйте необходимые комплекты снаряжения заранее";

	public string MHGDescr_16 = "Кнопка режима “Задания”";

	public string MHGDescr_17 = "Нажмите для просмотра текущих оружейных заданий и их прогресса выполнения";

	public string MHGDescr_18 = "“Социальное” оружие";

	public string MHGDescr_19 = "Приглашайте друзей, чтобы получить особое оружие";

	public string MHGDescr_20 = "Время до истечения аренды";

	public string MHGDescr_21 = "Выбранное основное оружие";

	public string MHGDescr_22 = "Премиумное оружие, покупаемое за валюту GP";

	public string MHGDescr_23 = "Кнопки переключения оружейных наборов (сетов)";

	public string MHGDescr_24 = "Заблокированное оружие (необходиы кредиты для покупки)";

	public string MHGDescr_25 = "Выбранное вторичное оружие (пистолет)";

	public string MHGDescr_26 = "Кнопка перехода в полноэкранный режим";

	public string MHGDescr_27 = "Также, чтобы перейти в полноэкранный режим, вы можете нажать клавишу F12";

	public string MHGDescr_28 = "Кнопка вкл/выкл обвеса";

	public string MHGDescr_29 = "После того, как оружейное заданий выполнено, вы можете активировать модифицированную версию оружия";

	public string MHGDescr_30 = "Характеристики оружия";

	public string MHGDescr_31 = "Цветными полосками показаны влияния обвесов (зеленые) и умений (синие) на базовые характеристики. Красной полоской обозначается отрицательное влияние от обвесов (ухудшение точности, урона и т.п.)";

	public string MHGDescr_32 = "Характеристика боевой дальности оружия";

	public string MHGDescr_33 = "По вертикальной оси - единицы урона, по горизонтальной - расстояние. График характеризует падение урона от расстояния";

	public string MHGDescr_34 = "Прогресс оружейного задания";

	public string MHGDescr_35 = "Характеристики обвеса";

	public string MHGDescr_36 = "Всплывающее окно W-TASK’a";

	public string MHGDescr_37 = "Полоса прогресса выполнения";

	public string MHGDescr_38 = "Кнопка досрочного выполнения W-TASK’а";

	public string MHGDescr_39 = "Оружие в режиме отображения заданий W-TASK’ов";

	public string MHGDescr_40 = "Кнопка ремонта";

	public string MHGDescr_41 = "Кнопка трехмерного просмотра оружия";

	public string MHGDescr_42 = "Техническое состояние оружия в единицах прочности";

	public string MHGDescr_43 = "Полоса технического состояния оружия";

	public string MHGDescr_44 = "Информация о ходе матча";

	public string MHGDescr_45 = "Зона текстовых оповещений";

	public string MHGDescr_46 = "Здесь показывается чат, информация о первенстве в матче, значимых событиях у игроков и т.п.";

	public string MHGDescr_47 = "Отображении позиции врага";

	public string MHGDescr_48 = "Необходимо умение “Гарантированное определение”";

	public string MHGDescr_49 = "Зона различных влияний на игрока";

	public string MHGDescr_50 = "Здесь показываюстя значки эффектов-бафферов - регенерация, урон от огня ,временная неуязвимость и т.п.";

	public string MHGDescr_51 = "Здоровье";

	public string MHGDescr_52 = "Броня";

	public string MHGDescr_53 = "Отображение позиции брошенной гранаты";

	public string MHGDescr_54 = "Необходимо умение “Сигнализатор опасности”";

	public string MHGDescr_55 = "Зона отображения информации о том, кто вас убил, или кого вы убили";

	public string MHGDescr_56 = "Название оружия в руках";

	public string MHGDescr_57 = "Количество патронов в магазине";

	public string MHGDescr_58 = "Индикатор режима огня/поломки";

	public string MHGDescr_59 = "Количество патронов в запасе";

	public string MHGDescr_60 = "Кол-во доступных гранат";

	public string MHGDescr_61 = "Необходимо умение “Осколочная граната EFD”";

	public string MHGDescr_62 = "Зона отображения доступных средств поддержки";

	public string MHGDescr_63 = "Для выбора средства нажмите клавишу “3”";

	public string MHGDescr_64 = "Зона отображения информации о прогрессе выполнения W-TASK, достижений и контрактов";

	public string MHGDescr_65 = "Сводка по убийствам";

	public string MHGDescr_66 = "Показываются никнеймы, оружие из которого убили и тип убийства";

	public string MHGDescr_67 = "Событие";

	public string MHGDescr_68 = "Убийства, хедшоты, лонгшоты, серии убийств, награды";

	public string MHGDescr_69 = "Кол-во полученного опыта";

	public string MHGDescr_70 = "Сектор обстрела";

	public string MHGDescr_71 = "Необходим навык “Внимательность”";

	public string MHGDescr_72 = "Тактическая миникарта";

	public string MHGDescr_73 = "Кнопки-переключатели веток умений различных классов";

	public string MHGDescr_74 = "Умение, доступное для разблокировки";

	public string MHGDescr_75 = "Разблокированное умение";

	public string MHGDescr_76 = "Умение, недоступное для покупки";

	public string MHGDescr_77 = "Премиумное умение";

	public string MHGDescr_78 = "Детальная информация о выбранном умении";

	public string MHGDescr_79 = "Прогресс прокачки персонажа";

	public string MHGDescr_80 = "Выделенный синей полосой класс определяет специализацию вашего бойца ( в данном случае Разведчик)";

	public string MHGDescr_81 = "Кнопка сброса умений";

	public string MHGDescr_82 = "Возвращает потраченные очки умений SP";

	public string MHGDescr_83 = "Кнопка пополнения баланса";

	public string MHGDescr_84 = "Доступные очки умений";

	public string MHGDescr_85 = "Зарабатывайте очки умений, получая новые звания, выполняя контракты";

	public string MHGHelp = "ПОМОЩЬ";

	public string MRYourResult = "ВАШИ РЕЗУЛЬТАТЫ";

	public string MRBestResult = "РЕЗУЛЬТАТЫ ЛУЧШЕГО ИГРОКА";

	public string MRCreditsForProgress = "Кредиты за достижения";

	public string MRExpRate = "Рейт опыта карты";

	public string MRSkill = "Скилл";

	public string MRDoubleExp = "Увеличение опыта";

	public string MRPlayersTax = "Налог на опыт";

	public string MRNightCredits = "Ночной воин";

	public string MRNightExp = "Ночной сбор опыта";

	public string MRSPSpend = "Очков умений получено";

	public string MRMPSpend = "Очки модификации оружия";

	public string MRMatchBonus = "Очков за результат матча";

	public string MRClanExpDep = "Вклад опыта в клан";

	public string MRClanCrDep = "Вклад кредитов в клан";

	public string MRTotal = "Итого";

	public string MREarnExp = "ПОЛУЧЕННЫЙ ОПЫТ";

	public string MRBestResultForMatch = "ЛУЧШИЕ РЕЗУЛЬТАТЫ ЗА МАТЧ";

	public string MRNoAchievements = "НЕТ ВЫДАЮЩИХСЯ ДОСТИЖЕНИЙ";

	public string MRBestPlayer = "лучший игрок";

	public string MRWorthPlayer = "худший игрок";

	public string MRWin = "ПОБЕДА";

	public string MRDraw = "НИЧЬЯ";

	public string MRMatchResult = "РЕЗУЛЬТАТЫ МАТЧА";

	public string MRGameTime = "Время игры";

	public string MRKillsTotal = "Всего убийств";

	public string MRDeathTotal = "Всего смертей";

	public string MainMaxMatchesDescr = "Доистигнуто максимальное количество матчей, либо приложение превысило допустимый интервал по времени.";

	public string RadarBeaconSet = "маяк установлен";

	public string ServerGUICreatingServer = "Создание сервера";

	public string ServerGUICreate = "СОЗДАТЬ";

	public string ServerGUIName = "Название";

	public string ServerGUIPlayersCount = "Кол-во игроков";

	public string ServerGUIGameMode = "Тип игры";

	public string RadioEmpty0 = "Я пустой";

	public string RadioEmpty1 = "Нулевой";

	public string RadioStart = "ВПЕРЕД!";

	public string RadioStart0 = "Начали!";

	public string RadioStart1 = "Поехали!";

	public string RadioReceived = "ПРИНЯЛ";

	public string RadioReceived0 = "Принял";

	public string RadioReceived1 = "Подтверждаю";

	public string RadioCover = "ПРИКРОЙ";

	public string RadioCover0 = "Прикрой";

	public string RadioCover1 = "Нужно прикрытие";

	public string RadioAttention = "ВНИМАНИЕ!";

	public string RadioAttention0 = "Внимание!";

	public string RadioAttention1 = "Контроль!";

	public string RadioClear = "ЧИСТО";

	public string RadioClear0 = "Чисто";

	public string RadioClear1 = "Проверено";

	public string RadioStop = "СТОП!";

	public string RadioStop0 = "Стоять!";

	public string RadioStop1 = "Замри!";

	public string RadioGood = "МОЛОДЕЦ";

	public string RadioGood0 = "Ай красава";

	public string RadioGood1 = "Молодец боец";

	public string RadioFollowMe = "ЗА МНОЙ";

	public string RadioFollowMe0 = "За мной";

	public string RadioFollowMe1 = "Работаем группой";

	public string RadioHelp = "НА ПОМОЩЬ!";

	public string RadioHelp0 = "Нужна помощь!";

	public string RadioHelp1 = "Требуется поддержка!";

	public string RadioCancel = "НИКАК НЕТ";

	public string RadioCancel0 = "Отставить";

	public string RadioCancel1 = "Не согласен";

	public string PointBearCaptured = "ТОЧКА ЗАХВАЧЕНА BEAR";

	public string PointUsecCaptured = "ТОЧКА ЗАХВАЧЕНА USEC";

	public string PointPurification = "НЕОБХОДИМА ЗАЧИСТКА ТОЧКИ";

	public string NeedMoreBear = "ЗАХВАТ НЕВОЗМОЖЕН. В КОМАНДЕ BEAR МАЛО БОЙЦОВ";

	public string NeedMoreUsec = "ЗАХВАТ НЕВОЗМОЖЕН. В КОМАНДЕ USEC МАЛО БОЙЦОВ";

	public string PointName_none = "none";

	public string PointName_Base = "БАЗА";

	public string PointName_Lighthouse = "МАЯК";

	public string PointName_Station = "СТАНЦИЯ";

	public string PointName_Tunnel = "ТОННЕЛЬ";

	public string Point = "ТОЧКА";

	public string MatchExp = "Опыт за матч";

	public string TeamWin = "Команда выиграла";

	public string Accuracy = "Точность";

	public string Impact = "Отдача";

	public string Damage = "Убойность";

	public string FireRate = "Скорострельн.";

	public string Mobility = "Мобильность";

	public string ReloadRate = "Перезарядка";

	public string Ammunition = "Боезапас";

	public string Cartridge = "Тип патронов";

	public string Penetration = "Пробиваемость";

	public string Objective = "Задача";

	public string EffectiveDistance = "Эфф. дальность";

	public string ShotGrouping = "Разлет картечи";

	public string HearDistance = "Дист. слышимости";

	public string MainGUIFreeChooseWeapon = "СВОБОДНЫЙ ВЫБОР ОРУЖИЯ ВО ВРЕМЯ БОЯ";

	public string MainGUIBlocked = "ЗАБЛОКИРОВАН";

	public string MainGUIChooseSavedSets = "ВЫБИРАЙТЕ СОХРАНЕННЫЕ КОМПЛЕКТЫ СНАРЯЖЕНИЯ";

	public string Unlock = "РАЗБЛОКИРОВАТЬ";

	public string WeaponView = "Просмотр оружия";

	public string Spectators = "НАБЛЮДАТЕЛИ";

	public string InviteFriends = "ПРИГЛАСИТЬ ДРУЗЕЙ";

	public string YouMadeDoubleHeadshot = "Вы сделали DoubleHeadshot";

	public string YouMadeTripleKill = "Вы сделали TripleKill";

	public string YouMadeQuadKill = "Вы сделали QuadKill";

	public string YouMadeRageKill = "Вы сделали RageKill";

	public string YouMadeStormKill = "Вы сделали StormKill";

	public string YouMadeProKill = "Вы сделали ProKill";

	public string YouMadeLegendaryKill = "Вы сделали LegendaryKill";

	public string ChooseDislocate = "ВЫБЕРИТЕ ТОЧКУ ДИСЛОКАЦИИ";

	public string Dislocate = "ДИСЛОЦИРОВАТЬСЯ";

	public string SettingsCharacterQuality = "Оптимизированные персонажи";

	public string Ready = "Готов";

	public string TutorHintFitstTime = "Нажмите кнопку Помощь, чтобы получить справку по игре";

	public string TutorNickname = "Добро пожаловать в Contract Wars! Это ваш боевой псевдоним и уровень";

	public string TutorExpBar = "Это полоска опыта. Вам нужно зарабатывать его, чтобы открывать новое оружие, умения и т.д.";

	public string TutorContracts = "Это степени завершенности ежедневных контрактов. Выполняйте их для получения различных бонусов";

	public string TutorBalance = "Это баланс ваших ресурсов. Вы можешь добавить их, нажав кнопку ПОПОЛНИТЬ БАЛАНС";

	public string TutorBuyWeapon = "Кликайте сюда, чтобы купить основное оружие";

	public string TutorEquipPrimary = "Кликните на иконку оружия, чтобы снарядить его";

	public string TutorConfirmPayment = "Подтвердите покупку";

	public string TutorInstallWtask = "Это пистолет с выполненным оружейным заданием - w-task. Кликните на икноку звезды, чтобы установить обвес на оружие.";

	public string TutorEquipSecondary = "Кликните на иконку пистолета, чтобы снарядить вторичное оружие";

	public string TutorSaveWeaponKit = "Кликните на иконку дискеты, чтобы сохранить комплект";

	public string TutorSelectedKit = "Это ваш текущий выбранный комплект оружия. Теперь вы готовы к первому бою!";

	public string TutorQuickMatchOpen = "Нажмите БЫСТРАЯ ИГРА, чтобы открыть окно подбора матча";

	public string TutorQuickMatchGo = "Нажмите В БОЙ! (когда кнопка активна), чтобы начать загрузку матча. Приготовьтесь!";

	public string TutorFullScreen = "Нажмите эту кнопку (или клавишу F12), чтобы активировать полноэкранный режим";

	public string TutorHeader1 = "Базовое обучение";

	public string TutorHeader2 = "чтобы перейти к следующему шагу, кликните на подсвеченную область";

	public string TutorHeader3 = "закрыть";

	public string TutorInGameControlHeader = "ОПИСАНИЕ БАЗОВОГО УПРАВЛЕНИЯ В CONTRACT WARS";

	public string TutorInGameWeaponChange = "Смена оружия";

	public string TutorInGameMenu = "Главное меню";

	public string TutorInGameFSmode = "Полный экран";

	public string TutorInGameWalk = "Шаг";

	public string TutorInGameMovement = "Движение";

	public string TutorInGameReload = "Перезарядка";

	public string TutorInGameCrouch = "Присесть";

	public string TutorInGameKnife = "Нож";

	public string TutorInGameJump = "Прыжок";

	public string TutorInGameFire = "Огонь (ЛКМ)";

	public string TutorInGameAim = "Прицел (ПКМ)";

	public string TutorInGameContinue = "НАЖМИТЕ ЛЮБУЮ КЛАВИШУ, ЧТОБЫ ПРОДОЛЖИТЬ";

	public string TutorInGameGameplayHeader = "ОПИСАНИЕ БАЗОВЫХ ЗАДАЧ CONTRACT WARS";

	public string TutorInGameGameplayHint1_1 = "Уничтожейте врагов, выполняйте задачи, зарабатывайте Очки Опыта";

	public string TutorInGameGameplayHint1_2 = "и Кредиты";

	public string TutorInGameGameplayHint2 = "Повышайте свой уровень, получайте новые звания, открывайте новое оружие и зарабатывайте Очки Умений";

	public string TutorInGameGameplayHint3 = "Улучшайте своего персонажа, открывая новые умения и способности в меню Карьеры";

	public string TutorInGameGameplayHint4 = "Выполняйте задания (W-Task, контракты, достижения) чтобы получить улучшения оружия,";

	public string DN = "дн";

	public string Buyed = "куплено";

	public string SettingsCallMortarStrike = "Минометный удар";

	public string SettingsCallSonar = "Сонар";

	public string SettingsUseSpecEquipment = "Клановая спецспособность";

	public string SettingsHideShowInterface = "Скрыть / показать интерфейс";

	public string Cancel = "Отмена";

	public string FindInFull = "Искать на заполненных";

	public string ClansInfo = "КЛАН ИНФО";

	public string ClansCreate = "СОЗДАТЬ";

	public string ClansJoin = "ВСТУПИТЬ";

	public string ClansWars = "КЛАН ВОЙНЫ";

	public string ClansManagment = "УПРАВЛЕНИЕ";

	public string ClansLeveling = "ПРОКАЧКА";

	public string ClansName = "КЛАН";

	public string ClansLead = "Кланлидер";

	public string ClansLeadYou = "(ты)";

	public string ClansStats = "Статы клана";

	public string ClansYourStats = "Статы твоего клана";

	public string ClansYourContribution = "Твой вклад в клан";

	public string ClansYourContributionHint = "двигайте ползунок для установки доли опыта";

	public string ClansExpSliderHint = "Необходимо достичь 10 уровня";

	public string ClansBalanceHint = "Необходимо достичь 20 уровня";

	public string ClansExpSliderInGameHint = "Вы находитесь в бою";

	public string ClansSize = "Кол-во бойцов";

	public string ClansVictory = "Побед в клангонках";

	public string Officers = "Офицеров";

	public string ClansYourWarrior = "Твой боец";

	public string ClansRequest1 = "ПОДАТЬ";

	public string ClansRequest2 = "ЗАЯВКУ";

	public string ClansWithdraw = "ОТОЗВАТЬ";

	public string ClansCreateLabel = "СОЗДАНИЕ КЛАНА";

	public string ClansRequestLeft = "У ВАС ОСТАЛОСЬ ЗАЯВОК: ";

	public string ClansRaceBtn = "КЛАН ГОНКА";

	public string ClansWarsBtn = "ВОЙНЫ";

	public string ClansArmoryBtn = "АРСЕНАЛ";

	public string ClansCamouflageBtn = "КАМУФЛЯЖ";

	public string ClansHistory = "ИСТОРИЯ";

	public string ClansClantag = "Клантэг";

	public string ClansClantagColor = "Цвет клантэга";

	public string ChangeNickColor = "Цвет ника";

	public string ClansClanName = "Название клана";

	public string ClansBase = "Базовый клан";

	public string ClansExtended = "Расширенный";

	public string ClansPremium = "Премиумный";

	public string ClansCreateHint1 = "макс. 5 лат. симв. (без знаков)";

	public string ClansCreateHint2 = "в веб-формате (пр. baff00)";

	public string ClansCreateHint3 = "макс. 25 симв.";

	public string ClansCreateHint4 = "на 10 человек";

	public string ClansCreateHint5 = "на 20 человек";

	public string ClansCreateHint6 = "на 50 человек";

	public string ClansManagmentDiscard1 = "ОТКЛОНИТЬ";

	public string ClansManagmentDiscard2 = "ВСЕ ЗАЯВКИ";

	public string ClansManagmentExtend = "УВЕЛИЧИТЬ";

	public string ClansManagmentLeave = "ПОКИНУТЬ";

	public string ClansManagmentRequest = "Заявки на вступление в клан";

	public string ClansManagmentCurrent = "Действующие бойцы клана";

	public string ClansBalance = "ТЕКУЩИЙ БАЛАНС КЛАНА";

	public string ClansSkillAccess = "ДОСТУП К ПОКУПКЕ У КЛАН-ЛИДЕРА";

	public string ClansMinimalTransaction = "Сумма минимального перевода:";

	public string ClansTableContribution = "Вклад в клан";

	public string ClansTableDiff = "Отличия";

	public string ClansRaceAttention = "ВНИМАНИЕ!";

	public string ClansRaceHint = "ИДЕТ КЛАНОВАЯ ГОНКА!";

	public string ClansRaceHint1 = "НЕТ ТЕКУЩЕЙ КЛАНОВОЙ ГОНКИ";

	public string ClansRaceEnding = "ОКОНЧАНИЕ:";

	public string ClansRaceExp = "Опыт в клан гонке";

	public string ClansRaceKills = "Убийств в клан гонке";

	public string ClansDisbanded = "Расформирован";

	public string ClansPopupError = "Ошибка!";

	public string ClansPopupCreate = "Создание клана";

	public string ClansPopupCreateHint1 = "Вы действительно хотите создать клан?";

	public string ClansPopupCreateHint2 = "Базовый клан за:";

	public string ClansPopupCreateHint3 = "Расширенный клан за:";

	public string ClansPopupCreateHint4 = "Премиумный клан за:";

	public string ClansPopupCreateHint5 = "Внимание! Проверьте всю введенную информацию о клане";

	public string ClansPopupCreateError1 = "Создание клана невозможно.";

	public string ClansPopupCreateError2 = "Проверьте введенную информацию о клане.";

	public string ClansPopupExtend = "Увеличение клана";

	public string ClansPopupExtendHint = "Вы действительно хотите увеличить свободное место в клане на 5 человек?";

	public string ClansPopupRequest = "Подача заявки";

	public string ClansPopupRequestFailedByOrder1 = " У вас больше нет заявок на подачу.";

	public string ClansPopupRequestFailedByOrder2 = "Количество подач заявок зависит от вашего уровня.";

	public string ClansPopupRequestFailedByVacancy1 = "Вы не можете подать заявку.";

	public string ClansPopupRequestFailedByVacancy2 = "Максимальное количество заявок в этот клан достигнуто.";

	public string ClansPopupRequestFailedByVacancy3 = "Попробуйте подать заявку позже.";

	public string ClansPopupDiscard = "Отклонение заявок";

	public string ClansPopupDiscardHint = "Вы действительно хотите отклонить все заявки в ваш клан?";

	public string ClansPopupDismiss = "Увольнение бойца";

	public string ClansPopupDismissHint1 = "Вы действительно хотите уволить бойца из вашего клана?";

	public string ClansPopupDismissHint2 = "Вклад, внесенный бойцом в клан, аннулируется.";

	public string ClansPopupLeave = "Покинуть клан";

	public string ClansPopupLeaveHint = "Вы действительно хотите покинуть клан?";

	public string ClansPopupBalance = "Пополнение баланса клана";

	public string ClansPopupBalanceHint = "Укажите, сколько денег вы хотите перевести со своего счета на клановый баланс:";

	public string ClansHistoryWho = "Кто пополнил";

	public string CreateClan = "Создание клана";

	public string CreateClanProcessing = "Производится создание клана";

	public string CreateClanComplete = "Создание клана завершено";

	public string CreateClanErr = string.Empty;

	public string ExtendClan = "Увеличение клана";

	public string ExtendClanProcessing = "Производится увеличение клана";

	public string ExtendClanComplete = "Увеличение клана завершено";

	public string DeleteAllRequest = "Отклонение заявок";

	public string DeleteAllRequestProcessing = "Производится отклонение заявок";

	public string DeleteAllRequestComplete = "Заявки отклонены";

	public string KickFromClan = "Увольнение бойца";

	public string KickFromClanProcessing = "Производится увольнение бойца";

	public string KickFromClanComplete = "Боец уволен";

	public string SendRequest = "Подача заявки";

	public string SendRequestProcessing = "Производится подача заявки";

	public string SendRequestComplete = "Заявка подана";

	public string RevokeRequest = "Отклонение заявки";

	public string RevokeRequestProcessing = "Производится отклонение заявки";

	public string RevokeRequestComplete = "Заявка отклонена";

	public string AcceptRequest = "Подтверждение заявки";

	public string AcceptRequestProcessing = "Производится подтверждение заявки";

	public string AcceptRequestComplete = "Заявка принята";

	public string DeleteRequest = "Отклонение заявки";

	public string DeleteRequestProcessing = "Производится отклонение заявки";

	public string DeleteRequestComplete = "Заявка отклонена";

	public string ExitClan = "Покинуть клан";

	public string ExitClanProcessing = "Происходить выход из клана";

	public string ExitClanComplete = "Вы покинули клан";

	public string ClanListLoading = "Список кланов";

	public string ClanListLoadingDesc = "Идет загрузка списка кланов";

	public string ClanListLoadingFin = "Список кланов загружен";

	public string ClanListLoadingErrDesc = "Список кланов не загружен";

	public string ClanDetailLoading = "Информация о клане";

	public string ClanDetailLoadingDesc = "Идет загрузка информации о клане";

	public string ClanDetailLoadingFin = "Информация о клане загружена";

	public string ClanDetailLoadingErrDesc = "Информация о клане не загружена";

	public string ClansCheck = "проверка...";

	public string ClansAvailable = "доступно";

	public string ClansUnavailable = "недоступно";

	public string CurrentColor = "Текущий цвет";

	public string ClansHomePage = "Штаб-квартира (ссылка)";

	public string ClansHomePageHint = "Пример: http://contractwarsgame.com/ макс. 100 симв.";

	public string ClansHeadquarters1 = "ШТАБ";

	public string ClansHeadquarters2 = "КВАРТИРА";

	public string ClansLeader = "лидер";

	public string ClansLieutenant = "заместитель";

	public string ClansOfficer = "офицер";

	public string ClansContractor = "боец";

	public string ClansNotInClan = "не состоит в клане";

	public string ClansLeaderShort = "ГЛ";

	public string ClansLieutenantShort = "З";

	public string ClansOfficerShort = "ОФ";

	public string Earn = "вклад";

	public string Role = "роль";

	public string ClansEditPopupHeader = "Редактирование клана";

	public string ClansSetLeaderPopupHeader = "Назначение главы клана (кланлидера)";

	public string ClansSetLtPopupHeader = "Назначение заместителя";

	public string ClansSetOfficerPopupHeader = "Назначение офицера";

	public string ClansDismissLtPopupHeader = "Снятие заместителя с должности";

	public string ClansDismissOfficerPopupHeader = "Снятие офицера с должности";

	public string ClansSetLeaderPopupBody = "Вы действительно хотите назначить нового кланлидера?";

	public string ClansSetLtPopupBody = "Вы действительно хотите назначить нового заместителя?";

	public string ClansDismissLtPopupBody = "Вы действительно хотите снять с должности заместителя?";

	public string ClansSetOfficerPopupBody = "Вы действительно хотите назначить нового офицера?";

	public string ClansDismissOfficerPopupBody = "Вы действительно хотите снять с должности офицера?";

	public string ClansSetLeaderPopupHint = "Кланлидер имеет полные возможности по управлению кланом и его прокачкой.";

	public string ClansSetLtPopupHint = "Заместитель может все, кроме редактирования инфо о клане и смены главы и заместителя.";

	public string ClansSetOfficerPopupHint = "Офицеров может быть несколько. Они могут принимать или отклонять новых бойцов.";

	public string ClansEditMessagePopup = "Редактирование сообщения";

	public string ClansEditMessageCharactersleft = "Символов осталось";

	public string ClansDefaultMessage = "Кликните для редактирования сообщения";

	public string ClansError1001 = "Недостаточно полномочий.";

	public string ClansError1002 = "Неверный ID игрока.";

	public string ClansError1003 = "Игрок уже состоит в клане.";

	public string ClansError1004 = "В клане нет свободных мест.";

	public string ClansError1005 = "Нельзя удалить лидера.";

	public string ClansError1006 = "Игрок не состоит в клане.";

	public string ClansError1007 = "Вы не можите назначить себя.";

	public string ClansError1008 = "Не кланлидер.";

	public string ClansError1009 = "Неверный ID клана.";

	public string ClansError1010 = "Недостаточно GP в казне клана.";

	public string ClansError1011 = "Игрок уже является заместителем.";

	public string ClansError1012 = "Вы не лидер и не заместитель.";

	public string ClansError1013 = "Достигнуто максимальное количество офицеров.";

	public string ClansError1014 = "Игрок уже является офицером.";

	public string ClansError1015 = "Вы не можете разжаловать себя.";

	public string ClansError1016 = "Игрок не заместитель.";

	public string ClansError1017 = "Игрок не офицер.";

	public string ClansError1018 = "Already edited.";

	public string ClansError1019 = "Неверный формат цвета.";

	public string ClansError1020 = "Неверный формат ссылки.";

	public string ClansError1100 = "Ошибка базы данных.";

	public string NotEnoughWarriorTasks = "Недостаточно бойцов для выполнения задач";

	public string NotEnoughWarriorExp = "Недостаточно бойцов для получения опыта";

	public string Reward = "Награда";

	public string And = "и";

	public string For = "На";

	public string GotAchievement0 = "I've got an achievement";

	public string GotAchievement1 = "in Contract Wars online FPS here, on facebook!";

	public string Roulette = "Рулетка";

	public string RouletteTries = "Попыток";

	public string RouletteDescription = "каждый день вам дается максимум до двух бесплатных попыток крутить рулетку";

	public string RouleteTriesLeft = "Осталось попыток";

	public string RouletteTriesAdd = "Добавить попыток";

	public string RouletteRoll = "Крутить";

	public string RouletteWin = "Вы выиграли";

	public string RouletteWinSpecial = "Вы выиграли спецприз";

	public string RouletteWinSkill = "Вы выиграли умение";

	public string RouletteWinWeapon = "Вы выиграли оружие";

	public string RouletteLose = "Ничего";

	public string RouletteTryAgain = "Попробуйте ещё раз!";

	public string RouletteTriesEnded = "У вас кончились попытки";

	public string RouletteWaitOrBuy = "Дождитесь следующего дня, либо купите попытки за GP";

	public string RouletteSkill = "УМЕНИЕ";

	public string RouletteWeapon = "ОРУЖИЕ";

	public string RoulettePopupHeader = "Покупка попытки";

	public string RoulettePopupBody = "Вы действительно хотите купить попытку?";

	public string RouletteCamo = "Вы выиграли камуфляж";

	public string RouletteAttempt = "Вы получаете еще одну попытку";

	public string RouletteOneAttempt = "Попытка";

	public string RouletteCamouflage = "Камуфляж";

	public string DataBaseFailure = "Сбой базы данных";

	public string LevelFailure = "Ваш уровень не соответствует требованиям данной игры";

	public string LeagueRank = "Ранг";

	public string LeaguePlace = "место";

	public string LeagueLP = "очки LP";

	public string LeagueWins = "победы";

	public string LeagueDefeats = "пораж.";

	public string LeagueLeaves = "выходы";

	public string LeagueRatio = "w. ratio";

	public string LeagueRules = "ПРАВИЛА ЛИГИ";

	public string LeagueCurrentPrizes = "ПРИЗЫ ЗА ТЕКУЩИЙ СЕЗОН";

	public string LeaguePastPrizes = "ПРИЗЫ ЗА ПРОШЕДШИЙ СЕЗОН";

	public string LeagueFuturePrizes = "ПРИЗЫ ЗА БУДУЩИЙ СЕЗОН";

	public string LeagueRating = "РЕЙТИНГ ЛИГИ";

	public string LeagueSearchGame = "НАЙТИ ИГРУ";

	public string LeagueCancel = "ОТМЕНА";

	public string LeagueBoosters = "Бустеры";

	public string LeagueSeasonEnd = "ДО КОНЦА СЕЗОНА";

	public string LeagueSeasonBreak = "ПЕРЕРЫВ";

	public string LeagueRatingHeaderLvl = "Ур.";

	public string LeagueRatingHeaderNameNick = "Имя и никнейм";

	public string LeagueRatingHeaderLP = "Очки LP";

	public string LeagueRatingHeaderWins = "Поб.";

	public string LeagueRatingHeaderDefeats = "Пор.";

	public string LeagueRatingHeaderLeaves = "Вых.";

	public string LeagueSearching = "ПОИСК ИГРЫ";

	public string LeagueInQueue = "В ОЧЕРЕДИ:";

	public string LeaguePlaying = "ИГРАЕТ:";

	public string LeagueAdBoosters = "Покупай особые бустеры на игры лиги и побеждай";

	public string LeagueGameReady = "ВАША ИГРА ГОТОВА!";

	public string LeagueAccept = "ПРИНЯТЬ!";

	public string LeagueMap = "КАРТА:";

	public string LeagueMode = "РЕЖИМ:";

	public string LeagueMapLoading = "ЗАГРУЗКА КАРТЫ";

	public string LeagueGameStarted = "ИГРА НАЧАЛАСЬ";

	public string LeagueWaitingPlayers = "ОЖИДАНИЕ ИГРОКОВ";

	public string LeagueMatchStart = "НАЧАЛО МАТЧА";

	public string LeagueGoneGameResult = "РЕЗУЛЬТАТЫ ПРОШЕДШЕЙ ИГРЫ";

	public string LeagueYourTeamWon = "ВАША КОМАНДА ПОБЕДИЛА";

	public string LeagueYourTeamLose = "ВАША КОМАНДА ПРОИГРАЛА";

	public string LeagueTie = "НИЧЬЯ";

	public string LeagueShare = "ЗАПОСТИТЬ";

	public string LeagueNext = "ДАЛЕЕ";

	public string LeaguePointLeft = "ОСТАЛОСЬ LP ДО";

	public string LeagueYouLeave = "ВЫ ВЫШЛИ ИЗ ИГРЫ";

	public string LeagueNotAvailable = "НЕ ДОСТУПНО";

	public string LeaguePrizes = "ПРИЗЫ";

	public string LeagueNickname = "Никнейм";

	public string LeagueKills = "Убийств";

	public string LeagueDeaths = "Смертей";

	public string LeagueAssists = "Помощи";

	public string LeagueUnknown = "НЕИЗВЕСТНО.";

	public string LeagueOffSeason = "ИДЕТ МЕЖСЕЗОННЫЙ ПЕРЕРЫВ.";

	public string LeagueWinners = "ПОБЕДИТЕЛИ ПРОШЛОГО СЕЗОНА";

	public string LeaguePopupFirst = "1-ОЕ";

	public string LeaguePopupSecond = "2-ОЕ";

	public string LeaguePopupThird = "3-Е";

	public string LeaguePopupYourResults = "ваши результаты";

	public string LeaguePopupYourRewards = "ваши награды";

	public string LeaguePopupCongrats = "Поздравляем! Вы заняли призовое место лиги!";

	public string LeagueCurrent = "Текущий";

	public string LeaguePast = "Прошедший";

	public string LeagueFuture = "Будущий";

	public string LeagueNotification1 = "'CW Лига' находится на этапе бета-тестирования.";

	public string LeagueNotification2 = "Возможны возникновения багов и неполадок в рамках режима лиг.";

	public string League = "CW Лига";

	public string LeagueUpper = "CW ЛИГА";

	public string LeagueLoading = "Идет загрузка CW лиги";

	public string LeagueAvailableHintStart = "Необходимо достичь";

	public string LeagueAvailableHintEnd = "уровня";

	public string Hours = "ч";

	public string HightPacketLoss = "плохое соединение";

	public string HighPing = "высокий пинг";

	public string GettingServerList = "ПОЛУЧЕНИЕ СПИСКА ИГР";

	public string Sorting = "ИДЕТ СОРТИРОВКА";

	public string GamelistIsNotAvailable = "НЕТ ДОСТУПНЫХ ИГР";

	public string KillStreak = "Серия убийств";

	public string WeatherEffects = "Погодные эффекты";

	public string UnityCaching = "Использовать кэширование";

	public string ProKillScreenShotSetting = "Прокилл/легендари килл";

	public string QuadKillScreenShotSetting = "Квадкилл";

	public string LevelUpScreenShotSetting = "Взятие нового уровня";

	public string AchievementScreenShotSetting = "Получение достижения/в-таска";

	public string AutoScreenshotAt = "Автоскриншоты:";

	public string GoFullscreen = "на полный экран";

	public string FriendsShort = "Др";

	public string FriendsOne = "друг";

	public string FriendsSeveral = "друзей";

	public string AddToFavorites = "Добавление в избранное";

	public string RemoveFromFavorites = "Удаление из избранного";

	public string AddToFavoritesQuestion = "Вы действительно хотите добавить в избранное этого игрока?";

	public string AddToFavoritesHint = "Вы сможете отслеживать его в рейтинге и списке игр";

	public string RemoveFromFavoritesQuestion = "Вы действительно хотите убрать из избранного этого игрока?";

	public string AllowToAddMe = "Разрешить добавлять меня в избранное";

	public string AddToFavoritesLimitReached = "Максимальное количество игроков в избранном (200) достигнуто. Удалите кого-нибудь из своего списка избранных игроков и попробуйте еще раз.";

	public string AddToFavoritesDeniedByUser = "Игрок запретил добавлять себя в избранное.";

	public string HintRatingBtnTop = "Топ 300";

	public string SeasonTop = "Сезон Топ 300";

	public string Season = "СЕЗОН";

	public string HintRatingBtnHardcore = "Топ хардкор";

	public string HintRatingBtnTopOnline = "Топ онлайн";

	public string HintRatingBtnTopFriends = "Топ друзей";

	public string HintRatingBtnTopYourPosition = "Ваша позиция";

	public string HintRatingBtnFavorites = "Избранное";

	public string HintRatingBtnRefresh = "Обновить";

	public string HintRatingBtnInfo = "Сводка";

	public string HintRatingBtnAddToFavorites = "В избранное";

	public string WatchlistLoadingTitle = "Загрузка избранного";

	public string WatchlistLoadingBody = "Идет загрузка списка избранных игроков";

	public string WatchlistLoadedBody = "Список избранных загржен";

	public string BankTransactions = "История переводов";

	public string BankTransactionsLoading = "Идет загрузка истории переводов";

	public string BankTransactionsLoaded = "Загрузка истории переводов закончена";

	public string RepairAllWeaponPopupHeader = "Починка всего оружия";

	public string RepairAllWeaponPopupBody1 = "Вы действительно хотите починить все оружие?";

	public string RepairAllWeaponPopupBody2 = "Стоимость ремонта";

	public string ProfileReset = "Сброс профиля";

	public string ProfileResetNotification = "Сброс профиля доступен игрокам с 20 по 59 уровень";

	public string ProfileResetConfirmation0 = "Вы действительно хотите сбросить профиль?";

	public string ProfileResetConfirmation1 = "Внимание! Весь прогресс будет потерян.";

	public string ProfileResetConfirmation2 = "При злоумышленном обнулении профиля, его можно будет восстановить";

	public string DownloadWeapons = "Загружается оружие";

	public string WeaponsLoaded = "Все оружие загружено";

	public string DownloadMaps = "Загружаются карты";

	public string MapsLoaded = "Все карты загружены";

	public string ReceivingInformation = "Получение информации о кэше";

	public string ErrorDownloadingContent = "Часть контента не загрузилась";

	public string WeaponSizeLoaded = "Оружие ";

	public string SizeTotal = "Из ";

	public string DownloadAllWeapons = "Загрузить все оружие";

	public string MapsSizeLoaded = "Карты ";

	public string DownloadAllMaps = "Звгрузить все карты";

	public string MasteringPopupMetaBuyHeader = "Покупка метауровня";

	public string MasteringPopupMetaBuyBody = "Вы действительно хотите купить метауровень?";

	public string MasteringPopupModBuyHeader = "Покупка мода";

	public string MasteringPopupModBuyBody = "Вы действительно хотите купить мод?";

	public string Save = "Сохранить";

	public string MasteringPopupSaveModHeader = "Сохранение";

	public string MasteringPopupSaveModProcess = "Идет сохранение модификаций";

	public string MasteringPopupSaveModComplete = "Сохранение модификаций завершено";

	public string MasteringPopupSaveModError = "При сохранении модификаций произошла ошибка";

	public string MasteringPopupModBuyProcess = "Доставка мода";

	public string MasteringPopupModBuyComplete = "Мод доставлен";

	public string MasteringPopupMetaBuyProcess = "Получаем доступ к мета-уровню";

	public string MasteringPopupMetaBuyComplete = "Доступ к мета-уровню получен";

	public string MasteringNotEnoughMp = "Недостаточно MP";

	public string NotEnoughGp = "Недостаточно GP";

	public string NotEnoughCr = "Недостаточно CR";

	public string Sight = "Прицел";

	public string MuzzleDevice = "Дульное устройство";

	public string TacticalDevice = "Тактическое устройство";

	public string AmmoType = "Тип боеприпасов";

	public string ModSlotUnavailable = "Слот недоступен";

	public string MasteringWtaskHint = "Для начала кастомизации выполните w-task";

	public string MasteringWeaponExp = "Опыт на данном оружии";

	public string WeaponCustomization = "Кастомизация оружия";

	public string MpBuyError = "При попытке купить MP произошла ошибка";

	public string Purchase = "купить";

	public string GetFree = "получить";

	public string FreeCamouflage = "Вы можете получить этот камуфляж бесплатно";

	public string PopupCamouflageBuyHeader = "Покупка камуфляжа";

	public string PopupCamouflageBuyBody = "Вы действительно хотите купить камуфляж?";

	public string PopupCamouflageBuyComplete = "Камуфляж доставлен";

	public string PopupCamouflageBuyProcess = "Доставка камуфляжа";

	public string Equipped = "ВЫБРАН";

	public string SortByName = "сортировать по имени";

	public string SortByPrice = "сортировать по цене";

	public string RouletteDiscount1 = "Вы выиграли бонус к GP на ";

	public string RouletteDiscount2Part1 = "Получите ";

	public string RouletteDiscount2Part2 = " к сумме GP один раз при следующем пополнении баланса";

	public string RouletteDiscount3Part1 = "через ";

	public string RouletteDiscount3Part2 = " или после платежа бонус будет аннулирован";

	public string Bonus = "БОНУС";

	public string Achievement = "Достижение";

	public string StandaloneLoginCaption = "Войдите в учетную запись";

	public string StandaloneMailTextFieldCaption = "Email пользователя";

	public string StandalonePassTextFieldCaption = "Пароль";

	public string StandaloneSignUp = "Регистрация";

	public string StandaloneSignIn = "Войти";

	public string WrongLoginData = "Неправильный Email пользователя или пароль";

	public string ShowPassword = "Показать пароль";

	public string RetypePassword = "Пожалуйста введите пароль повторно";

	public string LoginAttemptsExceeded = "Лимит попток превышен. Следующая попытка через: ";

	public string Seconds = "секунд";

	public string UnknownReasonLoginFail = "Ошибка входа: неизвестная причина.";

	public string TransferProfile = "ПРИВЯЗАТЬ ПРОФИЛЬ";

	public string ProfileTransferedSuccessfully = "Профиль перенесен. Хэш для регистрации: ";

	public string ProfileAlreadyTransfered = "Профиль уже перенесен";

	public string ProfileTransferError = "Ошибка переноса профиля";

	public string NewLevel = "НОВЫЙ УРОВЕНЬ";

	public string PressToPost = "Нажмите чтобы запостить";

	public string Copy = "СКОПИРОВАТЬ";

	public string Exit = "ВЫХОД";

	public string VersionCheckCaption = "Проверка версии";

	public string VersionCheckDescription = "Доступна новая версия игры. Перезапустите лаунчер, чтобы скачать";

	public string Language = "Язык";

	public string RusLanguage = "Русский";

	public string EngLanguage = "Английский";

	public string EspLanguage = "Испанский";

	public string SavePassword = "Сохранить пароль";

	public string AreYouSure = "ВЫ УВЕРЕНЫ?";

	public string[] AwardsHints = new string[16]
	{
		"Альфа-тестер", "Бета-тестер", "Разработчик", "Забанен", "Особая благодарность от разработчиков", "Блэк Дивижен", "Первое место в сезоне", "TOP 10 сезона", "TOP 50 сезона", "TOP 100 сезона",
		"TOP 300 сезона", "Первое место в хардкор сезоне", "TOP 10 хардкор сезона", "TOP 50 хардкор сезона", "TOP 100 хардкор сезона", "TOP 300 хардкор сезона"
	};

	public string SeasonAward = "Сезонная награда";

	public string SeasonAwardDescription = "По результатам сезонной гонки вы получаете награду:";

	public string MipmapCheckFailCaption = "Ошибка запуска игры";

	public string MipmapCheckFailDescription = "Было обнаружено изменение настроек графики, при помощи стороннего ПО.";

	public string HopsKeyWonCaption = "Вы выиграли ключ от Hired Operations!";

	public string HopsKeyWonDescription = "Поздравляем, вы выиграли ключ Hired Ops, активируйте его в Steam, чтобы начать играть!\n\n";

	public string HopsActivationInstruction = "Инструкция по активации";

	public virtual ELanguage Lang => ELanguage.RU;

	public virtual void SetLanguage()
	{
	}

	public string GetField(string name)
	{
		FieldInfo fieldInfo = null;
		fieldInfo = GetType().GetField(name);
		if (fieldInfo != null)
		{
			return (string)fieldInfo.GetValue(this);
		}
		return string.Empty;
	}

	public void ReAssembleMass()
	{
		CarrClassName = new string[6] { CarrClassName_Scout, CarrClassName_Shtormtrooper, CarrClassName_Destroyer, CarrClassName_Sniper, CarrClassName_Armorer, CarrClassName_Careerist };
		GameModeDescription = new string[4] { GameModeDescription_DM, GameModeDescription_TDS, GameModeDescription_TE, GameModeDescription_TC };
		QuickGameDescrCutted = new string[2] { QuickGameDescrCutted_0, QuickGameDescrCutted_1 };
		MHGtabs = new string[4] { MHGtabs_Menu, MHGtabs_Weapons, MHGtabs_Skills, MHGtabs_Battle };
		MHGDescr = new string[86]
		{
			MHGDescr_0, MHGDescr_1, MHGDescr_2, MHGDescr_3, MHGDescr_4, MHGDescr_5, MHGDescr_6, MHGDescr_7, MHGDescr_8, MHGDescr_9,
			MHGDescr_10, MHGDescr_11, MHGDescr_12, MHGDescr_13, MHGDescr_14, MHGDescr_15, MHGDescr_16, MHGDescr_17, MHGDescr_18, MHGDescr_19,
			MHGDescr_20, MHGDescr_21, MHGDescr_22, MHGDescr_23, MHGDescr_24, MHGDescr_25, MHGDescr_26, MHGDescr_27, MHGDescr_28, MHGDescr_29,
			MHGDescr_30, MHGDescr_31, MHGDescr_32, MHGDescr_33, MHGDescr_34, MHGDescr_35, MHGDescr_36, MHGDescr_37, MHGDescr_38, MHGDescr_39,
			MHGDescr_40, MHGDescr_41, MHGDescr_42, MHGDescr_43, MHGDescr_44, MHGDescr_45, MHGDescr_46, MHGDescr_47, MHGDescr_48, MHGDescr_49,
			MHGDescr_50, MHGDescr_51, MHGDescr_52, MHGDescr_53, MHGDescr_54, MHGDescr_55, MHGDescr_56, MHGDescr_57, MHGDescr_58, MHGDescr_59,
			MHGDescr_60, MHGDescr_61, MHGDescr_62, MHGDescr_63, MHGDescr_64, MHGDescr_65, MHGDescr_66, MHGDescr_67, MHGDescr_68, MHGDescr_69,
			MHGDescr_70, MHGDescr_71, MHGDescr_72, MHGDescr_73, MHGDescr_74, MHGDescr_75, MHGDescr_76, MHGDescr_77, MHGDescr_78, MHGDescr_79,
			MHGDescr_80, MHGDescr_81, MHGDescr_82, MHGDescr_83, MHGDescr_84, MHGDescr_85
		};
		PointName = new string[5] { PointName_none, PointName_Base, PointName_Lighthouse, PointName_Station, PointName_Tunnel };
		ClassName = new string[6] { CarrClassName_Scout, CarrClassName_Shtormtrooper, CarrClassName_Destroyer, CarrClassName_Sniper, CarrClassName_Armorer, CarrClassName_Careerist };
		GameModeDescrCutted = new string[4, 2]
		{
			{ GameModeDescrCutted_DM_0, GameModeDescrCutted_DM_1 },
			{ GameModeDescrCutted_TDS_0, GameModeDescrCutted_TDS_1 },
			{ GameModeDescrCutted_TE_0, GameModeDescrCutted_TE_1 },
			{ GameModeDescrCutted_TC_0, GameModeDescrCutted_TC_1 }
		};
		HallOfFameHeader = new string[12]
		{
			HallOfFameHeader_BestPoints, HallOfFameHeader_BestWins, HallOfFameHeader_BestAchievements, HallOfFameHeader_BestHeadshots, HallOfFameHeader_BestKD, HallOfFameHeader_BestAccuracy, HallOfFameHeader_BestPumped, HallOfFameHeader_BestBuyer, HallOfFameHeader_BestOnlineTime, HallOfFameHeader_BestContracts,
			HallOfFameHeader_BestProKills, HallOfFameHeader_BestAssistant
		};
	}

	public virtual string PressM(KeyCode button)
	{
		return string.Empty;
	}

	public virtual string Press3Mortar(KeyCode button)
	{
		return string.Empty;
	}

	public virtual string PressMouse2(KeyCode button)
	{
		return string.Empty;
	}
}
