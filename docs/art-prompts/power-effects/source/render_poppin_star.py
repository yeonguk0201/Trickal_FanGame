"""Build the editable Poppin Star artwork and render the two Unity sequences."""
import argparse
import math
from pathlib import Path
import random
import sys

import bpy


def ink(hex_color):
    rgb = [int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    linear = [c / 12.92 if c < 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    material = bpy.data.materials.new(hex_color)
    material.diffuse_color = (*linear, 1)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    nodes.clear()
    emission = nodes.new("ShaderNodeEmission")
    emission.inputs[0].default_value = (*linear, 1)
    material.node_tree.links.new(emission.outputs[0], nodes.new("ShaderNodeOutputMaterial").inputs[0])
    return material


def group(name, parent=None):
    obj = bpy.data.objects.new(name, None)
    scene.collection.objects.link(obj)
    obj.parent = parent
    return obj


def shape(name, points, material, parent, depth):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x, y, depth) for x, y in points], [], [tuple(range(len(points)))])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    obj.parent = parent
    mesh.materials.append(material)


def polar(radius, angle):
    return radius * math.cos(angle), radius * math.sin(angle)


def crystal(parent, radius):
    outline = [polar(radius * (1 if i % 2 == 0 else 0.49), i * math.tau / 12 + 0.23)
               for i in range(12)]
    shape("Deep teal edge", [(x * 1.06, y * 1.06) for x, y in outline], teal, parent, 0)
    for i in range(6):
        left, tip, right = (outline[(2 * i + offset) % 12] for offset in (-1, 0, 1))
        ridge = polar(radius * 0.31, i * math.tau / 6 + 0.23)
        shape("Bright facet", [(0, 0), left, tip, ridge], ice if i in (0, 1, 2) else mint, parent, 0.02)
        shape("Shadow facet", [(0, 0), ridge, tip, right], mint if i in (0, 1) else blue, parent, 0.02)
    shape("White crystal glint", [(0, .23), (.065, .06), (.30, 0), (.065, -.06),
                                 (0, -.17), (-.061, -.054), (-.19, 0), (-.061, .054)],
          white, parent, 0.04)


def animate(obj, poses):
    for frame, x, y, sx, sy, angle in poses:
        obj.location.x, obj.location.y = x, y
        obj.scale = (sx, sy, 1)
        obj.rotation_euler.z = angle
        for channel in ("location", "scale", "rotation_euler"):
            obj.keyframe_insert(data_path=channel, frame=frame)


def burst_ring(parent, radius, width, material, depth):
    # Segmented geometry keeps the centre transparent throughout the expansion.
    count = 28
    for i in range(count):
        a, b = i * math.tau / count, (i + 1) * math.tau / count
        shape("Ground arc", [polar(radius, a), polar(radius, b),
                             polar(radius - width, b), polar(radius - width, a)], material, parent, depth)


def build_fall():
    fall = group("Fall sequence")
    tail = group("Gold flame ribbons", fall)
    shape("Orange outer ribbon", [(-.34, -.25), (-.38, .08), (-.08, .42), (.55, .68),
                                 (1.55, 1.56), (1.22, .96), (.93, .59), (1.40, .74),
                                 (.78, .22), (.27, -.02)], orange, tail, -.06)
    shape("Gold ribbon", [(-.23, -.14), (-.19, .13), (.23, .38), (.71, .65), (1.40, 1.43),
                         (.98, .72), (.66, .42), (1.07, .56), (.57, .14), (.16, -.13)], gold, tail, -.04)
    shape("Cream ribbon", [(-.16, -.12), (-.10, .10), (.29, .28), (.72, .59), (1.14, 1.09),
                          (.76, .54), (.54, .32), (.70, .36), (.33, .03)], cream, tail, -.02)
    animate(tail, [(f, 0, 0, 1 + .12 * math.sin(f * 1.9), 1, .10 * math.cos(f * 1.7))
                   for f in range(1, 9)])
    head = group("Rotating crystal", fall)
    crystal(head, .54)
    animate(head, [(1, 0, 0, .91, .91, -.19), (4, 0, 0, 1.05, 1.05, .22),
                   (8, 0, 0, 1, 1, .49)])
    for index in range(5):
        spark = group(f"Tail spark {index + 1}", tail)
        shape("Glint", [(-.09, 0), (0, .045), (.19, 0), (0, -.045)],
              cream if index % 2 else gold, spark, -.01)
        animate(spark, [(f, .41 + index * .21 + .12 * math.sin(f + index),
                         .62 + index * .18 + .13 * math.cos(f + index), 1, 1, .68)
                        for f in range(1, 9)])
    return fall


def build_impact():
    impact = group("Impact sequence")
    ring = group("Expanding ground shock", impact)
    burst_ring(ring, 1.55, .13, gold, -.04)
    burst_ring(ring, 1.47, .055, cream, -.03)
    animate(ring, [(9, 0, 0, .42, .16, 0), (12, 0, 0, .99, .33, 0),
                   (14, 0, 0, 1.13, .38, 0), (15, 0, 0, 0, 0, 0)])
    flash = group("Crystal impact flash", impact)
    points = [polar(1 if i % 2 == 0 else .27, i * math.tau / 20) for i in range(20)]
    shape("Teal starburst", points, blue, flash, .01)
    shape("Gold centre", [(x * .82, y * .78) for x, y in points], cream, flash, .02)
    shape("White core", [(x * .52, y * .53) for x, y in points], white, flash, .03)
    animate(flash, [(9, 0, .06, 1.11, .78, .18), (10, 0, .08, 1.36, .97, .11),
                    (12, 0, .13, .55, .45, .03), (13, 0, .20, 0, 0, 0)])
    rng = random.Random(7)
    for index in range(14):
        shard = group(f"Crystal debris {index + 1}", impact)
        angle = index * math.tau / 14 + rng.uniform(-.13, .13)
        distance = rng.uniform(.86, 1.58)
        shape("Solid edge", [(-.15, 0), (.035, .09), (.29, 0), (.015, -.077)],
              teal if index % 3 else orange, shard, .03)
        shape("Reflective face", [(-.09, 0), (.035, .064), (.23, 0), (.015, -.025)],
              ice if index % 3 else cream, shard, .04)
        animate(shard, [(f, math.cos(angle) * distance * t, math.sin(angle) * distance * t * .48 + lift,
                         scale, scale, angle + t * .23)
                        for f, t, lift, scale in [(9, .26, .10, 1), (11, .65, .19, 1),
                                                  (14, .97, .09, .65), (16, 1.08, 0, .10)]])
    return impact


parser = argparse.ArgumentParser()
parser.add_argument("--output", type=Path, required=True)
output = parser.parse_args(sys.argv[sys.argv.index("--") + 1:]).output
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
teal, blue, mint, ice, white = map(ink, ["136578", "0799b7", "54dedc", "aaffef", "fffef3"])
orange, gold, cream = map(ink, ["fa972a", "ffcf48", "fff1a0"])
fall, impact = build_fall(), build_impact()
# Drop each sequence behind the other during its frames, past the orthographic crop.
for obj, poses in [(fall, [(1, 0), (8, 0), (9, 10), (16, 10)]),
                   (impact, [(1, -10), (8, -10), (9, 0), (16, 0)])]:
    animate(obj, [(f, x, 0, 1, 1, 0) for f, x in poses])

bpy.ops.object.camera_add(location=(0, 0, 10))
scene.camera = bpy.context.object
scene.camera.data.type = "ORTHO"
scene.camera.data.ortho_scale = 4
scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.render.threads_mode = "FIXED"
scene.render.threads = 6
scene.render.resolution_x = scene.render.resolution_y = 256
scene.render.resolution_percentage = 100
scene.render.image_settings.color_mode = "RGBA"
scene.render.film_transparent = True
scene.render.fps = 24
scene.view_settings.view_transform = "Standard"
scene.frame_start, scene.frame_end = 1, 16
scene.frame_set(3)
bpy.ops.wm.save_as_mainfile(filepath=str(output / "poppin-star.blend"), compress=True)
for name, first in [("fall", 1), ("impact", 9)]:
    for index in range(8):
        scene.frame_set(first + index)
        scene.render.filepath = str(output / f"{name}-{index:02}.png")
        bpy.ops.render.render(write_still=True)
