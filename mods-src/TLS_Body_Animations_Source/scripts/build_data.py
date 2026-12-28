#!/usr/bin/env python3
"""
Writes sounds.json, ru_ru/en_us, item tags and recipes, and checks them against the animation manifest.

    python scripts/build_data.py

The sounds are layered from vanilla samples (only files that exist in 1.21.1), so the jar carries no audio.
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, 'src/main/resources')
MOD = 'tls_body_animations'


def many(path, n, **kw):
    return [dict(name='minecraft:%s%d' % (path, i), **kw) for i in range(1, n + 1)]


def one(path, **kw):
    return [dict(name='minecraft:' + path, **kw)]


# event: (samples, Russian subtitle, English subtitle)
SOUNDS = {
    'suture_pierce': (many('entity/leashknot/place', 3, pitch=1.5, volume=0.6), 'Игла прокалывает кожу', 'Needle pierces skin'),
    'thread_pull': (many('item/brush/brushing_generic', 4, pitch=1.5, volume=0.5), 'Протягивается нить', 'Thread is pulled'),
    'thread_knot': (many('entity/leashknot/break', 3, pitch=1.6, volume=0.5), 'Затягивается узел', 'Knot tightens'),
    'pain_gasp': (one('random/breath', pitch=1.35, volume=0.9) + one('random/breath', pitch=1.2, volume=0.9), 'Вдох сквозь зубы', 'Gasp of pain'),
    'exhale': (one('random/breath', pitch=0.75, volume=0.7) + one('random/breath', pitch=0.82, volume=0.7), 'Тяжёлый выдох', 'Heavy exhale'),
    'cloth_rustle': (many('step/cloth', 4, volume=0.6), 'Шуршит ткань', 'Cloth rustles'),
    'bandage_tear': (one('mob/sheep/shear', pitch=0.9, volume=0.6), 'Рвётся упаковка', 'Packaging tears'),
    'bandage_wrap': (many('dig/cloth', 4, pitch=1.2, volume=0.5), 'Наматывается бинт', 'Bandage wraps'),
    'strap_tighten': (many('item/armor/equip_leather', 6, pitch=0.85, volume=0.8), 'Затягивается ремень', 'Strap tightens'),
    'strap_slide': (many('item/armor/equip_generic', 6, pitch=1.2, volume=0.6), 'Скользит ремень', 'Strap slides'),
    'ratchet': (many('item/crossbow/loading_middle', 4, pitch=1.3, volume=0.6), 'Скрипит закрутка', 'Windlass turns'),
    'buckle': (many('item/armor/equip_chain', 6, pitch=1.5, volume=0.5), 'Щёлкает пряжка', 'Buckle clicks'),
    'cap_pop': (one('random/wood_click', pitch=1.5, volume=0.6), 'Снимается колпачок', 'Cap pops off'),
    'injector_click': (one('random/click', pitch=1.4, volume=0.7), 'Срабатывает автоинъектор', 'Autoinjector fires'),
    'injector_hiss': (one('random/fizz', pitch=1.7, volume=0.25), 'Шипит инъектор', 'Injector hisses'),
    'splint_creak': (one('mob/horse/leather', pitch=0.85, volume=0.7), 'Скрипит шина', 'Splint creaks'),
    'splint_place': (many('item/armor/equip_leather', 6, pitch=0.7, volume=0.8), 'Накладывается шина', 'Splint is placed'),
    'boot_scrape': (many('item/brush/brushing_gravel', 4, pitch=0.8, volume=0.6), 'Скользит подошва', 'Boot scrapes'),
    'sip': (one('random/drink', volume=0.5) + one('random/drink', pitch=0.92, volume=0.5), 'Глоток', 'Sip'),
    'bite': (many('random/eat', 3, volume=0.5), 'Укус', 'Bite'),
    'radio_click': (one('random/click', pitch=1.8, volume=0.4), 'Щелчок рации', 'Radio clicks'),
    'loot_rustle': (many('item/bundle/insert', 3, volume=0.8) + many('item/bundle/remove_one', 3, volume=0.8), 'Кто-то роется в вещах', 'Rummaging'),
    'landing_thud': (one('damage/fallbig', volume=0.8), 'Тяжёлое приземление', 'Heavy landing'),
}

ITEMS = {
    'suture_kit': ('Набор для наложения швов', 'Suture Kit', 'Иглодержатель и нить. Зашивает самую тяжёлую рану на руке, ноге или торсе.',
                   'Needle holder and thread. Closes the worst wound of an arm, a leg or the torso.'),
    'tactical_bandage': ('Тактический бинт', 'Tactical Bandage', 'Эластичный бинт с прижимной планкой. Подходит для любой части тела.',
                         'Elastic bandage with a pressure bar. Fits any part of the body.'),
    'tourniquet': ('Жгут-турникет', 'Tourniquet', 'Закрутка с фиксатором. Только для конечностей.', 'Windlass strap with a locking clip. Limbs only.'),
    'autoinjector': ('Автоинъектор', 'Autoinjector', 'Обезболивающее одним движением.', 'A painkiller in one motion.'),
    'medical_splint': ('Медицинская шина', 'Medical Splint', 'Гибкая шина на двух ремнях. Фиксирует сломанную конечность.',
                       'Flexible splint with two straps. Steadies a broken limb.'),
}

CONFIG = {
    'triggers': ('Триггеры', 'Triggers'), 'medicine': ('Лечение', 'Treatment'), 'eatAndDrink': ('Еда и питьё', 'Eating and drinking'), 'radio': ('Рация', 'Radio'),
    'terminal': ('Терминал', 'Terminal'), 'lootContainer': ('Обыск контейнеров', 'Searching containers'), 'pickup': ('Подбор предметов', 'Picking items up'),
    'hitReactions': ('Реакции на попадания', 'Hit reactions'), 'hardLanding': ('Тяжёлое приземление', 'Hard landing'), 'bodyStates': ('Состояние тела', 'Body condition'),
    'sounds': ('Звуки', 'Sounds'), 'behaviour': ('Поведение', 'Behaviour'), 'slowdown': ('Замедление при лечении', 'Slowdown while treating'),
    'interruptDamage': ('Урон, прерывающий действие', 'Damage that interrupts an action'), 'limpBelow': ('Хромота ниже здоровья ноги', 'Limp below leg health'),
    'woundedTorsoBelow': ('Раненый торс ниже здоровья', 'Wounded torso below health'), 'tremorPainLevel': ('Уровень боли для тремора', 'Pain level for the tremor'),
    'exhaustedFood': ('Голод: усталость', 'Food: exhaustion'), 'exhaustedThirst': ('Жажда: усталость', 'Thirst: exhaustion'),
    'exhaustedSprintTicks': ('Тиков бега до одышки', 'Sprint ticks until winded'), 'hardLandingHeight': ('Высота тяжёлого приземления', 'Hard landing height'),
    'items': ('Предметы', 'Items'), 'enabled': ('Медицинские предметы мода', 'Medical items of this mod'), 'healSuture': ('Лечение: швы', 'Healing: suture kit'),
    'healBandage': ('Лечение: бинт', 'Healing: bandage'), 'healTourniquet': ('Лечение: жгут', 'Healing: tourniquet'), 'healSplint': ('Лечение: шина', 'Healing: splint'),
    'firstPersonHands': ('Анимированные руки от первого лица', 'Animated hands in first person'), 'cameraAssist': ('Наклон камеры к раненой ноге', 'Tilt the view to a wounded leg'),
    'movementLayer': ('Хромота, раны, усталость', 'Limping, wounds, exhaustion'), 'tacticalCrouch': ('Тактический присед', 'Tactical crouch'),
    'sprintTransitions': ('Старт и остановка бега', 'Sprint start and stop'), 'impactLayer': ('Слой ударов и подбора', 'Impact and pickup layer'),
}


def opt(*ids):
    return [{'id': i, 'required': False} for i in ids]


TAGS = {
    'suture': [MOD + ':suture_kit'] + opt('superbwarfare:medical_kit'),
    'bandage': [MOD + ':tactical_bandage'] + opt('firstaid:bandage', 'firstaid:plaster', 'tls_winter_survival:field_bandage'),
    'tourniquet': [MOD + ':tourniquet'],
    'injector': [MOD + ':autoinjector'] + opt('firstaid:morphine_injector', 'firstaid:adrenaline_injector'),
    'splint': [MOD + ':medical_splint'],
    'radio': opt('simpleradio:transceiver', 'simpleradio:walkie_talkie', 'simpleradio:spuddie_talkie'),
    'terminal': opt('superbwarfare:tactical_terminal', 'superbwarfare:monitor', 'tls_expansion:stash_pda'),
    'nothing': [],
}

RECIPES = {
    'suture_kit': (['iron_nugget', 'iron_nugget', 'string', 'string', 'leather'], 1),
    'tactical_bandage': (['white_wool', 'string', 'paper'], 2),
    'tourniquet': (['leather', 'string', 'stick', 'iron_nugget'], 1),
    'autoinjector': (['glass_bottle', 'iron_nugget', 'redstone', 'glistering_melon_slice'], 1),
    'medical_splint': (['stick', 'stick', 'leather', 'string', 'string'], 1),
}


def write(path, data):
    path = os.path.join(RES, path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write('\n')


def main():
    with open(os.path.join(RES, MOD, 'manifest.json'), encoding='utf-8') as f:
        anims = json.load(f)['animations']
    used = {c[1] for a in anims.values() for c in a['sounds']}
    props = {a[k] for a in anims.values() for k in ('prop_r', 'prop_l') if k in a}
    bad = ['sound without a definition: ' + s for s in sorted(used - set(SOUNDS))] + ['unknown prop: ' + p for p in sorted(props - set(ITEMS))]
    bad += ['no model for ' + i for i in ITEMS if not os.path.isfile(os.path.join(RES, 'assets', MOD, 'models/item', i + '.json'))]
    if bad:
        print('\n'.join(bad))
        return 1
    # only the registered events: an entry for an unknown one would be reported by the game
    write('assets/%s/sounds.json' % MOD, {k: {'subtitle': 'subtitles.%s.%s' % (MOD, k), 'sounds': SOUNDS[k][0]} for k in sorted(used)})
    for i, lang in enumerate(('ru_ru', 'en_us')):
        t = {}
        for k, v in ITEMS.items():
            t['item.%s.%s' % (MOD, k)] = v[i]
            t['item.%s.%s.desc' % (MOD, k)] = v[2 + i]
        for k in sorted(used):
            t['subtitles.%s.%s' % (MOD, k)] = SOUNDS[k][1 + i]
        for k, v in CONFIG.items():
            t['%s.configuration.%s' % (MOD, k)] = v[i]
        for k, v in {'suture': ('Анимируется как швы', 'Animates as suture'), 'bandage': ('Анимируется как бинт', 'Animates as bandage'),
                     'tourniquet': ('Анимируется как жгут', 'Animates as tourniquet'), 'injector': ('Анимируется как инъектор', 'Animates as injector'),
                     'splint': ('Анимируется как шина', 'Animates as splint'), 'radio': ('Анимируется как рация', 'Animates as radio'),
                     'terminal': ('Анимируется как терминал', 'Animates as terminal'), 'nothing': ('Без анимации', 'Not animated')}.items():
            t['tag.item.%s.animates_as.%s' % (MOD, k)] = v[i]
        t['message.%s.no_wound' % MOD] = ('Нет раны, для которой это подходит', 'No wound this could treat')[i]
        t['message.%s.items_disabled' % MOD] = ('Предмет отключён в настройках сервера', 'This item is disabled in the server config')[i]
        t['commands.%s.playing' % MOD] = ('Анимация %s (%s тиков)', 'Playing %s (%s ticks)')[i]
        t['commands.%s.unknown' % MOD] = ('Нет анимации %s', 'No animation called %s')[i]
        write('assets/%s/lang/%s.json' % (MOD, lang), t)
    for k, v in TAGS.items():
        write('data/%s/tags/item/animates_as/%s.json' % (MOD, k), {'values': v})
    for k, (ingredients, count) in RECIPES.items():
        write('data/%s/recipe/%s.json' % (MOD, k), {
            'neoforge:conditions': [{'type': MOD + ':items_enabled'}], 'type': 'minecraft:crafting_shapeless', 'category': 'equipment',
            'ingredients': [{'item': 'minecraft:' + x} for x in ingredients], 'result': {'id': '%s:%s' % (MOD, k), 'count': count}})
    print('%d sounds (%d defined), %d items, %d tags, %d recipes' % (len(used), len(SOUNDS), len(ITEMS), len(TAGS), len(RECIPES)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
