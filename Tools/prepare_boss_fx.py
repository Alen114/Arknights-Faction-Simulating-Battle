"""Stage local faction and boss effects. Run from the project root with UnityPy installed."""
import json
import struct
import shutil
import zlib
from pathlib import Path

import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

local = Path('LocalAssets')
bp = local / 'BattleFX_Blueprints'
dest = Path('Assets/_Project/Art/ArknightsNative/BossFX')
textures = dest / 'Textures'



def load(name):
    return json.loads((bp / name).read_text(encoding='utf8'))


def encode(data):
    return json.dumps(data, separators=(',', ':'), allow_nan=False)


def walk(node, path=''):
    yield path, node
    for child in node.get('children', []):
        yield from walk(child, (path + '/' if path else '') + child['name'])


def mesh_id(ref):
    if not ref:
        return -1
    if ref.get('unresolved_mesh') == 'unity default resources:10210':
        return -2  # Unity's built-in quad
    if ref.get('unresolved_mesh') == 'unity default resources:10209':
        return -3  # Unity's built-in plane
    name = ref['obj_path']
    if name not in meshes:
        # The OBJ export mirrors X and lacks vertex alpha. Read the matching native mesh instead.
        obj = Path(name)
        source = native_meshes[obj.parent.name, ref['name'], int(obj.stem.rsplit('_', 1)[1])]
        mesh = MeshHandler(source.read())
        mesh.process()
        vertices = [dict(zip('xyz', v)) for v in mesh.m_Vertices]
        uv = [dict(zip('xy', v)) for v in mesh.m_UV0]
        colors = [dict(zip('rgba', (x / 255.0 for x in color))) for color in (mesh.m_Colors or [])]
        indices = [i for part in mesh.get_triangles() for triangle in part for i in triangle]
        assert len(vertices) == len(uv) and len(colors) in (0, len(vertices))
        meshes[name] = dict(name=ref['name'], vertices=vertices, uv=uv, colors=colors, indices=indices)
    return list(meshes).index(name)


def material_id(mat):
    identity = encode(mat)
    if identity not in materials:
        slots = []
        for prop, texture in mat.get('textures', {}).items():
            name = texture['texture'].lower()
            path = local / png_map[name]
            assert path.resolve().is_relative_to(local.resolve())
            shutil.copyfile(path, textures / (name + '.png'))
            offset = texture['offset']
            if mat['name'] == 'ray_13_ab_ZT' and prop == '_MainTex' and texture['scale']['x'] == -1:
                # This ring uses mirrored U. Unity's 2D importer clamps negative UVs to a transparent edge.
                offset = dict(offset, x=offset['x'] + 1)
            slots.append(dict(prop=prop, name=name, scale=texture['scale'], offset=offset))
        if mat['shader'] == 'Default-Particle/Builtin':
            # Soft round sprite from the same library for the engine's implicit particle texture.
            slots.append(dict(prop='_MainTex', name='star_02', scale=dict(x=1, y=1), offset=dict(x=0, y=0)))
        materials[identity] = dict(name=mat['name'], shader=mat['shader'], slots=slots,
            floats=[dict(prop=k, value=v) for k, v in mat.get('floats', {}).items()],
            colors=[dict(prop=k, value=v) for k, v in mat.get('colors', {}).items()])
    return list(materials).index(identity)


# Sample streamed material channels, transform scales and the stun effect's Euler rotation.
# Sample Unity's cubic segments at the authored rate; no animation code from the bundle runs.
def channels(clip, paths):
    bindings = clip['m_ClipBindingConstant']['genericBindings']
    muscle = clip['m_MuscleClip']
    data = muscle['m_Clip']['data']
    assert not data['m_DenseClip']['m_CurveCount']
    stream = data['m_StreamedClip']
    raw = stream['data']
    values = struct.unpack('<%df' % len(raw), struct.pack('<%dI' % len(raw), *raw))
    curves = [[] for _ in range(stream['curveCount'])]
    i = 0
    while i < len(raw):
        time, count = values[i], raw[i+1]
        i += 2
        for _ in range(count):
            curves[raw[i]].append((time, *values[i+1:i+5]))
            i += 5

    def sample(keys, t):
        start, a, b, c, d = next(k for k in reversed(keys) if k[0] <= t + 0.000001)
        dt = t - start
        return d if start < -100 else ((a*dt+b)*dt+c)*dt+d

    constants = data['m_ConstantClip']['data']
    # A transform scale binding contributes three contiguous curves. Material bindings are scalar.
    channels = []
    for binding in bindings:
        attr = binding['attribute']
        if binding['typeID'] == 4:
            transform_prop = {1: 'localPosition', 3: 'localScale', 4: 'localEulerAngles'}[attr]
            channels.extend((binding, transform_prop, axis) for axis in range(3))
        elif binding['typeID'] == 198:
            # ParticleSystem property paths use the full Unity binding value.
            particle_props = {zlib.crc32(b'ShapeModule.radius.value'): 'shapeRadius'}
            channels.append((binding, particle_props[attr], 0))
        else:
            channels.append((binding, 'active' if binding['typeID'] == 1 else None, (attr >> 28) & 3))
    assert len(channels) == len(curves) + len(constants)
    duration = muscle['m_StopTime']
    frames = round(duration * clip['m_SampleRate'])
    props = {zlib.crc32(k.encode()) & 0xfffffff: k for k in ('_MainTex_ST', '_DissolveTex_ST', '_MainColor', '_TintColor', '_DisturTex_ST', '_Amount')}
    for i, (binding, prop, axis) in enumerate(channels):
        attr = binding['attribute']
        samples = ([sample(curves[i], duration*j/frames) for j in range(frames+1)]
                   if i < len(curves) else [constants[i-len(curves)]])
        # Skip deleted nodes still referenced by the original clips.
        if binding['path'] not in paths:
            print('Unbound path', binding['path'], clip['m_Name'])
            continue
        yield dict(target=paths[binding['path']], prop=prop or props[attr & 0xfffffff],
                   component=axis, samples=samples, duration=duration,
                   loop=muscle.get('m_LoopTime', False))


# Unity 2020 native ParticleSystem and TrailRenderer lack EditorJsonUtility write support.
# Emit only the component fields. The editor owns all object links and prefab IDs.
def unity_fields(data, indent='  ', field=''):
    versions = dict(InitialModule=3, ShapeModule=6, EmissionModule=4, UVModule=2,
                    ExternalForcesModule=2, CollisionModule=4, TriggerModule=2, SubModule=2,
                    m_Parameters=3)
    version = versions.get(field)
    if 'minMaxState' in data or 'key0' in data or 'm_PreInfinity' in data:
        version = 2
    elif 'inSlope' in data:
        version = 3
    elif 'countCurve' in data:
        version = 2
    output = [indent + 'serializedVersion: ' + str(version)] if version else []
    for k, value in data.items():
        prefix = indent + k + ':'
        if isinstance(value, dict):
            if 'm_PathID' in value:
                assert not value['m_PathID']
                output.append(prefix + ' {fileID: 0}')
            else:
                output.append(prefix)
                output.append(unity_fields(value, indent+'  ', k))
        elif isinstance(value, list) and value:
            output.append(prefix)
            for item in value:
                output.append(indent + '- ' + unity_fields(item, indent+'  ').lstrip())
        else:
            output.append(prefix + ' ' + ('[]' if value == [] else str(int(value) if isinstance(value, bool) else value)))
    return '\n'.join(output)


def prefab(info):
    nodes, paths, motion = [], {}, []
    for path, n in walk(info['root']):
        components = n.get('components', {})
        ps = components.get('ParticleSystem')
        renderer = components.get('ParticleSystemRenderer') or components.get('MeshRenderer') or components.get('TrailRenderer')
        mesh = components.get('MeshFilter', {}).get('mesh') or (renderer or {}).get('mesh')
        node = dict(name=n['name'], active=n['active'], **n['transform'],
                    parent=paths[path.rpartition('/')[0]] if path else -1,
                    mesh=mesh_id(mesh), material=-1)
        if ps:
            disabled = ps.pop('_disabled_modules', [])
            for key in disabled:
                ps[key] = {'enabled': False}
            # These three layers are fired at the gameplay contact event, after Combat's windup.
            if info['prefab_name'].startswith(('skulsr_attack_01_start', 'skulsr_attack_01_end')):
                ps['startDelay']['scalar'] = 0
            ps.update(playOnAwake=True, scalingMode=0, cullingMode=3, stopAction=0,
                      useRigidbodyForVelocity=ps.pop('emitterVelocityMode') == 1)
            node['ps'] = unity_fields(ps)
            node['particleRenderer'] = renderer
            if ps.get('TrailModule', {}).get('enabled'):
                node['trailSurface'] = renderer['materials'][1]
        if renderer:
            node.update(enabled=renderer['enabled'], order=renderer['sortingOrder'],
                        material=material_id(renderer['materials'][0]) if renderer['materials'] else -1)
            if 'TrailRenderer' in components:
                node['trail'] = unity_fields({'m_Time': renderer['time'], 'm_Parameters': renderer['parameters']})
        paths[path] = len(nodes)
        nodes.append(node)
    for path, n in walk(info['root']):
        ctrl = n.get('components', {}).get('Animator', {}).get('controller') or {}
        for ref in ctrl.get('clips', []):
            if ref['generic_bindings']:
                subpaths = {zlib.crc32(k.encode()): paths[path + ('/' if path and k else '') + k] for k, _ in walk(n)}
                motion.extend(channels(clips[ref['name']], subpaths))
    return dict(name=info['prefab_name'], nodes=nodes, motion=motion)


def add_trail_materials(effect):
    for node in effect['nodes']:
        surface = node.pop('trailSurface', None)
        node['trailMaterial'] = material_id(surface) if surface else -1


if __name__ == '__main__':
    textures.mkdir(parents=True, exist_ok=True)
    png_map = load('SharedLibrary/texture_png_map.json')
    meshes, materials, prefabs = {}, {}, {}
    for file in ('Effects/skulsr.json', 'EnemyFX/enemy_bldkgt.json', 'EnemyFX/enemy_bldbld.json'):
        prefabs.update(load(file)['prefabs'])
    # Keep appended material and mesh indices stable across rebuilds. Use the daytime aruarw variant.
    for file, names in [
        ('Effects/common.json', ['common_enemy_hit_01', 'common_hit_01', 'common_gongjian_trail_01', 'common_invisible']),
        ('EnemyFX/enemy_sdkght.json', ['enemy_sdkght_attack_01_hit']),
        ('EnemyFX/enemy_aruarw.json', ['enemy_aruarw_attack_start_01', 'enemy_aruarw_attack_trail_01', 'enemy_aruarw_attack_hit_01']),
        ('EnemyFX/enemy_byokai.json', ['enemy_byokai_die_start', 'enemy_byokai_die_buff']),
    ]:
        group = load(file)['prefabs']
        prefabs.update((name, group[name]) for name in names)
    stun = load('Effects/buff.json')['prefabs']['buff_stun']
    invincible = load('Effects/common.json')['prefabs']['common_invincible_01']
    # The common blueprint references a shared controller but omits its clip list.
    inv_controller = invincible['root']['components']['Animator']['controller']
    bundles = {name: UnityPy.load(str(local / 'BattleFX_UnityFS_Standard' / name))
               for name in {prefab['source_bundle'] for prefab in [*prefabs.values(), stun]} | {inv_controller['source_bundle']}}
    native_meshes = {(Path(name).stem, o.peek_name(), abs(o.path_id) % 100000): o
                     for name, env in bundles.items() for o in env.objects if o.type.name == 'Mesh'}
    clips = {o.peek_name(): o.read_typetree() for bundle in bundles.values() for o in bundle.objects
             if o.type.name == 'AnimationClip' and ('bldkgt' in o.peek_name() or o.peek_name() in ('enemy_byokai_die_start', 'buff_dizziness_01', inv_controller['name']))}
    if not inv_controller['clips']:
        inv_controller['clips'] = [dict(name=inv_controller['name'], generic_bindings=True)]
    # The supplied skill's two background emitters have null mesh references even in the bundle.
    # Reuse the exact same-named layers of the knight's second attack, sharing both materials.
    def background_layers(prefab_name):
        return {n['name']: n['components']['ParticleSystemRenderer']
                for _, n in walk(prefabs[prefab_name]['root']) if n['name'].startswith('suck_bg_02')}


    donors = background_layers('enemy_bldkgt_c2_attack_start_02')
    for key, renderer in background_layers('enemy_bldkgt_skill_01_start_02').items():
        if not renderer['mesh']:
            assert renderer['materials'] == donors[key]['materials']
            renderer['mesh'] = donors[key]['mesh']
    effects = [prefab(p) for p in prefabs.values()]
    # Particle trail submeshes need a separate material. Append to preserve the existing material IDs.
    for effect in effects:
        add_trail_materials(effect)
    # Append after trail surfaces to preserve every existing material index.
    stun_effect = prefab(stun)
    add_trail_materials(stun_effect)
    effects.append(stun_effect)
    invincible_effect = prefab(invincible)
    add_trail_materials(invincible_effect)
    effects.append(invincible_effect)
    recipe = dict(effects=effects, materials=list(materials.values()), meshes=list(meshes.values()))
    (dest / 'recipe.json').write_text(encode(recipe), encoding='utf8')
    print(len(effects), 'effects,', len(materials), 'materials,', len(meshes), 'meshes,',
          sum(len(f['motion']) for f in effects), 'animated channels')
