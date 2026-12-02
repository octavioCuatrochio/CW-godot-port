#!/usr/bin/env python3
"""Spanish weapon names in data/lang/es/WeaponsEs.json: the server's English names ("IZH-43 shotgun",
"AK-12 assault rifle") become Spanish word order ("Escopeta IZH-43", "Fusil de asalto AK-12"); ammo strings
and the "Silenced"/"Sniper"/"SMG" variant labels too. Model names stay as they are. Idempotent."""
import json, re, sys
P = sys.argv[1] if len(sys.argv) > 1 else 'CW_Godot/data/lang/es/WeaponsEs.json'
# longest type phrase first; (English suffix/prefix, Spanish prefix)
TYPES = [('compact assault rifle', 'Fusil de asalto compacto'), ('special assault rifle', 'Fusil de asalto especial'),
         ('automatic sniper rifle', 'Fusil de francotirador automático'), ('special sniper rifle', 'Fusil de francotirador especial'),
         ('semi-automatic shotgun', 'Escopeta semiautomática'), ('buckshot revolver', 'Revólver de perdigones'),
         ('assault rifle', 'Fusil de asalto'), ('sniper rifle', 'Fusil de francotirador'), ('marksman rifle', 'Fusil de tirador'),
         ('automatic pistol', 'Pistola automática'), ('pump shotgun', 'Escopeta de corredera'), ('shotgun', 'Escopeta'),
         ('rifle', 'Fusil'), ('carbine', 'Carabina'), ('SMG', 'Subfusil'), ('pistol', 'Pistola'), ('revolver', 'Revólver')]
FIXED = {
 'Pump-action shotgun Benelli M3 mod.2': 'Escopeta de corredera Benelli M3 mod.2',
 'Pump-action shotgun Benelli M3 mod.3': 'Escopeta de corredera Benelli M3 mod.3',
 'Saiga Full Auto (FA) shotgun': 'Escopeta Saiga automática (FA)',
 'Nikonov assault rifle AN-94 Abakan': 'Fusil de asalto Nikonov AN-94 Abakan',
 'Yaryigin pistol Grach': 'Pistola Yarygin Grach', 'Sawed-off Izh-43': 'Izh-43 recortada',
 'Single charge Tangfolio Thor pistol': 'Pistola monotiro Tangfolio Thor', 'SKS Carbine': 'Carabina SKS',
 'Glock 17 DEVGRU Pistol': 'Pistola Glock 17 DEVGRU', 'EBR Marksman rifle': 'Fusil de tirador EBR',
 # ammo
 '6x35mm standart': '6x35mm estándar', '12 gauge buckshot': 'Perdigones calibre 12', 'buckshot .410 bore': 'Perdigones calibre .410',
 '12cal buckshot': 'Perdigones calibre 12', '12-cal slugs': 'Balas calibre 12',
 # variant labels (interface buttons: short)
 'TT with sliencer': 'TT con silenciador', 'Izh-43 Sawed-off': 'Izh-43 recortada', 'Sawed-off slug': 'Recortada (bala)',
 'Izh-43 Sawed-off slug': 'Izh-43 recortada (bala)', 'Enforcer Auto': 'Enforcer automática', 'Assault RPD': 'RPD de asalto',
 'Vector SMG': 'Subfusil Vector', 'Vityaz-SN SMG': 'Subfusil Vityaz-SN', 'Vityaz-FSB SMG': 'Subfusil Vityaz-FSB',
 'SKS Carbine ': 'Carabina SKS',
}
def name(v):
    if v in FIXED: return FIXED[v]
    for en, es in TYPES:
        if v.lower().endswith(' ' + en.lower()): return es + ' ' + v[:-len(en) - 1]
    return v
def label(v):
    if v in FIXED: return FIXED[v]
    v2 = re.sub(r'^Silenced (.*)$', r'\1 silenc.', v)
    v2 = re.sub(r'\s+[Ss]ilenced$', ' silenc.', v2)
    v2 = re.sub(r'\s+Sniper$', ' francotirador', v2)
    return name(v2) if v2 == v else v2
root = json.load(open(P, encoding='utf-8')); n = 0
for w in root['weapons']:
    for k, f in (('Name', name), ('ammoString', label), ('WtaskAmmo', label), ('InterfaceName', label), ('ModInterfaceName', label),
                 ('WtaskName', label), ('WtaskGearName', label)):
        v = w.get(k)
        if isinstance(v, str) and v:
            t = f(v)
            if t != v: w[k] = t; n += 1
json.dump(root, open(P, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(n, 'strings')
