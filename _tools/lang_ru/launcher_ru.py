#!/usr/bin/env python3
"""Russian launcher texts -> CW_Godot/data/lang/ru/launcher.json (English phrase as the launcher code writes it -> Russian).
Loaded by SpanishText.ApplyLocale(ELanguage.RU): SpanishText.L/F and Godot's auto-translation of launcher controls.
The game itself is Russian through RUSLang; this table is only the port's launcher."""
import json, os

RU = {
    # sections, buttons, fields
    "Server": "Сервер",
    "Game files": "Файлы игры",
    "Email": "Эл. почта",
    "Password": "Пароль",
    "Status": "Статус",
    "Official": "Официальный",
    "Remastered": "Remastered",
    "Browse…": "Обзор…",
    "Check again": "Проверить снова",
    "Cancel": "Отмена",
    "Continue anyway": "Всё равно продолжить",
    "Install here": "Установить сюда",
    "Download": "Скачать",
    "Continue": "Продолжить",
    "Back": "Назад",
    "Show game": "Показать игру",
    "Log in": "Войти",
    "Remember password": "Запомнить пароль",
    "Saved password": "Сохранённый пароль",
    "Create an account": "Создать аккаунт",
    "Install folder": "Папка установки",
    "ENTER": "ВОЙТИ",
    # weapon reel caption (the weapon's kind)
    "ASSAULT RIFLE": "ШТУРМОВАЯ ВИНТОВКА",
    "SNIPER RIFLE": "СНАЙПЕРСКАЯ ВИНТОВКА",
    "MARKSMAN RIFLE": "ВИНТОВКА МЕТКОГО СТРЕЛКА",
    "CARBINE": "КАРАБИН",
    "SUBMACHINE GUN": "ПИСТОЛЕТ-ПУЛЕМЁТ",
    # game files
    "Choose where to install Contract Wars.": "Выберите, куда установить Contract Wars.",
    "needs about {0} while installing, {1} after": "нужно около {0} при установке, {1} после",
    "Game files: ": "Файлы игры: ",
    "Free on this drive: {0}  ·  the game {1}.": "Свободно на диске: {0}  ·  игре {1}.",
    "Enter a full folder path.": "Укажите полный путь к папке.",
    "Can't install there: ": "Туда установить нельзя: ",
    "Checking game files…": "Проверка файлов игры…",
    "All {0} game files are installed ({1}).": "Все {0} файлов игры установлены ({1}).",
    "{0} of {1} game files are missing ({2} to download).": "Не хватает {0} из {1} файлов игры ({2} для загрузки).",
    "{0} file(s) could not be downloaded: ": "Не удалось скачать файлов: {0}: ",
    "Converting game files…": "Преобразование файлов игры…",
    "into ": "в ",
    "{0} file(s) could not be converted; the downloaded files are kept.": "Не удалось преобразовать файлов: {0}; скачанные файлы сохранены.",
    "All game files are converted. Removed {0} downloaded files ({1}).": "Все файлы игры преобразованы. Удалено скачанных файлов: {0} ({1}).",
    "Converted {0} files. {1} downloaded files have no converter yet and are kept.": "Преобразовано файлов: {0}. Для {1} скачанных файлов пока нет конвертера, они сохранены.",
    "Converting game files… {0} of {1}  ({2})": "Преобразование файлов игры… {0} из {1}  ({2})",
    "Downloading… {0} of {1}  ({2} of {3} files)": "Загрузка… {0} из {1}  ({2} из {3} файлов)",
    "{0}/s  ·  from the original CDN into {1}": "{0}/с  ·  с оригинального CDN в {1}",
    "from the original CDN into ": "с оригинального CDN в ",
    "The game's file list is missing.": "Нет списка файлов игры.",
    "File list unreadable: ": "Не удалось прочитать список файлов: ",
    "Check failed: ": "Ошибка проверки: ",
    "Download failed: ": "Ошибка загрузки: ",
    # login
    "New here? Log in with your original Contract Wars email to bring your profile over, or start fresh.":
        "Впервые здесь? Войдите с почтой от оригинального Contract Wars, чтобы перенести профиль, или начните заново.",
    "Enter your email.": "Введите эл. почту.",
    "Enter your password.": "Введите пароль.",
    "Signing in…": "Вход…",
    "Starting the game…": "Запуск игры…",
    "Signed in. Loading your profile…": "Вход выполнен. Загрузка профиля…",
    "Wrong email or password.": "Неверная почта или пароль.",
    "Too many attempts. Try again in {0} s.": "Слишком много попыток. Повторите через {0} с.",
    "Your saved password has expired. Type your password.": "Срок сохранённого пароля истёк. Введите пароль.",
    "Login failed: the official server didn't accept it or couldn't be reached.": "Не удалось войти: официальный сервер не принял вход или недоступен.",
    "Login failed: no answer from the Remastered server at {0}. Is it running?": "Не удалось войти: сервер Remastered по адресу {0} не отвечает. Он запущен?",
    "Still waiting for the server…": "Всё ещё ждём сервер…",
    "The profile is taking long to load. \"Show game\" shows the game's own screen.":
        "Профиль долго загружается. «Показать игру» откроет экран самой игры.",
    # import dialog
    "No account for {0} on {1}": "Нет аккаунта {0} на сервере {1}",
    "Import your original progress?": "Перенести оригинальный прогресс?",
    "Do you want to bring your progress from the original Contract Wars servers?": "Перенести ваш прогресс с оригинальных серверов Contract Wars?",
    "Enter your original Contract Wars email and password in the fields on the login screen, then press Import.":
        "Введите почту и пароль от оригинального Contract Wars в поля на экране входа и нажмите «Перенести».",
    "Put your ORIGINAL Contract Wars password in the password field on the login screen (it may differ from your password here), then press Import. Keep fresh continues with your current profile.":
        "Введите ОРИГИНАЛЬНЫЙ пароль Contract Wars в поле пароля на экране входа (он может отличаться от пароля здесь) и нажмите «Перенести». «Оставить новый» продолжит с текущим профилем.",
    "IMPORT MY PROFILE: this server uses the email and password you entered once, to sign in to the original servers and copy your profile (level, stats, money, weapons and mastery). They are not kept for anything else: this server stores only a salted hash of your password, which becomes your password here too. Clan membership does not carry over.":
        "ПЕРЕНЕСТИ ПРОФИЛЬ: сервер один раз использует введённые почту и пароль, чтобы войти на оригинальные серверы и скопировать ваш профиль (уровень, статистику, деньги, оружие и мастерство). Больше они ни для чего не используются: сервер хранит только солёный хеш пароля, и он же становится вашим паролем здесь. Членство в клане не переносится.",
    "START FRESH: a new profile on this server with this email and password.": "НАЧАТЬ ЗАНОВО: новый профиль на этом сервере с этой почтой и паролем.",
    "Import my profile": "Перенести профиль",
    "Start fresh": "Начать заново",
    "START FRESH": "НАЧАТЬ ЗАНОВО",
    "Keep fresh": "Оставить новый",
    "KEEP FRESH": "ОСТАВИТЬ НОВЫЙ",
    "Type your password on the login page first (a saved password can't be used here).": "Сначала введите пароль на экране входа (сохранённый пароль здесь не подходит).",
    "Signing in to the original servers and copying your profile…": "Вход на оригинальные серверы и копирование профиля…",
    "Creating your account…": "Создание аккаунта…",
    "The original servers didn't accept that password. Put your original Contract Wars password in the password field and press Import, or Keep fresh.":
        "Оригинальные серверы не приняли этот пароль. Введите оригинальный пароль Contract Wars в поле пароля и нажмите «Перенести» или «Оставить новый».",
    "The original servers didn't accept that email and password. Check them and press Import to try again, or press Start fresh to create a new account with this email now — a fresh account can still import later, the next time you log in here.":
        "Оригинальные серверы не приняли эту почту и пароль. Проверьте их и нажмите «Перенести», чтобы попробовать снова, или «Начать заново», чтобы сейчас создать новый аккаунт с этой почтой — перенести прогресс можно и позже, при следующем входе здесь.",
    "Couldn't create the account: ": "Не удалось создать аккаунт: ",
    "Import failed: ": "Ошибка переноса: ",
    "Profile imported. Loading…": "Профиль перенесён. Загрузка…",
    "Profile imported": "Профиль перенесён",
    "Account created": "Аккаунт создан",
    ". Signing in…": ". Вход…",
    "couldn't sign in to your account here": "не удалось войти в ваш аккаунт здесь",
    "the server answered {0}": "сервер ответил {0}",
    "no answer from the server": "сервер не отвечает",
    # update popup (Launcher.Update.cs, Updater.cs)
    "Update available": "Доступно обновление",
    "Version {0} is out (you have {1}). Update now? The game downloads it and restarts by itself.": "Вышла версия {0} (у вас {1}). Обновить сейчас? Игра скачает её и перезапустится сама.",
    "Update now": "Обновить",
    "Open download page": "Страница загрузки",
    "Skip this version": "Пропустить версию",
    "Later": "Позже",
    "Try again": "Повторить",
    "Installing… the game restarts by itself.": "Установка… игра перезапустится сама.",
    "Preparing…": "Подготовка…",
    "Checking the download…": "Проверка загрузки…",
    "Downloading…": "Загрузка…",
    "Unpacking…": "Распаковка…",
    "Can't write to the game's folder: ": "Нет доступа на запись в папку игры: ",
    "The release has no checksum for this download.": "У выпуска нет контрольной суммы для этой загрузки.",
    "The download is damaged (checksum mismatch). Try again.": "Загрузка повреждена (контрольная сумма не совпадает). Попробуйте снова.",
    "The download has no game in it.": "В загрузке нет игры.",
    "Update cancelled.": "Обновление отменено.",
    "Update failed: ": "Ошибка обновления: ",
}

out = os.path.join(os.path.dirname(__file__), "..", "..", "CW_Godot", "data", "lang", "ru", "launcher.json")
with open(out, "w", encoding="utf-8") as f:
    json.dump(RU, f, ensure_ascii=False, indent=1)
print(len(RU), "phrases ->", os.path.normpath(out))
