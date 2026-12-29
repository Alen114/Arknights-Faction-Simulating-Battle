"""Prepare EP03 battle effects from LocalAssets without rebuilding the EP01/02 libraries."""
import argparse
from pathlib import Path
import UnityPy
import prepare_boss_fx as fx

parser = argparse.ArgumentParser()
parser.add_argument('--project', type=Path, default=Path('.'))
dest = parser.parse_args().project / 'Assets/_Project/Art/ArknightsNative/EP03FX'
fx.textures = dest / 'Textures'
fx.textures.mkdir(parents=True, exist_ok=True)
fx.png_map = fx.load('SharedLibrary/texture_png_map.json')
fx.png_map.update({
    'avg_star_04': 'BattleCommon_And_Effects/Common/sharedbattle__AVG_star_04.png',
    'avg_trail_04': 'BattleCommon_And_Effects/Common/sharedbattle__AVG_trail_04.png',
    'avg_mask_07': 'BattleCommon_And_Effects/Common/sharedbattle__AVG_mask_07.png',
    'mask_15_c 1': 'BattleFX_Textures/mask/mask_15_C_1.png',
    'mint_x#o_02': 'BattleFX_Textures/mask/mint_X_O_02.png',
    # blkswb_35 uses a translucent 2x2 sheet (4795310593168521635), not the opaque 128px namesake.
    'smoke_47': 'BattleFX_Textures/smoke/smoke_47_21635.png',
})
fx.meshes, fx.materials = {}, {}
# Keep the list append-only. Material and mesh IDs are determined by first use.
selected = {
    'sfjin': 'die_01',
    'sfzhi': 'attack_hit_01 die_01 trail_01',
    'sfden': '02_buff_01 attack_hit_01 attack_start_01 die_01 skill_range_01',
    'sfji': ('02_attack_02_hit_02 02_attack_02_start_02 02_attack_02_weapon_02 '
             '02_buff_01 02_buff_02 02_buff_03 02_buff_04 02_buff_end_01 02_buff_end_02 '
             '02_buff_end_03 02_buff_end_04 attack_01_hit_01 attack_01_start_01'),
    'msfyin': 'idle_02',
    'msfzhi': 'idle_02',
    'msfden': 'idle_02',
    'msfji': 'idle_02',
    'dsbasi': 'attack_hit',
    'dsdivi': 'attack_hit attack_start_01 attack_start_02 attack_trail',
    'dsfull': 'attack_hit buff_01 buff_02 buff_03 buff_04 die_01',
    'dsbish': ('blood_01 c1_buff_01 c1_line_01 c1_line_01_end c1_line_02 c1_skill02_buff_01 '
               'c1_start_01 c2_buff_01 c2_skill01_buff_01 c2_skill01_buff_02 c2_skill02_start_01 '
               'call call_birth die invincible_01 revive_loop_end'),
    'common': 'nerve_injury_01_hit 061_palsy_overflow_numb_01',
}
prefabs = {}
for group, parts in selected.items():
    prefix = 'common' if group == 'common' else 'enemy_' + group
    key = 'Effects/common' if group == 'common' else 'EnemyFX/' + prefix
    definitions = fx.load(key + '.json')['prefabs']
    for suffix in parts.split():
        name = prefix + '_' + suffix
        prefabs[name] = definitions[name]
# Append after the common effects so the existing material and mesh indices stay stable.
maritus = fx.load('EnemyFX/enemy_dsbish.json')['prefabs']
for part in ('c2_screen', 'c2_skill02_ground', 'revive_loop', 'revive_loop_01'):
    name = 'enemy_dsbish_' + part
    prefabs[name] = maritus[name]
# Append the looping lightning marks and the distinct attack-interrupt burst.
common = fx.load('Effects/common.json')['prefabs']
for suffix in ('01', '02', '03', 'hit_01'):
    name = 'common_061_numb_' + suffix
    prefabs[name] = common[name]
sources = {p['source_bundle'] for p in prefabs.values()}
for prefab in prefabs.values():
    for _, node in fx.walk(prefab['root']):
        controller = node.get('components', {}).get('Animator', {}).get('controller') or {}
        if controller.get('source_bundle'):
            sources.add(controller['source_bundle'])
standard = fx.local / 'BattleFX_UnityFS_Standard'
bundles = {name: UnityPy.load(str(standard / name)) for name in sorted(sources)}
fx.native_meshes = {(Path(name).stem, o.peek_name(), abs(o.path_id) % 100000): o
                    for name, env in bundles.items() for o in env.objects if o.type.name == 'Mesh'}
fx.clips = {o.peek_name(): o.read_typetree() for bundle in bundles.values() for o in bundle.objects
            if o.type.name == 'AnimationClip'}
# The screen controller lives in sharedbattle, outside the prefab bundle. Its
# blueprint leaves clips empty, but the same-named one-second fade is present.
screen = prefabs['enemy_dsbish_c2_screen']['root']['components']['Animator']['controller']
if not screen['clips']:
    screen['clips'] = [dict(name=screen['name'], generic_bindings=True)]
effects = []
for name, prefab in prefabs.items():
    try:
        # The BP stores mesh emitter references as local bundle path IDs, separately
        # from the renderer mesh. Resolve them before serializing the particle fields.
        emitters, lines = {}, {}
        stem = Path(prefab['source_bundle']).stem
        for index, (_, node) in enumerate(fx.walk(prefab['root'])):
            components = node.get('components', {})
            if components.get('ParticleSystem', {}).get('TrailModule', {}).get('enabled'):
                surfaces = components['ParticleSystemRenderer']['materials']
                # In the source renderer only a trail material is populated.
                if len(surfaces) == 1:
                    surfaces.append(surfaces[0])
            shape = components.get('ParticleSystem', {}).get('ShapeModule', {}).get('m_Mesh')
            if shape and shape['m_PathID']:
                path_id = shape['m_PathID']
                key = next(k for k, v in fx.native_meshes.items() if k[0] == stem and v.path_id == path_id)
                emitters[index] = fx.mesh_id(dict(name=key[1], obj_path=f'{stem}/{key[1]}_{key[2]}.obj'))
                shape['m_PathID'] = 0
            line = components.get('LineRenderer')
            if line:
                lines[index] = dict(material=fx.material_id(line['materials'][0]), enabled=line['enabled'],
                                    lineWidth=line['parameters']['widthMultiplier'], order=line['sortingOrder'])
        effect = fx.prefab(prefab)
        for index, mesh in emitters.items():
            effect['nodes'][index]['shapeMeshPlusOne'] = mesh + 1
        for index, renderer in lines.items():
            effect['nodes'][index].update(renderer)
        effect['nodes'][0]['name'] = name
        fx.add_trail_materials(effect)
        effects.append(effect)
    except Exception as exc:
        print(name, repr(exc))
        raise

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
for path in sorted((standard / 'refs/fx').rglob('*.ab')):
    texture_settings(UnityPy.load(str(path)))
recipe = dict(effects=effects, materials=list(fx.materials.values()), meshes=list(fx.meshes.values()),
              textureModes=list(wrap.values()))
(dest / 'recipe.json').write_text(fx.encode(recipe), encoding='utf8')
print(len(effects), 'effects,', len(fx.materials), 'materials,', len(fx.meshes), 'meshes,',
      sum(len(f['motion']) for f in effects), 'animated channels')
