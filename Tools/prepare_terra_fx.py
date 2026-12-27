"""Stage the second match's native VFX independently of the EP01 library."""
import argparse
import shutil
from pathlib import Path
import UnityPy
import prepare_boss_fx as fx

parser = argparse.ArgumentParser()
parser.add_argument('--project', type=Path, default=Path('.'))
parser.add_argument('--extras', action='store_true', help='Stage supplemental EP02 effects without rewriting the original 60.')
args = parser.parse_args()
dest = args.project / 'Assets/_Project/Art/ArknightsNative' / ('TerraExtras' if args.extras else 'TerraFX')
fx.textures = dest / 'Textures'
fx.textures.mkdir(parents=True, exist_ok=True)
fx.png_map = fx.load('SharedLibrary/texture_png_map.json')
fx.png_map['reed_bg_01'] = 'BattleCommon_And_Effects/Common/sharedbattle__reed_bg_01.png'
fx.png_map['mask_15_c 1'] = 'BattleFX_Textures/mask/mask_15_C_1.png'
# Duplicate texture names in the library. Resolved against the source material's
# Texture2D path ID, then verified against decoded RGBA. In particular smoke_47.png
# is an opaque 128px smoke mask, not the translucent 2x2 sprite sheet.
fx.png_map.update({
    'smoke_47': 'BattleFX_Textures/smoke/smoke_47_21635.png',  # 4795310593168521635
    'mask_12': 'BattleCommon_And_Effects/Common/sharedbattle__mask_12.png',  # 4867739625165990291
    'flow_69': 'BattleFX_Textures/flow/flow_69_39152.png',  # 1405532575406939152
    'enemy_dsuply_01': 'BattleCommon_And_Effects/EnemyFX_Textures/btl_pfb_fx_enemy_10/enemy_dsuply_01.png',  # -7750763273186242490
})
fx.meshes, fx.materials = {}, {}
selected = {
    'Effects/common': 'common_firedamage_hit common_firedamage_debuff',
    'MapFX/btl_pfb_fx_mapeff_4': 'mapeff_reed_fire_02 mapeff_reed_fire_04',
    'EnemyFX/enemy_1290': 'attack_start attack_trail attack_hit_01 die_01 die_hit_01',
    'EnemyFX/enemy_duskls': 'attack_hit attack_start idle_2 revive_2 revive_3 weapon_buff',
    'EnemyFX/enemy_duskld': 'attack_hit attack_start_01 idle_2 revive_1 revive_2 shield',
    'EnemyFX/enemy_ncrmcr': ('attack_hit_01 attack_start_01 attack_trail_01 buff_01 die_01 '
                             'skill_01_buff_01 skill_01_hit_01 skill_01_range_01 skill_01_start_01 skill_01_trail_01 '
                             'skill_02_start_01 skill_02_shield_01 skill_02_shield_hit_01 skill_02_shield_end_01 skill_02_trail_01'),
    'EnemyFX/enemy_sgman': 'attack_hit_01 die_01',
    'EnemyFX/enemy_sgmag': 'attack_hit attack_start attack_trail',
    'EnemyFX/enemy_sgcar': 'attack die_1 die_2 hit light',
    'EnemyFX/enemy_sgkill': 'attack_01_hit attack_01_start attack_01_trail buff eye_01',
    'EnemyFX/enemy_wlfmster': ('a_skill_end_buff a_skill_end_buff_hit a_skill_end_start a_skill_end_start_02 '
                              'b_attack_01_hit b_attack_01_hit_02 b_attack_01_start b_attack_01_start_02 b_buff_01'),
}
if args.extras:
    # Keep this list append-only. Mesh and material IDs are allocated in first-use order.
    # enemy_sgkill_passive creates enemy_sgskill_up only under vgctrl_s[aura].
    selected = {
        'EnemyFX/enemy_sgkill': 'eye_02 eye_01',
        'EnemyFX/enemy_ncrmcr': (
            'attack_start_02_01 attack_start_02_02 attack_start_03_02 attack_hit_02_01 attack_hit_02_02 '
            'c2_buff_eye_01 c2_buff_tail_01 c2_buff_waist_01 c2_buff_weapon_01 '
            'skill_03_start_01 skill_03_start_finger_01 skill_03_start_finger_02 skill_03_range_out_01'),
        'EnemyFX/enemy_wlfmster': (
            'b_buff_01_02 b_buff_01_03 b_buff_01_04 b_buff_01_05 b_buff_03 '
            'b_buff_02 b_buff_02_02 b_skill_loop_start b_skill_loop_start_02'),
        # Body/Attack casts both layers on the same event. RebornToDefault
        # uses revive_3 and revive_4 together for the Flame Soldier.
        'EnemyFX/enemy_duskld': 'attack_start_02',
        'EnemyFX/enemy_duskls': 'revive_4',
        'EnemyFX/enemy_1290': 'attack_01',
    }
prefabs = {}
groups = list(selected.items())
if args.extras:
    # The death prefab immediately starts these four effects on the same
    # mounts as AtkUp. Append last to preserve the earlier material IDs.
    groups.append(('EnemyFX/enemy_ncrmcr', 'c2_buff_eye_end_01 c2_buff_tail_end_01 '
                                          'c2_buff_waist_end_01 c2_buff_weapon_end_01'))
for key, names in groups:
    group = fx.load(key + '.json')['prefabs']
    prefix = key.split('/')[1].replace('enemy_1290', 'enemy_1290_duflm') + '_' if key.startswith('EnemyFX/') else ''
    for part in names.split():
        name = prefix + part
        prefabs[name] = group[name]

sources = {p['source_bundle'] for p in prefabs.values()}
for p in prefabs.values():
    for _, node in fx.walk(p['root']):
        ctrl = node.get('components', {}).get('Animator', {}).get('controller') or {}
        if ctrl.get('source_bundle'):
            sources.add(ctrl['source_bundle'])
bundles = {name: UnityPy.load(str(fx.local / 'BattleFX_UnityFS_Standard' / name)) for name in sorted(sources)}
fx.native_meshes = {(Path(name).stem, o.peek_name(), abs(o.path_id) % 100000): o
                    for name, env in bundles.items() for o in env.objects if o.type.name == 'Mesh'}
fx.clips = {o.peek_name(): o.read_typetree() for bundle in bundles.values() for o in bundle.objects
            if o.type.name == 'AnimationClip'}
effects = []
for name, p in prefabs.items():
    try:
        effect = fx.prefab(p)
        effect["nodes"][0]["name"] = name
        fx.add_trail_materials(effect)
        effects.append(effect)
    except Exception as e:
        print(name, repr(e))
        raise
# Scrolling meshes depend on the original wrap mode; clamping UVs leaves solid blocks.
if not args.extras:
    bolts = dest / 'Resources/TerraProjectiles'
    bolts.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(fx.local / 'BattleCommon_And_Effects/Common/common__projectile_crossbow_new.png',
                    bolts / 'projectile_crossbow_new.png')
    icons = dest / 'Resources/Scorch'
    icons.mkdir(parents=True, exist_ok=True)
    for name in ('slider_ep_back_enemy', 'slider_ep_color_enemy', 'slider_ep_fill_back_enemy',
                 'slider_ep_fill_enemy', 'sprite_ep_break_spread', 'sprite_ep_break_hint'):
        source = fx.local / 'BattleUI_Sprites/BattleCommon' / (name + '.png')
        shutil.copyfile(source, icons / source.name)
wrap = {}
def texture_settings(bundle):
    for obj in bundle.objects:
        if obj.type.name != 'Texture2D':
            continue
        name = obj.peek_name().lower()
        if name in wrap or not (fx.textures / (name + '.png')).exists():
            continue
        settings = obj.read().m_TextureSettings
        wrap[name] = dict(name=name, u=settings.m_WrapU, v=settings.m_WrapV)


for bundle in bundles.values():
    texture_settings(bundle)
for path in sorted((fx.local / 'BattleFX_UnityFS_Standard/refs/fx').rglob('*.ab')):
    texture_settings(UnityPy.load(str(path)))
recipe = dict(effects=effects, materials=list(fx.materials.values()), meshes=list(fx.meshes.values()),
              textureModes=list(wrap.values()))
(dest / 'recipe.json').write_text(fx.encode(recipe), encoding='utf8')
print(len(effects), 'effects,', len(fx.materials), 'materials,', len(fx.meshes), 'meshes,',
      sum(len(f['motion']) for f in effects), 'animated channels')
