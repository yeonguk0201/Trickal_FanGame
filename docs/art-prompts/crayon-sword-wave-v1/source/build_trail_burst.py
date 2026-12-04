"""Render the sword wave's motion smear and wall impact burst in Blender (Boss-Pattern-1, 2026-12-05).

Play feedback v3: "it looks like one frame sliding, not moving forward; when it meets a wall that part seems to sink
into it". Two separate layers, both in the blue and gold palettes of build_wave.py:

- trail-<palette>.png: one 384 x 352 image covering 4.8 x 4.4 world units. A soft glow band with speed streaks that
  brighten toward the right edge (+x, the crescent) and fade out to the left. Unity stretches it along the flight
  from the wave's start up to the crescent, so it must read when stretched horizontally.
- burst-<palette>.png: a 4 x 2 sheet of 256 x 256 cells, 2 x 2 world units each. The wall is at +x; a flash, a
  half ring and shards burst back toward -x, away from the wall. Unity turns +x along the wave's flight.

Usage (repository root):
    python tools/blender/run.py --script docs/art-prompts/crayon-sword-wave-v1/source/build_trail_burst.py \
        --output output/crayon-sword-wave-v1/extras
"""
import argparse
import json
import math
from pathlib import Path
import random
import sys

import bpy

parser = argparse.ArgumentParser()
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:])
OUT = args.output.resolve()
SEED = 261206
BURST_FRAMES = 8

PALETTES = {
    'blue': {'glow': (.04, .30, 1.0), 'streak': (.25, .62, 1.0), 'white': (.85, .95, 1.0), 'deep': (.02, .14, .8)},
    'gold': {'glow': (1.0, .42, .02), 'streak': (1.0, .66, .16), 'white': (1.0, .96, .80), 'deep': (.8, .22, .0)},
}

scene = bpy.context.scene
for obj in list(bpy.data.objects):
    bpy.data.objects.remove(obj, do_unlink=True)
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 40
scene.cycles.transparent_max_bounces = 64
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.film_transparent = True
scene.view_settings.view_transform = 'Standard'
scene.world.color = (0, 0, 0)


def material(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    coverage = nodes.new('ShaderNodeAttribute')
    coverage.attribute_name = 'coverage'
    alpha = nodes.new('ShaderNodeMath')
    alpha.operation = 'MULTIPLY'
    links.new(coverage.outputs['Fac'], alpha.inputs[0])
    clear = nodes.new('ShaderNodeBsdfTransparent')
    light = nodes.new('ShaderNodeEmission')
    mix = nodes.new('ShaderNodeMixShader')
    links.new(alpha.outputs[0], mix.inputs[0])
    links.new(clear.outputs[0], mix.inputs[1])
    links.new(light.outputs[0], mix.inputs[2])
    output = nodes.new('ShaderNodeOutputMaterial')
    links.new(mix.outputs[0], output.inputs['Surface'])
    return mat


MATS = {}


def mat(key, color, strength, opacity):
    if key not in MATS:
        MATS[key] = material(key)
    nodes = MATS[key].node_tree.nodes
    nodes['Emission'].inputs['Color'].default_value = (*color, 1)
    nodes['Emission'].inputs['Strength'].default_value = strength
    nodes['Math'].inputs[1].default_value = opacity
    return MATS[key]


def mesh(name, material_, verts, faces, coverage, z):
    data = bpy.data.meshes.new(name)
    data.from_pydata([(x, y, z) for x, y in verts], [], faces)
    data.update()
    attribute = data.attributes.new('coverage', 'FLOAT', 'POINT')
    attribute.data.foreach_set('value', coverage)
    data.materials.append(material_)
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    return obj


def band(name, material_, x0, x1, y, half, z, head_power=1.4, feather=False, rows=32):
    """A horizontal ribbon from x0 (tail, transparent) to x1 (head, opaque), tapered at both ends."""
    bands = (-1, -.5, 0, .5, 1) if feather else (-1, 0, 1)
    verts, cover, faces = [], [], []
    for i in range(rows + 1):
        u = i / rows
        x = x0 + (x1 - x0) * u
        width = half * math.sin(math.pi * (.08 + .9 * u)) ** .5
        for b in bands:
            verts.append((x, y + b * width))
            cover.append(u ** head_power * ((1 - abs(b)) if feather else 1.0))
    stride = len(bands)
    for i in range(rows):
        for j in range(stride - 1):
            a = i * stride + j
            faces.append((a, a + stride, a + stride + 1, a + 1))
    return mesh(name, material_, verts, faces, cover, z)


def radial(name, material_, angle_deg, r0, r1, half, z, power=1.0):
    """A needle along angle from r0 (tail) to r1 (head)."""
    obj = band(name, material_, r0, r1, 0, half, z, head_power=power)
    obj.rotation_euler.z = math.radians(angle_deg)
    return obj


def disk(name, material_, radius, z, segments=40):
    verts, cover, faces = [(0, 0)], [1.0], []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        verts.append((radius * math.cos(a), radius * math.sin(a)))
        cover.append(0.0)
    for i in range(segments):
        faces.append((0, 1 + i, 1 + (i + 1) % segments))
    return mesh(name, material_, verts, faces, cover, z)


def arc(name, material_, radius, half_width, from_deg, to_deg, z, segments=48):
    verts, cover, faces = [], [], []
    for i in range(segments + 1):
        u = i / segments
        a = math.radians(from_deg + (to_deg - from_deg) * u)
        fade = math.sin(math.pi * u)
        for b in (-1, 0, 1):
            r = radius + b * half_width * fade
            verts.append((r * math.cos(a), r * math.sin(a)))
            cover.append(fade * (1 - abs(b) * .7))
    for i in range(segments):
        for j in range(2):
            a = i * 3 + j
            faces.append((a, a + 3, a + 4, a + 1))
    return mesh(name, material_, verts, faces, cover, z)


def clear_meshes():
    for obj in list(bpy.data.objects):
        if obj.type == 'MESH':
            bpy.data.objects.remove(obj, do_unlink=True)


bpy.ops.object.camera_add(location=(0, 0, 12))
camera = bpy.context.object
camera.data.type = 'ORTHO'
scene.camera = camera

scene.use_nodes = True
nodes = scene.node_tree.nodes
nodes.clear()
render = nodes.new('CompositorNodeRLayers')
glow = nodes.new('CompositorNodeGlare')
glow.glare_type = 'FOG_GLOW'
glow.quality = 'HIGH'
glow.threshold = .7
glow.size = 8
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


def build_trail(colors):
    clear_meshes()
    rng = random.Random(SEED)
    # Cell spans x -2.4..2.4, y -2.2..2.2; the head sits just inside the right edge.
    band('Glow band', mat('trail glow', colors['glow'], 1.0, .9), -2.35, 2.2, 0, 1.35, -.2, head_power=1.1,
         feather=True)
    band('Deep core band', mat('trail deep', colors['glow'], 1.3, .8), -2.0, 2.2, 0, .6, -.1, head_power=1.4,
         feather=True)
    for i in range(22):
        y = rng.uniform(-1.85, 1.85) * (1 - .35 * rng.random())
        length = rng.uniform(1.6, 4.4)
        head = 2.25 - rng.uniform(0, .5) - abs(y) * .25
        white = i % 6 == 0
        band(f'Streak {i:02d}', mat('trail white' if white else 'trail streak',
                                     colors['white'] if white else colors['streak'],
                                     3.0 if white else 1.3, .95),
             head - length, head, y, rng.uniform(.012, .04) * (1.6 if white else 1), .0 + i * .001)


def build_burst(colors, frame):
    clear_meshes()
    rng = random.Random(SEED + 7)
    # The last frame keeps a trace; Unity fades nothing after it.
    t = frame / BURST_FRAMES
    ease = 1 - (1 - t) ** 2.2
    # Wall face at x = +.35; everything bursts back toward -x.
    flash = max(0.0, 1 - t / .45)
    if flash > 0:
        core = disk('Flash core', mat('flash white', colors['white'], 4.5, flash), .18 + .25 * ease, .2)
        core.location.x = .3
        halo = disk('Flash halo', mat('burst glow', colors['glow'], 1.2, .8 * flash), .45 + .4 * ease, .1)
        halo.location.x = .3
    ring_alpha = (1 - t) ** 1.3
    ring = arc('Half ring', mat('burst ring', colors['streak'], 1.6, ring_alpha), .15 + .7 * ease, .06,
               95, 265, .15)
    ring.location.x = .32
    for i in range(16):
        angle = rng.uniform(105, 255)
        speed = rng.uniform(.55, 1.0)
        reach = .1 + .78 * speed * ease
        length = (.18 + .32 * speed) * (1 - .6 * t)
        white = i % 3 == 0
        needle = radial(f'Shard {i:02d}', mat('burst white' if white else 'burst shard',
                                               colors['white'] if white else colors['streak'],
                                               4.0 if white else 1.6, (1 - t) ** .9),
                        angle, max(0.0, reach - length), reach, rng.uniform(.012, .028), .18 + i * .001, power=.6)
        needle.location.x = .3


results = {}
for palette, colors in PALETTES.items():
    scene.render.resolution_x, scene.render.resolution_y = 384, 352
    camera.data.ortho_scale = 4.8
    build_trail(colors)
    scene.render.filepath = str(OUT / f'trail-{palette}.png')
    bpy.ops.render.render(write_still=True)

    scene.render.resolution_x, scene.render.resolution_y = 256, 256
    camera.data.ortho_scale = 2.0
    for frame in range(BURST_FRAMES):
        build_burst(colors, frame)
        scene.render.filepath = str(OUT / 'burst' / palette / f'{frame:02d}.png')
        bpy.ops.render.render(write_still=True)
    results[palette] = True

(OUT / 'manifest.json').write_text(json.dumps({
    'blender': bpy.app.version_string, 'seed': SEED, 'trail_px': [384, 352], 'trail_world': [4.8, 4.4],
    'burst_cell_px': [256, 256], 'burst_cell_world': [2, 2], 'burst_frames': BURST_FRAMES,
    'palettes': list(PALETTES),
}, indent=2) + '\n', encoding='utf-8')
print('CRAYON_SWORD_WAVE_EXTRAS_OK')
