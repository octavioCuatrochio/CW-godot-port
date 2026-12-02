#!/usr/bin/env python3
"""Spanish names/descriptions of weapon mods and camos -> CW_Godot/data/lang/es/ModsEs.json (by mod id).
Source: the recorded customization/player/main_load reply (data/server/archive.jsonl), whose mod_name /
mod_short_name / description are Russian or English as the original server sent them to every language.
Russian texts: hand translation below; English names: generic words in Spanish order, proper names unchanged."""
import base64, json, re, sys
ROOT = sys.argv[1] if len(sys.argv) > 1 else 'CW_Godot'
RU = {
 # names
 'Коллиматорный прицел КП-СР2': 'Mira colimadora KP-SR2', 'КП-СР2': 'KP-SR2',
 'Голографический прицел EOTech XPS-2': 'Mira holográfica EOTech XPS-2', 'Коллиматор Ракурс-А1': 'Colimador Rakurs-A1', 'Ракурс': 'Rakurs',
 'ПБС-2': 'PBS-2', 'ПБС-4': 'PBS-4', 'ПБС-6': 'PBS-6', 'ПБС-9': 'PBS-9', 'Дульный тормоз 105': 'Freno de boca 105', 'ДТК 105': 'DTK 105',
 'Тактический блок AN-PEQ 15': 'Bloque táctico AN-PEQ 15', 'Компенсатор Fishbone MSM': 'Compensador Fishbone MSM',
 'Базовый механический прицел': 'Mira mecánica básica', 'Базовый': 'Básico', 'Коллиматорный прицел Кобра': 'Mira colimadora Kobra', 'Кобра': 'Kobra',
 'Коллиматорный прицел Leupold Deltapoint': 'Mira colimadora Leupold Deltapoint', 'Штурмовой прицел ACOG': 'Mira de asalto ACOG',
 'Коллиматорный прицел CompM4': 'Mira colimadora CompM4', 'Комбинированный прицел EOTech HHS': 'Mira combinada EOTech HHS',
 'Голографический прицел EOTech EXPS2-2': 'Mira holográfica EOTech EXPS2-2', 'Коллиматорный прицел Aimpoint micro H1': 'Mira colimadora Aimpoint micro H1',
 'Гибридный прицел Leupold HAMR': 'Mira híbrida Leupold HAMR', 'Коллиматорный прицел Mepro MOR': 'Mira colimadora Mepro MOR',
 'Коллиматорный прицел Mepro 21': 'Mira colimadora Mepro 21', 'Коллиматорный прицел Walther MRS': 'Mira colimadora Walther MRS',
 'Оптика Nightforce NXS 2.5-10x24': 'Óptica Nightforce NXS 2.5-10x24', 'Коллиматор Нить-А': 'Colimador Nit-A', 'Нить': 'Nit',
 'Коллиматор ПК-АС': 'Colimador PK-AS', 'ПК-АС': 'PK-AS', 'Коллиматорный прицел Trijicon RMR': 'Mira colimadora Trijicon RMR',
 'Штурмовой прицел Elcan SpecterOS': 'Mira de asalto Elcan SpecterOS', 'Глушитель AAC silencer': 'Silenciador AAC',
 'ПБС Silencerco Sparrow': 'Silenciador Silencerco Sparrow', 'Оптика ПСО': 'Óptica PSO', 'ПСО': 'PSO', 'Коллиматорный прицел Irondot': 'Mira colimadora Irondot',
 'Компенсатор KTec RF-500 Muzzlebrake': 'Compensador KTec RF-500', 'Компенсатор ГК-00': 'Compensador GK-00', 'ГК-00': 'GK-00',
 'Дульный тормоз AR15': 'Freno de boca AR15', 'Тактический блок Зенит Клещ': 'Bloque táctico Zenit Klesch', 'Клещ': 'Klesch',
 'Пламегаситель Noveske KX3': 'Apagallamas Noveske KX3', 'Голографический прицел EOTech 553': 'Mira holográfica EOTech 553',
 'Нет тактических модов': 'Sin accesorios tácticos', 'Нет мода': 'Sin accesorio', 'Защитные планки': 'Cubrerraíles', 'RС': 'RC',
 'Коллиматор ПК-АС П': 'Colimador PK-AS P', 'ПК-АС П': 'PK-AS P', 'Базовый (нет)': 'Básico (ninguno)',
 'Дульный тормоз АК 7.62': 'Freno de boca AK 7.62', 'ДТК АК': 'DTK AK', 'Оптический прицел Leupold Mark 4 CQ/T': 'Mira óptica Leupold Mark 4 CQ/T',
 'Компенсатор Tromix Monster Brake': 'Compensador Tromix Monster Brake', 'Дульный тормоз КАС TTEC': 'Freno de boca KAC TTEC',
 'Оптика Hensoldt 6-24x72': 'Óptica Hensoldt 6-24x72', 'Дульный тормоз АЕК 5.45': 'Freno de boca AEK 5.45', 'ДТК АЕК': 'DTK AEK',
 'Оптика Leupold FX-II 2x20': 'Óptica Leupold FX-II 2x20', 'Компенсатор KA Ranger': 'Compensador KA Ranger',
 'Компенсатор Desert Eagle Extended': 'Compensador Desert Eagle Extended', 'Тактический блок Surefire X400': 'Bloque táctico Surefire X400',
 'Дульный тормоз РПК': 'Freno de boca RPK', 'ДТК РПК': 'DTK RPK', 'Дульный тормоз Вихрь': 'Freno de boca Vikhr', 'ДТК Вихрь': 'DTK Vikhr',
 'СР3М ПБС': 'Silenciador SR3M', 'ПБС СР3М': 'PBS SR3M', 'Компенсатор KTec RF-250 Muzzlebrake': 'Compensador KTec RF-250',
 'Дульный тормоз 6ПБ2': 'Freno de boca 6PB2', 'ДТК 6ПБ2': 'DTK 6PB2', 'Дульный тормоз AUGMB': 'Freno de boca AUGMB',
 'Дульный тормоз Carver custom': 'Freno de boca Carver custom', 'Дульный тормоз Buzzsaw': 'Freno de boca Buzzsaw', 'Дульный тормоз LWC': 'Freno de boca LWC',
 'Дульный тормоз Multi-Comp Bushing Compensator': 'Freno de boca Multi-Comp Bushing', 'Глушитель Gemtech GM9': 'Silenciador Gemtech GM9',
 'Глушитель AAC TI-RANT': 'Silenciador AAC TI-RANT', 'Коллиматорный прицел Kemper XL': 'Mira colimadora Kemper XL',
 'Гибридный прицел Leupold D-EVO wLCO': 'Mira híbrida Leupold D-EVO wLCO', 'Дульный тормоз A-type': 'Freno de boca A-type',
 'Дульный тормоз Type 88': 'Freno de boca Type 88', 'Компенсатор BRTT': 'Compensador BRTT', 'Дульный тормоз ДТК12': 'Freno de boca DTK12', 'ДТК 12': 'DTK 12',
 'Дульная насадка Поличок ПЛ-4': 'Estrangulador Polichok PL-4', 'Игольчатые боеприпасы 12го калибра': 'Flechettes calibre 12',
 'Картечь 12го калибра': 'Perdigones calibre 12', 'Пуля 12го калибра': 'Bala calibre 12', 'Оболочечная пуля 12го калибра': 'Bala encamisada calibre 12',
 'Дульная насадка Н-153': 'Bocacha N-153', 'Н153': 'N153', 'Дульная насадка Н-150': 'Bocacha N-150', 'Н150': 'N150',
 'Дульный тормоз ДТК74': 'Freno de boca DTK74', 'ДТК 74': 'DTK 74', 'ЭСТ НС-12': 'EST NS-12', ' ПБС-С': 'PBS-S', 'Базовый ДТК для UMP45': 'DTK básico para UMP45',
 'Компенсатор DS-MB': 'Compensador DS-MB', 'Базовая насадка для SPAS-12': 'Bocacha básica para SPAS-12', 'SPAS-12 ДН': 'SPAS-12 BB',
 'Глушитель 9А91': 'Silenciador 9A91', 'ТПМС-В': 'TPMS-V', 'Коллиматорный прицел Trijicon SRO': 'Mira colimadora Trijicon SRO',
 'Голографический прицел Elcan HCO': 'Mira holográfica Elcan HCO', 'HСO': 'HCO', 'Прицел Sig Sauer Bravo4': 'Mira Sig Sauer Bravo4',
 'Глушитель SOTERIA Hawk': 'Silenciador SOTERIA Hawk', 'Дульный тормоз Apollo MAX': 'Freno de boca Apollo MAX', 'ЛЦУ Зенит Перст-3': 'Designador láser Zenit Perst-3',
 'Перст-3': 'Perst-3', 'Компенсатор Fabarm MB': 'Compensador Fabarm MB',
 # descriptions
 'Российский коллиматорный прицел типа Red Dot, изначально спроектированный для ПП СР2М': 'Mira colimadora rusa de punto rojo, diseñada en origen para el subfusil SR2M',
 'Один из лучших коллиматоров от фирмы EOTech с использованием голографических линз.': 'Uno de los mejores colimadores de EOTech, con lentes holográficas.',
 'Полноразмерный прицел фирмы Nightforce для установки на снайперские винтовки': 'Mira de tamaño completo de Nightforce para fusiles de francotirador',
 'Советский коллиматорный прицел Ракурс с креплением на ласточкин хвост.': 'Mira colimadora soviética Rakurs con montura de cola de milano.',
 'Прибор бесшумной стрельбы, созданный в СССР для автоматов АК-серии.': 'Silenciador creado en la URSS para los fusiles de la serie AK.',
 'Базовый дульный тормоз-компенсатор для АК105': 'Freno de boca compensador básico para el AK105',
 'Комбинированное устройство, включающее в себя лазер двух длин волн и фонарь.': 'Dispositivo combinado con láser de dos longitudes de onda y linterna.',
 'Компенсатор Guntec Fishbone Multi-spike Muzzlebrake.': 'Compensador Guntec Fishbone Multi-spike Muzzlebrake.',
 'Стандартные механические прицельные приспособления': 'Miras mecánicas estándar',
 'Экспортный вариант коллиматора ЭКП-1С-03': 'Versión de exportación del colimador EKP-1S-03',
 'Сверхкомпактный коллиматорный прицел, предназначенный для CQB': 'Mira colimadora ultracompacta pensada para el combate cercano (CQB)',
 'Оптический прицел низкой кратности для штурмовых операций на средних дистанциях': 'Mira óptica de pocos aumentos para asaltos a media distancia',
 'Коллиматор фирмы Aimpoint, созданный специально для штурмовых винтовок серии M4': 'Colimador de Aimpoint creado para los fusiles de asalto de la serie M4',
 'Комбинированный прицел от EOTech, включающий в себя голограф EXPS2-2 и увеличитель G33.STS': 'Mira combinada de EOTech: holográfica EXPS2-2 con magnificador G33.STS',
 'Более компактная версия голографа от EOtech': 'Versión más compacta de la mira holográfica de EOTech',
 'Компактный коллиматор типа Red Dot для работы на близких дистанциях': 'Colimador compacto de punto rojo para distancias cortas',
 'Оптический четырех кратный прицел, снабженным дополнительным коллматором (сейчас не работает)': 'Mira óptica de cuatro aumentos con colimador adicional (este no funciona por ahora)',
 'Штурмовой пулеметный коллиматорный прицел': 'Mira colimadora de asalto para ametralladoras',
 'Коллиматор фирмы Meprolight, изначально разработанный для израильских автоматов Tavor': 'Colimador de Meprolight, diseñado en origen para los fusiles israelíes Tavor',
 'Эргономичный коллиматорный прицел часто используемый как военными, так и гражданскими.': 'Mira colimadora ergonómica, muy usada tanto por militares como por civiles.',
 'Компактный оптический прицел для работы на дальних дистанциях с сеткой MOAR': 'Mira óptica compacta para largas distancias con retícula MOAR',
 'Российский коллиматорный прицел, принятый на вооружение в войска в 1995 году': 'Mira colimadora rusa adoptada por el ejército en 1995',
 'Беларусский коллиматорный прицел с креплением на ласточкин хвост': 'Mira colimadora bielorrusa con montura de cola de milano',
 'Сверхкомпактный коллиматорный прицел, предназначенный для работы на ближней дистанции.': 'Mira colimadora ultracompacta para distancias cortas.',
 'Штурмовой четырехкратный оптический прицел': 'Mira óptica de asalto de cuatro aumentos',
 'Прибор бесшумной стрельбы созданный в СССР для укороченных АК': 'Silenciador creado en la URSS para los AK recortados',
 'Прибор бесшумной стрельбы': 'Silenciador',
 'Глушитель от SilencerCO. Хорошо влияет на точность, но довольно тяжелый': 'Silenciador de SilencerCO. Mejora la precisión, pero es bastante pesado',
 'ПБС Monster слабо влияет на урон, но существенно уменьшает точность.': 'El silenciador Monster apenas afecta al daño, pero reduce mucho la precisión.',
 'Штатный советский оптический четырехратный прицел с креплением на ласточкин хвост': 'Mira óptica soviética reglamentaria de cuatro aumentos con montura de cola de milano',
 'Представляет из себя сверхкомпактный  коллиматор, защищенный металическим кожухом.': 'Colimador ultracompacto protegido por una carcasa metálica.',
 'Компенсатор RF-500 хорошо режущий отдачу и улучшающий эффективную дистанцию': 'Compensador RF-500: reduce bien el retroceso y mejora el alcance eficaz',
 'Тяжелый компенсатор очень хорошо гасящий отдачу': 'Compensador pesado que absorbe muy bien el retroceso',
 'Компактный коллиматор H1 на повышающей планке': 'Colimador compacto H1 sobre un raíl elevador',
 'Легкий прибор бесшумной стрельбы достаточно серьезно влияющий на урон': 'Silenciador ligero que afecta bastante al daño',
 'Комбинированное дульное устройство со сбалансированными характеристиками': 'Dispositivo de boca combinado con características equilibradas',
 'Тяжелый прибор бесшумной стрельбы, не имеющий штрафа к эффективной дальности': 'Silenciador pesado sin penalización al alcance eficaz',
 'Стандартный пламегаситель-дульный тормоз M4': 'Apagallamas-freno de boca estándar del M4',
 'Компенсатор Surefire, хорошо увеличивающий эффективную дистанцию': 'Compensador Surefire que aumenta bien el alcance eficaz',
 'Прибор бесшумной стрельбы предназначенный для увеличения точности стрельбы': 'Silenciador pensado para aumentar la precisión del disparo',
 'Прибор бесшумной стрельбы фирмы Advanced Armament Company лучше всех гасящий звук': 'Silenciador de Advanced Armament Company, el que mejor amortigua el sonido',
 'Тактического устройство, объединяющее в себе лазерный целеуказатель и фонарь': 'Dispositivo táctico que combina designador láser y linterna',
 'Тактический пламегаситель-дожигатель, полностью скрывающий пламя выстрела': 'Apagallamas táctico que oculta por completo el fogonazo',
 'Вариант одного из самых точных коллиматоров в мире фирмы EOTech': 'Variante de uno de los colimadores más precisos del mundo, de EOTech',
 'Конфигурация без тактических обвесов': 'Configuración sin accesorios tácticos',
 'Защитные планки, устанавливаемые на тактические направляющие. Увеличивают эргономику.': 'Cubrerraíles para los raíles tácticos. Mejoran la ergonomía.',
 'Экспортный вариант белорусского коллиматора, устанавливаемого на тактическую планку Пикатинни': 'Versión de exportación del colimador bielorruso para raíl Picatinny',
 'Штатный дульный тормоз АК 7.62': 'Freno de boca reglamentario del AK 7.62',
 'Штурмовой четырехкратный оптический прицел повышенной точности': 'Mira óptica de asalto de cuatro aumentos y alta precisión',
 'Сверхтяжелый компенсатор для очень сильного гашения отдачи': 'Compensador muy pesado que absorbe muchísimo retroceso',
 'Прибор бесшумной стрельбы фирмы Gemtech': 'Silenciador de Gemtech', 'Прибор бесшумной стрельбы фирмы Gemtech.': 'Silenciador de Gemtech.',
 'Прибор бесшумной стрельбы фирмы Heckler&Koch, созданный специально для MP7A1': 'Silenciador de Heckler&Koch creado para el MP7A1',
 'Прибор бесшумной стрельбы 6-ая модель': 'Silenciador, modelo 6',
 'Прибор малошумной стрельбы от Knights Armament company. Хорошо глушит звук, но плохо скрывает пламя.': 'Supresor de Knights Armament Company. Amortigua bien el sonido, pero oculta mal el fogonazo.',
 'Оптический прицел для работы на сверхдальних дистанциях': 'Mira óptica para distancias muy largas',
 'Базовый дульный тормоз-компенсатор для АЕК-971': 'Freno de boca compensador básico para el AEK-971',
 'Базовый ствол без дульного устройства': 'Cañón básico sin dispositivo de boca',
 'Компактный оптический прицел для негабаритного оружия': 'Mira óptica compacta para armas pequeñas',
 'Прибор бесшумной стрельбы созданный для крупнокалиберного оружия': 'Silenciador creado para armas de gran calibre',
 'Сверхтяжелый компенсатор для Desert Eagle от Kiba Arms International': 'Compensador muy pesado para la Desert Eagle, de Kiba Arms International',
 'Компенсатор для Desert Eagle DEX от Kiba Arms International': 'Compensador para la Desert Eagle DEX, de Kiba Arms International',
 'Базовый дульный тормоз-компенсатор для РПК': 'Freno de boca compensador básico para el RPK',
 'Базовый дульный тормоз-компенсатор для СР3М': 'Freno de boca compensador básico para el SR3M',
 'Прибор бесшумной стрельбы для малогабаритного автомата СР3М': 'Silenciador para el fusil compacto SR3M',
 'Компенсатор RF-250 хорошо режущий отдачу и улучшающий эффективную дистанцию': 'Compensador RF-250: reduce bien el retroceso y mejora el alcance eficaz',
 'Базовый дульный тормоз-компенсатор для Бизон-2': 'Freno de boca compensador básico para el Bizon-2',
 'Базовый дульный тормоз-компенсатор для AUG': 'Freno de boca compensador básico para el AUG',
 'Пистолетный дульный тормоз-компенсатор со сбалансированными характеристиками': 'Freno de boca compensador para pistola, con características equilibradas',
 'Тяжелый пистолетный дульный тормоз-компенсатор': 'Freno de boca compensador pesado para pistola',
 'Дульный тормоз-дожигатель LoneWolf LWC для пистолетов. Скрывает пламя выстрела.': 'Freno de boca apagallamas LoneWolf LWC para pistolas. Oculta el fogonazo.',
 'Пистолетный дульный тормоз-компенсатор со улучшенными характеристиками': 'Freno de boca compensador para pistola, con características mejoradas',
 'Прибор бесшумной стрельбы фирмы Advanced Armament Company.': 'Silenciador de Advanced Armament Company.',
 'Пулеметный коллиматорный прицел с большим углом обзора.': 'Mira colimadora para ametralladora con amplio campo de visión.',
 'Новейший гибридный прицел, использующий призматическую оптику. Комбинированный оптический прицел и коллиматор': 'Mira híbrida de última generación con óptica prismática. Mira óptica y colimador combinados',
 'Стандартный пламегаситель-дульный тормоз Type 88 для QBU-88': 'Apagallamas-freno de boca estándar Type 88 para el QBU-88',
 'Тяжелый компенсатор для крупнокалиберных винтовок': 'Compensador pesado para fusiles de gran calibre',
 'Стандартный пламегаситель-дульный тормоз ДТК12 для АК-12': 'Apagallamas-freno de boca estándar DTK12 para el AK-12',
 'Уменьшает разброс картечи': 'Reduce la dispersión de los perdigones',
 'Специальные поеприпасы повышенной пробиваемости': 'Munición especial de mayor penetración',
 'Свинцовая картечь в патроне 12го калибра': 'Perdigones de plomo en cartucho del calibre 12',
 'Свинцовая пуля 12го калибра': 'Bala de plomo del calibre 12',
 'Специальная оболочечная пуля 12го калибра (hollow point)': 'Bala encamisada especial del calibre 12 (punta hueca)',
 'Дульная насадка-компенсатор для дробовиков': 'Bocacha compensadora para escopetas',
 'Стандартный пламегаситель-дульный тормоз ДТК74 для АК-74': 'Apagallamas-freno de boca estándar DTK74 para el AK-74',
 'Сбалансированный трехкамерный компенсатор компании ORSIS, разработанный специально для винтовки T5000.': 'Compensador equilibrado de tres cámaras de ORSIS, diseñado para el fusil T5000.',
 'Насадка дульная ЭСТ НС 12 является пламегасителем, который эффективно подавляет яркую вспышку при выстреле, что исключает временное ослепление стрелка в сумерках.': 'La bocacha EST NS 12 es un apagallamas que suprime con eficacia el fogonazo y evita que el tirador quede deslumbrado al anochecer.',
 'Штатный прибор бесшумной стрельбы для автоматического пистолета Стечкина.': 'Silenciador reglamentario de la pistola automática Stechkin.',
 'Базовый дульный тормоз-компенсатор для UMP45': 'Freno de boca compensador básico para el UMP45',
 'Компенсатор разработанный DS Arms': 'Compensador diseñado por DS Arms',
 'Стандартная насадка SPAS-12': 'Bocacha estándar de la SPAS-12',
 'Прибор бесшумной стрельбы разработанный специально для 9А91.': 'Silenciador diseñado para el 9A91.',
 'Тактический прибор малошумной стрельбы винтовочный. Скрывает дульное пламя и снижает уровень шума, но не так эффективно как полноценный глушитель.': 'Supresor táctico para fusil. Oculta el fogonazo y reduce el ruido, aunque no tanto como un silenciador completo.',
 'Сверхкомпактный коллиматорный прицел производства Trijicon для установки на пистолеты и малогабаритное оружие, обладающий широким полем обзора': 'Mira colimadora ultracompacta de Trijicon para pistolas y armas compactas, con amplio campo de visión',
 'Elcan Holographic Combat Optic - актуальное поколение голографических прицелов для установки на огнестрельное оружие.': 'Elcan Holographic Combat Optic: la generación actual de miras holográficas para armas de fuego.',
 'Боевой прицел разработки Sig Sauer Electro-Optics, использующий призматическую оптику. ': 'Mira de combate de Sig Sauer Electro-Optics con óptica prismática.',
 'Глушитель, разработанный специально для ведения стрельбы в полностью автоматическом режиме': 'Silenciador diseñado para disparar en modo totalmente automático',
 'Тяжелый винтовочный компенсатор увеличивающий эффективность огня': 'Compensador pesado para fusil que aumenta la eficacia del fuego',
 'Лазерный целеуказатель производимый ООО "Зенит", в виде спарки ИК и видимого лазеров. Так же снабжен ИК осветителем.': 'Designador láser fabricado por Zenit: láser infrarrojo y visible acoplados. También lleva iluminador infrarrojo.',
 'Стандартный ДТК дробовика Fabarm': 'Freno de boca compensador estándar de la escopeta Fabarm',
}
FIXED = {'Khaki Color': 'Caqui', 'Solid Sand': 'Arena liso', 'Solid Snow': 'Nieve liso', 'Ninja Solid': 'Ninja liso',
         'Sprayed Green': 'Verde pulverizado', 'Sprayed Sand': 'Arena pulverizado', 'Solid Hello Titty paint': 'Pintura Hello Titty',
         'Square pattern green': 'Patrón Square verde', 'Square pattern red': 'Patrón Square rojo', 'Square pattern yellow': 'Patrón Square amarillo',
         'Marine pattern Navy': 'Patrón Marine Navy', 'Multicam snow pattern': 'Patrón Multicam nieve', 'City crosses pattern': 'Patrón cruces urbanas',
         'Gorod (City) camo': 'Camuflaje Gorod (ciudad)', 'Kamysh Osen (Autumn) Camo': 'Camuflaje Kamysh Osen (otoño)',
         'Kamysh Urban (OMON unit) Camo': 'Camuflaje Kamysh urbano (unidad OMON)', 'Kamysh Zeleniy (Green) Camo': 'Camuflaje Kamysh Zeleniy (verde)',
         'Oreh MVD ex-camo': 'Ex-camuflaje Oreh MVD', "Knight's Armament Triple Tap Enhanced Compensator": "Compensador Knight's Armament Triple Tap Enhanced",
         'Universal Digital Camo Generation 3': 'Camuflaje digital universal, 3.ª generación', 'Default PMC color (no camo)': 'Color PMC por defecto (sin camuflaje)'}
def en(v):
    if v in FIXED: return FIXED[v]
    s = v.strip()
    m = re.match(r'^(.*?)\s+pattern(\s+by\s+(.+))?$', s)
    if m: return 'Patrón ' + m.group(1) + (' de ' + m.group(3) if m.group(3) else '')
    m = re.match(r'^(.*?)\s*\b[Cc]amo$', s)
    if m: return 'Camuflaje ' + m.group(1)
    m = re.match(r'^(.*?)\s+([Ss]ilencer|Suppressor)$', s)
    if m: return 'Silenciador ' + m.group(1)
    m = re.match(r'^(.*?)\s+Brake$', s)
    if m: return 'Freno de boca ' + m.group(1)
    return v
def es(v):
    if not isinstance(v, str) or not v: return None
    if re.search('[Ѐ-ӿ]', v):
        if v not in RU: raise SystemExit('untranslated: ' + repr(v))
        return RU[v]
    t = en(v)
    return t if t != v else None
best = None
for line in open(ROOT + '/data/server/archive.jsonl', encoding='utf-8'):
    try: r = json.loads(line)
    except Exception: continue
    if 'main_load' not in r.get('url', ''): continue
    try: t = base64.b64decode(r.get('data') or '').decode('utf-8', 'ignore'); j = json.loads(t)
    except Exception: continue
    if best is None or len(t) > len(best[0]): best = (t, j)
out = {}
for k, m in best[1]['mod_info']['data'].items():
    e = {f2: es(m.get(f)) for f, f2 in (('mod_name', 'name'), ('mod_short_name', 'short'), ('description', 'desc'))}
    e = {a: b for a, b in e.items() if b}
    if e: out[str(m.get('id', k))] = e
out['default'] = {'name': FIXED['Default PMC color (no camo)']}
json.dump({'mods': out}, open(ROOT + '/data/lang/es/ModsEs.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(len(out), 'mods')
