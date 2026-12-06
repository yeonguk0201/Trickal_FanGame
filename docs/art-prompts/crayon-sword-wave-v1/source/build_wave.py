"""Build the crayon hero's flying sword wave in Blender and render its frames (Boss-Pattern-1, 2026-12-05).

The wave flies toward +x. v3 (2026-12-05 Play feedback "more like a crescent moon", user reference): a near-circular
rim wraps 250 degrees around a dim smoky hollow; the energy gathers in the thick white-hot front, and the rim thins
to hairline tips that curl back behind it. A colored halo, torn energy strokes, short streaks and sparks sit on it.
Two palettes from one build: blue for the hero, gold for the golden hero. Each frame is rebuilt from its parameters,
so the flight loop repeats exactly: frames 0-3 unfurl the rim from the front, frames 4-11 are an 8-frame loop.

The circle is 5 across (smaller than the rift's drawn 7.4 on purpose). A cell is 5.6 x 6 world units
(448 x 480 px). The apex of the leading edge sits at x = APEX_X; Unity puts it on the wave front.

Usage (repository root):
    python tools/blender/run.py --script docs/art-prompts/crayon-sword-wave-v1/source/build_wave.py \
        --output output/crayon-sword-wave-v1
Set BLENDER_WAVE_PEAK_ONLY=1 to render only the representative loop frame.
"""
import argparse
import json
import math
import os
from pathlib import Path
import random
import sys

import bpy

parser = argparse.ArgumentParser()
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:])
OUT = args.output.resolve()
PALETTES = {
    # layer: (color, emission strength, opacity). Colored layers stay near 1 so Standard view keeps their hue;
    # only the core, edge and white streaks burn to white.
    'blue': {
        'smoke': ((.02, .10, .55), .9, .7), 'rim': ((.2, .55, 1.0), 1.6, 1.0),
        'aura': ((.01, .16, 1.0), 1.0, .5), 'halo': ((.03, .26, 1.0), 1.0, .72),
        'body': ((.05, .38, 1.0), 1.0, .95), 'torn': ((.22, .58, 1.0), 1.1, .85),
        'core': ((.72, .90, 1.0), 3.2, .9), 'edge': ((.90, .97, 1.0), 8.0, 1.0),
        'streak': ((.10, .45, 1.0), 1.2, .95), 'streak_white': ((.75, .92, 1.0), 3.5, .9),
        'spark': ((.60, .88, 1.0), 5.0, 1.0),
    },
    'gold': {
        'smoke': ((.55, .16, .0), .9, .7), 'rim': ((1.0, .6, .15), 1.6, 1.0),
        'aura': ((1.0, .26, .0), 1.0, .5), 'halo': ((1.0, .38, .0), 1.0, .72),
        'body': ((1.0, .54, .02), 1.0, .95), 'torn': ((1.0, .72, .16), 1.1, .85),
        'core': ((1.0, .92, .62), 3.2, .9), 'edge': ((1.0, .98, .86), 8.0, 1.0),
        'streak': ((1.0, .55, .06), 1.2, .95), 'streak_white': ((1.0, .92, .66), 3.5, .9),
        'spark': ((1.0, .86, .45), 5.0, 1.0),
    },
}
for palette in PALETTES:
    (OUT / 'frames' / palette).mkdir(parents=True, exist_ok=True)
SOURCE = Path(__file__).resolve().parent

CELL_PX = (448, 480)
CELL_WORLD = (5.6, 6.0)
RADIUS = 2.5           # the rim's circle is 5 across
SWEEP_DEG = 125.0      # half angle of the rim (v1 58, v2 75: too flat for a crescent moon)
APEX_X = 2.25          # leading edge apex in cell coordinates (cell spans -2.8..2.8)
LEFT_LIMIT = -CELL_WORLD[0] / 2 + .12
CENTER_X = APEX_X - RADIUS
SPAWN = (0.32, 0.58, 0.82, 1.0)
LOOP = 8
SEED = 261205

bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
for obj in list(bpy.data.objects):
    bpy.data.objects.remove(obj, do_unlink=True)
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 48
scene.cycles.transparent_max_bounces = 64
scene.render.resolution_x, scene.render.resolution_y = CELL_PX
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.film_transparent = True
scene.view_settings.view_transform = 'Standard'
scene.world.color = (0, 0, 0)

LAYER_NAMES = ('00 Energy aura', '01 Soft halo', '02 Smoky hollow', '03 Torn inner strokes', '04 Hot core',
               '05 White leading edge', '06 Speed streaks', '07 Needle sparks')
layers = {}
for name in LAYER_NAMES:
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    layers[name] = collection


def material(name, color, strength, opacity, noise_scale=0.0):
    """Emission over transparency. Alpha = vertex coverage x opacity, optionally broken up by a fixed noise."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    coverage = nodes.new('ShaderNodeAttribute')
    coverage.attribute_name = 'coverage'
    alpha = nodes.new('ShaderNodeMath')
    alpha.operation = 'MULTIPLY'
    alpha.inputs[1].default_value = opacity
    links.new(coverage.outputs['Fac'], alpha.inputs[0])
    out_alpha = alpha.outputs[0]
    if noise_scale:
        coord = nodes.new('ShaderNodeTexCoord')
        mapping = nodes.new('ShaderNodeMapping')
        mapping.name = 'Loop offset'
        links.new(coord.outputs['Object'], mapping.inputs['Vector'])
        noise = nodes.new('ShaderNodeTexNoise')
        noise.noise_dimensions = '3D'
        noise.inputs['Scale'].default_value = noise_scale
        noise.inputs['Detail'].default_value = 4.0
        noise.inputs['Roughness'].default_value = 0.7
        links.new(mapping.outputs['Vector'], noise.inputs['Vector'])
        ramp = nodes.new('ShaderNodeMapRange')
        ramp.inputs['From Min'].default_value = 0.30
        ramp.inputs['From Max'].default_value = 0.40
        links.new(noise.outputs['Fac'], ramp.inputs['Value'])
        broken = nodes.new('ShaderNodeMath')
        broken.operation = 'MULTIPLY'
        links.new(out_alpha, broken.inputs[0])
        links.new(ramp.outputs['Result'], broken.inputs[1])
        out_alpha = broken.outputs[0]
    clear = nodes.new('ShaderNodeBsdfTransparent')
    light = nodes.new('ShaderNodeEmission')
    light.inputs['Color'].default_value = (*color, 1)
    light.inputs['Strength'].default_value = strength
    mix = nodes.new('ShaderNodeMixShader')
    links.new(out_alpha, mix.inputs[0])
    links.new(clear.outputs[0], mix.inputs[1])
    links.new(light.outputs[0], mix.inputs[2])
    output = nodes.new('ShaderNodeOutputMaterial')
    links.new(mix.outputs[0], output.inputs['Surface'])
    return mat


M = {
    'smoke': material('Smoky hollow', (1, 1, 1), 1, 1, noise_scale=2.6),
    'rim': material('Colored rim', (1, 1, 1), 1, 1),
    'aura': material('Energy aura', (1, 1, 1), 1, 1),
    'halo': material('Colored halo', (1, 1, 1), 1, 1),
    'body': material('Energy crescent body', (1, 1, 1), 1, 1),
    'torn': material('Torn energy strokes', (1, 1, 1), 1, 1, noise_scale=5.5),
    'core': material('Hot white core', (1, 1, 1), 1, 1),
    'edge': material('White-hot leading edge', (1, 1, 1), 1, 1),
    'streak': material('Colored speed streak', (1, 1, 1), 1, 1),
    'streak_white': material('White speed streak', (1, 1, 1), 1, 1),
    'spark': material('Needle spark', (1, 1, 1), 1, 1),
}


def apply_palette(name):
    for key, (color, strength, opacity) in PALETTES[name].items():
        nodes = M[key].node_tree.nodes
        nodes['Emission'].inputs['Color'].default_value = (*color, 1)
        M[key]['base_strength'] = strength
        nodes['Math'].inputs[1].default_value = opacity


def mesh_object(name, layer, mat, verts, faces, coverage, z):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x, y, z) for x, y in verts], [], faces)
    mesh.update()
    data = mesh.attributes.new('coverage', 'FLOAT', 'POINT')
    data.data.foreach_set('value', coverage)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    layers[layer].objects.link(obj)
    return obj


def strip(name, layer, mat, rows, bands, z, coverage_of):
    """rows: list of (point_fn(band) -> (x, y)); bands: cross-section values; coverage_of(row, band) -> alpha."""
    verts, cover, faces = [], [], []
    for r, row in enumerate(rows):
        for band in bands:
            verts.append(row(band))
            cover.append(coverage_of(r, band))
    stride = len(bands)
    for r in range(len(rows) - 1):
        for b in range(stride - 1):
            a = r * stride + b
            faces.append((a, a + stride, a + stride + 1, a + 1))
    return mesh_object(name, layer, mat, verts, faces, cover, z)


def crescent(name, layer, mat, radius, thickness, sweep_deg, z, feather=False, rough=0.0, phase=0.0,
             offset_x=0.0, taper=0.9, skew=0.0, gradient=False, center_deg=0.0):
    """An arc band whose outer rim is at `radius`; it thickens toward the middle and tapers to points."""
    count = 120
    bands = (0, .3, .6, 1) if feather else (0, .25, .55, 1) if gradient else (0, 1)
    rows = []
    for i in range(count + 1):
        u = i / count
        angle = math.radians(center_deg - sweep_deg + 2 * sweep_deg * u)
        # Tips are sharper on the trailing side: a little skew bends the thickness toward one end.
        shape = max(0.0, math.sin(math.pi * min(1.0, max(0.0, u + skew * (u - .5)))))
        wobble = 1 + rough * (.5 * math.sin(u * 47 + phase) + .3 * math.sin(u * 113 + 2 * phase))
        width = thickness * shape ** taper * wobble
        cx = CENTER_X + offset_x

        def point(band, angle=angle, width=width, cx=cx):
            r = radius - band * width
            return cx + r * math.cos(angle), r * math.sin(angle)
        rows.append(point)
    if feather:
        def cover(row, band):
            return 1 - abs(band - .45) / .55
    elif gradient:
        # Solid at the rim, thinning toward the hollow of the crescent.
        def cover(row, band):
            return max(0.0, 1 - band ** 1.6)
    else:
        def cover(row, band):
            return 1.0
    return strip(name, layer, mat, rows, bands, z, cover)


def line(name, layer, mat, x0, x1, y, width, z, fade_tail=True, alpha=1.0):
    """A straight needle from x1 (head, bright) back to x0 (tail, faded), tapered at both ends."""
    x0 = max(x0, LEFT_LIMIT)
    if x1 - x0 < .05:
        return None
    count = 24
    rows = []
    for i in range(count + 1):
        u = i / count
        x = x0 + (x1 - x0) * u
        w = width * math.sin(math.pi * (.15 + .85 * u)) ** .6

        def point(band, x=x, w=w):
            return x, y + band * w
        rows.append(point)

    def cover(row, band):
        u = row / count
        return alpha * (u ** 1.4 if fade_tail else 1.0)
    return strip(name, layer, mat, rows, (-1, 0, 1), z, cover)


def arc_x(y):
    """x of the leading rim at height y (|y| <= RADIUS)."""
    return CENTER_X + math.sqrt(max(0.0, RADIUS * RADIUS - y * y))


def build(extent, loop_phase, intensity):
    """extent 0..1 opens the crescent from its middle; loop_phase 0..1 drives the repeating trail."""
    for obj in list(bpy.data.objects):
        if obj.type == 'MESH':
            bpy.data.objects.remove(obj, do_unlink=True)
    rng = random.Random(SEED)
    sweep = SWEEP_DEG * extent
    turn = 2 * math.pi * loop_phase
    for mat in M.values():
        mapping = mat.node_tree.nodes.get('Loop offset')
        if mapping:
            # A closed path through the noise keeps the loop seamless.
            mapping.inputs['Location'].default_value = (.35 * math.cos(turn), .35 * math.sin(turn), 0)
        mat.node_tree.nodes['Emission'].inputs['Strength'].default_value = (
            mat['base_strength'] * intensity)

    # The rim: a hairline all the way round, swelling only at the front.
    crescent('Aura', '00 Energy aura', M['aura'], RADIUS + .1, 1.3, sweep * .7, -.3, feather=True, taper=1.2)
    crescent('Halo', '01 Soft halo', M['halo'], RADIUS + .12, .42, sweep * .96, -.2, feather=True, taper=.8)
    crescent('Smoke', '02 Smoky hollow', M['smoke'], RADIUS - .04, 1.25, sweep * .72, -.1, gradient=True,
             taper=1.7, rough=.2, phase=turn, center_deg=-10)
    crescent('Body', '02 Smoky hollow', M['body'], RADIUS, .34, sweep * .9, 0, gradient=True, taper=1.25,
             rough=.1, phase=turn, center_deg=-6)
    for i in range(10):
        crescent(f'Torn stroke {i}', '03 Torn inner strokes', M['torn'], RADIUS - rng.uniform(.05, .5),
                 rng.uniform(.03, .11), sweep * rng.uniform(.18, .42), .05 + i * .002,
                 rough=.4, phase=turn + i, center_deg=rng.uniform(-38, 30), taper=.8)
    crescent('Core', '04 Hot core', M['core'], RADIUS - .01, .3, sweep * .44, .1, taper=1.3, gradient=True,
             center_deg=-8)
    # Colored hairline all round; white-hot only across the front.
    crescent('Rim', '05 White leading edge', M['rim'], RADIUS + .01, .06, sweep, .11, taper=.35)
    crescent('Hot edge', '05 White leading edge', M['edge'], RADIUS + .015, .08, sweep * .55, .12, taper=.6,
             center_deg=-6)

    # Short streaks and sparks behind the bright front only; their phases are fixed so the loop closes.
    half = RADIUS * .7 * min(1.0, sweep / 60.0)
    for i in range(10):
        y = rng.uniform(-1, 1) * RADIUS * .7
        length = rng.uniform(.5, 1.3)
        width = rng.uniform(.01, .035)
        start = rng.random()
        white = i % 5 == 0
        if abs(y) > half:
            continue
        f = (start + loop_phase) % 1.0
        head = arc_x(y) - .45 - f * 1.1
        visible = length * (1 - .45 * f) * extent
        fade = math.sin(math.pi * f) ** .5
        line(f'Streak {i:02d}', '06 Speed streaks', M['streak_white' if white else 'streak'],
             head - visible, head, y, width * (1 - .5 * f), .02, alpha=fade * .8)
    for i in range(12):
        y = rng.uniform(-1, 1) * RADIUS * .75
        start = rng.random()
        f = (start + loop_phase) % 1.0
        if abs(y) > half or f > .85:
            continue
        head = arc_x(y) - .15 - f * 1.6
        length = rng.uniform(.1, .26) * (1 - f)
        line(f'Spark {i:02d}', '07 Needle sparks', M['spark'], head - length, head, y + .08 * math.sin(turn + i),
             rng.uniform(.006, .013), .15, fade_tail=False)



bpy.ops.object.camera_add(location=(0, 0, 12))
camera = bpy.context.object
camera.name = 'Fixed orthographic cell camera'
camera.data.type = 'ORTHO'
camera.data.ortho_scale = CELL_WORLD[1]
scene.camera = camera

scene.use_nodes = True
nodes = scene.node_tree.nodes
nodes.clear()
render = nodes.new('CompositorNodeRLayers')
glow = nodes.new('CompositorNodeGlare')
glow.glare_type = 'FOG_GLOW'
glow.quality = 'HIGH'
glow.threshold = .7
glow.size = 9
glow.mix = 0
scene.node_tree.links.new(render.outputs['Image'], glow.inputs['Image'])
luma = nodes.new('CompositorNodeRGBToBW')
scene.node_tree.links.new(glow.outputs['Image'], luma.inputs[0])
alpha = nodes.new('CompositorNodeMath')
alpha.operation = 'MAXIMUM'
alpha.use_clamp = True
scene.node_tree.links.new(render.outputs['Alpha'], alpha.inputs[0])
scene.node_tree.links.new(luma.outputs[0], alpha.inputs[1])
set_alpha = nodes.new('CompositorNodeSetAlpha')
scene.node_tree.links.new(glow.outputs['Image'], set_alpha.inputs['Image'])
scene.node_tree.links.new(alpha.outputs[0], set_alpha.inputs['Alpha'])
composite = nodes.new('CompositorNodeComposite')
scene.node_tree.links.new(set_alpha.outputs[0], composite.inputs[0])

plan = [(extent, 0.0, 1.0 + .5 * (index == 3)) for index, extent in enumerate(SPAWN)]
plan += [(1.0, step / LOOP, 1.0) for step in range(LOOP)]
if os.environ.get('BLENDER_WAVE_PEAK_ONLY') == '1':
    plan_indices = [4]
else:
    plan_indices = range(len(plan))
for palette in PALETTES:
    apply_palette(palette)
    for index in plan_indices:
        extent, phase, intensity = plan[index]
        build(extent, phase, intensity)
        scene.render.filepath = str(OUT / 'frames' / palette / f'{index:02d}.png')
        bpy.ops.render.render(write_still=True)

apply_palette('blue')
build(1.0, 0.0, 1.0)
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'crayon-sword-wave.blend'))
(OUT / 'manifest.json').write_text(json.dumps({
    'version': 'crayon sword wave v3', 'palettes': list(PALETTES), 'sweep_degrees': SWEEP_DEG, 'radius': RADIUS, 'blender': bpy.app.version_string, 'seed': SEED,
    'cell_px': CELL_PX, 'cell_world': CELL_WORLD, 'apex_x': APEX_X,
    'spawn_frames': len(SPAWN), 'loop_frames': LOOP, 'layers': LAYER_NAMES,
    'color_management': 'Standard', 'samples': scene.cycles.samples,
}, indent=2) + '\n', encoding='utf-8')
print('CRAYON_SWORD_WAVE_OK')
