# Spanish translation sources

- `data_tr.json`: the English texts of the game tables (setting/get*En), in order; `d_1.txt` … `d_8.txt`: their Spanish
  versions, `index|text` per line. `*En.json`: the English tables they came from.
- The shipped files are `CW_Godot/data/lang/es/*.json` (tables + `ui.json`) and `ESLang.cs`. A few entries were shortened
  there afterwards to fit the UI (stat labels, booster names, weapon-name fixes), so edit the shipped files directly.
- `splash_es.py`: the Spanish map loading pictures (`CW_Godot/data/lang/es/levelsplash/`), made from the CDN `img/levelsplash/*.jpg`: erases the baked-in Russian text and draws the Spanish title/description. Texts and positions are in the script; rerun `python3 _tools/lang_es/splash_es.py [names...]`.
- `help_es.py`: the Spanish Help-screen pictures (`CW_Godot/data/lang/es/help/`), made from the CDN `img/help/help_*.png`: each Russian label (box, Spanish text, size in the script) is erased and redrawn. `--debug` (with `HELP_DEBUG_DIR`) writes the found text boxes.
- `weapons_names_es.py`: weapon names in `WeaponsEs.json` in Spanish word order ("IZH-43 shotgun" -> "Escopeta IZH-43"), ammo strings, "Silenced"/"Sniper" variant labels. Idempotent; run from the repo root.
- `mods_es.py`: `data/lang/es/ModsEs.json`, Spanish names/short names/descriptions of weapon mods and camos by mod id, from the recorded `customization/player/main_load` reply (the server sends them in Russian or English to every language). Russian texts are hand-translated in the script; English camo/attachment names get the generic word in Spanish ("X pattern" -> "Patrón X"). The script stops on a Russian text it has no translation for.
- `league_logo_es.py`: `CW_Godot/data/lang/es/textures/league_logo.png`, the league logo with "LIGA" instead of the baked-in "ЛИГА" (the original art, shown in every language): the word is erased from the stripe background and redrawn in the title font at 4x, scaled to the original size. Loaded with `SpanishText.Texture` (LeagueGUI/TopFrame).
