"""Build the Songfeng mesh sets from the accepted Forest FBX in Blender background mode.

Usage: Blender -b -t 4 --python build_vegetation.py -- Forest.fbx <model-source> <unity output> <audit.json>
World unit is 1 m. FBX vertex COLOR.rgb is the pigment and COLOR.a is bending weight.
UV0.x is 1 for undergrowth, where nearby footsteps may add a small bend.
"""
import bpy
import colorsys
import json
import math
from pathlib import Path
from random import Random
import sys
from mathutils import Vector

UP = Vector((0, 0, 1))
ORIGIN = Vector((0, 0, 0))


def average(points):
    return sum(points, ORIGIN.copy()) / len(points)


def mean_xy(points):
    return average(points).xy.to_3d()


def rgb(hex_value):
    return tuple(int(hex_value[i:i + 2], 16) / 255 for i in (0, 2, 4))


def tint(color, brightness):
    return tuple(min(1, value * brightness) for value in color)


def blend(left, right, amount):
    return tuple(a + (b - a) * amount for a, b in zip(left, right))


GRASS = [rgb(swatch) for swatch in ('727044', '746d46', '5f6740', '536044', '7a754d')]
REED = [rgb(swatch) for swatch in ('7e7839', 'a28c52', '67612f', '90814b')]
BARK = rgb('4c362a')
BRANCH = rgb('6a4d34')


class Geometry:
    def __init__(self, low_growth):
        self.vertices, self.faces, self.colors = [], [], []
        self.low_growth = low_growth

    def vertex(self, point, color, weight):
        self.vertices.append(point.copy())
        self.colors.append((*color, weight))
        return len(self.vertices) - 1

    def quad(self, a, b, c, d):
        self.faces.extend(((a, b, c), (a, c, d)))

    def bridge(self, lower, upper):
        for i, a in enumerate(lower):
            j = (i + 1) % len(lower)
            self.quad(a, lower[j], upper[j], upper[i])

    def stem(self, rings, sides, color):
        axis = (rings[-1][0] - rings[0][0]).normalized()
        guide = abs(axis.dot(UP)) > .9 and Vector((1, 0, 0)) or UP
        right = axis.cross(guide).normalized()
        around = axis.cross(right)
        previous = None
        for center, radius, weight in rings:
            loop = []
            for i in range(sides):
                phase = (i + .19) * math.tau / sides
                rim = (right * math.cos(phase) + around * math.sin(phase)) * radius
                tone = tint(color, .81 + .25 * (i % 3) / 2)
                loop.append(self.vertex(center + rim, tone, weight))
            if previous:
                self.bridge(previous, loop)
            previous = loop
        self.faces.extend((previous[0], previous[i], previous[i + 1]) for i in range(1, sides - 1))

    def leaf(self, root, tip, right, width, color, tier, fold=False, weights=(0, 1), widths=(1., .78, .41)):
        # The same two roots and the same outer tip survive all tiers.
        stops = (0, .39, .73) if tier == 0 else (0, .48) if tier == 1 else (0,)
        travel = tip - root
        previous = None
        for index, time in enumerate(stops):
            mid = root + travel * time
            mid.z += travel.z * .33 * time * (1 - time)
            half = right * width * widths[index] * (1.22 if tier == 2 else 1)
            weight = weights[0] + (weights[1] - weights[0]) * time ** 1.45
            tone = tint(color, .61 + time * .39)
            ring = [self.vertex(mid - half, tone, weight)]
            if fold:
                rib = right.cross(UP).normalized() * width * .22 * time
                ring.append(self.vertex(mid + rib, tint(tone, 1.16), weight))
            ring.append(self.vertex(mid + half, tint(tone, .88), weight))
            if previous:
                for column in range(len(ring) - 1):
                    self.quad(previous[column], previous[column + 1], ring[column + 1], ring[column])
            previous = ring
        outer = self.vertex(tip, tint(color, 1.13), weights[1])
        self.faces.extend((previous[i], previous[i + 1], outer) for i in range(len(previous) - 1))

    def patch_mesh(self, label, parent, pivot):
        mesh = bpy.data.meshes.new(label)
        mesh.from_pydata([v - pivot for v in self.vertices], [], self.faces)
        mesh.update()
        paint = mesh.color_attributes.new(name='PigmentAndBend', type='FLOAT_COLOR', domain='POINT')
        paint.data.foreach_set('color', [channel for value in self.colors for channel in value])
        mesh.color_attributes.active_color_index = 0
        uvs = mesh.uv_layers.new(name='Undergrowth')
        uvs.data.foreach_set('uv', [component for _ in mesh.loops for component in (self.low_growth, 0)])
        obj = bpy.data.objects.new(label, mesh)
        bpy.context.collection.objects.link(obj)
        obj.parent = parent
        return obj


def build_lods(species, cells, create, audit, low_growth):
    for index, (cell, items) in enumerate(sorted(cells.items())):
        group = bpy.data.objects.new(f'{species}_{index:02}', None)
        bpy.context.collection.objects.link(group)
        pivot = average([item[0] for item in items])
        pivot.z = 0
        group.location = pivot
        row = {'patch': group.name, 'cell': cell, 'plants': len(items), 'triangles': [], 'vertices': []}
        for tier in range(3):
            geo = Geometry(low_growth)
            for item in items:
                create(geo, item, tier)
            geo.patch_mesh(f'{group.name}_Tier{tier}', group, pivot)
            row['triangles'].append(len(geo.faces))
            row['vertices'].append(len(geo.vertices))
        audit.append(row)


def components(obj):
    mesh = obj.data
    vertices = [obj.matrix_world @ vertex.co for vertex in mesh.vertices]
    neighbors = [[] for _ in vertices]
    for edge in mesh.edges:
        a, b = edge.vertices
        neighbors[a].append(b)
        neighbors[b].append(a)
    material = [0] * len(vertices)
    for face in mesh.polygons:
        for index in face.vertices:
            material[index] = face.material_index
    used = bytearray(len(vertices))
    for first in range(len(vertices)):
        if used[first]:
            continue
        to_visit = [first]
        indices = []
        used[first] = 1
        while to_visit:
            vertex = to_visit.pop()
            indices.append(vertex)
            for next_index in neighbors[vertex]:
                if not used[next_index]:
                    used[next_index] = 1
                    to_visit.append(next_index)
        name = mesh.materials[material[first]].name
        yield [vertices[index] for index in sorted(indices)], rgb(name.removeprefix('GD_')[:6])


def cell_key(root, length, start):
    return (-1 if root.x < 0 else 1, math.floor((root.y - start) / length))


def split_trees(obj):
    cells = {}
    current = None
    for vertices, color in components(obj):
        if len(vertices) == 16:
            base = average(vertices[:8])
            top = average(vertices[8:])
            if base.z > top.z:
                base, top = top, base
            radius = (max(v.x for v in vertices) - min(v.x for v in vertices)) * .37
            current = (base, top, radius, [])
            cells.setdefault(cell_key(base, 13, -10), []).append(current)
        elif len(vertices) == 10:
            branch_start = average(vertices[:5])
            branch_tip = average(vertices[5:])
            stem = current[0].lerp(current[1], (branch_start.z - current[0].z) / (current[1].z - current[0].z))
            if (branch_start - stem).length > (branch_tip - stem).length:
                branch_start, branch_tip = branch_tip, branch_start
        elif len(vertices) == 24:
            current[3].append((branch_start, branch_tip, vertices, color))
        else:
            raise ValueError(f'Unexpected Pine component with {len(vertices)} vertices')
    return cells


def crown_pad(geo, center, direction, span, width, height, color, weight, shape, layered):
    across = UP.cross(direction).normalized()
    bottom = geo.vertex(center - UP * height * .34, tint(color, .71), weight * .72)
    top_direction = center - direction * span * .27 + across * width * .09
    top = geo.vertex(top_direction + UP * height * .64, tint(color, 1.12), weight * .9)
    rim, shoulder = [], []
    for i in range(shape):
        angle = math.tau * i / shape
        forward = math.cos(angle)
        side = math.sin(angle)
        scallop = 1 + .13 * math.sin(angle * 3 + .28)
        spoke = direction * (forward * span * scallop) + across * (side * width * scallop)
        rim_height = height * (.14 * math.sin(angle * 2) + .11 * forward)
        edge = center + spoke + UP * rim_height
        tone = tint(color, .91 + .10 * math.cos(angle * 3))
        wind = min(1, weight + .16 + .13 * forward)
        rim.append(geo.vertex(edge, tone, wind))
        if layered:
            upper = top_direction + spoke * .61 + UP * (height * .40 + rim_height * .38)
            shoulder.append(geo.vertex(upper, tint(tone, 1.09), (wind + weight) * .5))
    if layered:
        geo.bridge(rim, shoulder)
    crest_ring = shoulder if layered else rim
    for i, a in enumerate(rim):
        j = (i + 1) % shape
        geo.faces.extend(((crest_ring[i], crest_ring[j], top), (rim[j], a, bottom)))


def pine(geo, tree, tier):
    root, top, radius, branches = tree
    trunk_steps = (0, .26, .57, .8, 1) if tier == 0 else (0, .53, 1) if tier == 1 else (0, 1)
    trunk_rings = [(root.lerp(top, h), max(.02, radius * (1 - .91 * h)), .16 * h * h)
                   for h in trunk_steps]
    geo.stem(trunk_rings, (7, 5, 4)[tier], BARK)
    for index, (start, tip, canopy, original) in enumerate(branches):
        # Far geometry retains the top and the longest/lowest silhouette pads.
        if tier == 2 and index % 3 == 1 and 2 < index < len(branches) - 2:
            continue
        center = average(canopy)
        direction = (center - start).xy.to_3d().normalized()
        lateral = UP.cross(direction).normalized()
        span = max(abs((v - center).dot(direction)) for v in canopy)
        width = max(abs((v - center).dot(lateral)) for v in canopy)
        height = max(v.z for v in canopy) - min(v.z for v in canopy)
        altitude = min(1, max(0, (center.z - root.z) / (top.z - root.z)))
        anchor = .16 * altitude * altitude
        weight = .34 + .44 * altitude
        direction_width = tip - start
        twig_end = center - UP * height * .21
        if tier < 2 or index % 4 == 0:
            start_radius = max(.032, min(.100, direction_width.length * .052))
            bend = start.lerp(twig_end, .52) - UP * .09
            rings = [(start, start_radius, anchor), (twig_end, .022, weight * .72)]
            if tier == 0:
                rings.insert(1, (bend, start_radius * .65, (anchor + weight * .72) * .5))
            geo.stem(rings, (5, 4, 3)[tier], BRANCH)
        hue, saturation, light = colorsys.rgb_to_hsv(*original)
        autumn = hue < .13 and saturation > .54
        base = rgb('975c34') if autumn else rgb('435237')
        color = blend(original, base, .43 if autumn else .36)
        crown_pad(geo, center, direction, span * (1.0 if tier == 0 else 1.02),
                  width, height * .97, color, weight, (7, 6, 4)[tier], tier == 0)
        if tier == 0:
            # The outer frondlets interrupt the smooth pad outline, with a visible fork between them.
            sides = (-1, 1) if index < 5 and index % 2 == 0 else (1 if index % 2 == 0 else -1,)
            for side in sides:
                sprig = (direction * .9 + lateral * side * .45).normalized()
                spur = center + (direction * span * (.59 if side < 0 else .47)
                                 + lateral * width * side * .42) + UP * height * .10
                crown_pad(geo, spur, sprig, span * .40, width * .35, height * .38,
                          tint(color, 1.06), weight + .04, 5, False)


def split_reeds(obj):
    stalks = list(components(obj))
    if len(stalks) % 7 or any(len(leaf) != 3 for leaf, _ in stalks):
        raise ValueError('Expected seven triangular blades per reed tuft')
    cells = {}
    for start in range(0, len(stalks), 7):
        blades = []
        for points, _ in stalks[start:start + 7]:
            low, high, tip = sorted(points, key=lambda pt: pt.z)
            root = (low + high) * .5
            right = (high - low).xy.to_3d().normalized()
            if right.length_squared < .5:
                right = Vector((1, 0, 0))
            blades.append((root, tip, right))
        center = average([blade[0] for blade in blades])
        cells.setdefault(cell_key(center, 13, -10), []).append((center, start // 7, blades))
    return cells


def reed(geo, item, tier):
    center, seed, blades = item
    # Use the tallest silhouettes and a pair of side fan blades in the simpler meshes.
    order = sorted(range(len(blades)), key=lambda i: blades[i][1].z, reverse=True)
    chosen = order[:4] if tier == 0 else order[:3] if tier == 1 else order[:2]
    color = REED[seed % len(REED)]
    for rank, index in enumerate(chosen):
        root, tip, right = blades[index]
        tip = tip.copy()
        tip.z = min(tip.z * 1.04, .43 if abs(center.x) < 5.8 else .58)
        width = (.027 + (index % 3) * .004) * (1.08 if abs(center.x) > 6 else .88)
        geo.leaf(root, tip, right, width, tint(color, .86 + rank * .053),
                 0 if tier == 0 and rank < 3 else 2, fold=tier == 0 and rank == 0,
                 widths=(.72, 1., .55))
    if seed % 9 == 0 and abs(center.x) > 5.65:
        phase = seed * 2.39996
        right = Vector((math.cos(phase), math.sin(phase), 0))
        height = .54 + (seed % 7) * .022
        top = center + UP * height + right * .14
        color = blend(color, rgb('b19256'), .58)
        start = top - UP * .115
        geo.leaf(center, start, right, .010, color, tier, weights=(0, .79))
        geo.leaf(start, top, right, .032 if tier != 2 else .041, color, 1 if tier == 0 else 2,
                 weights=(.79, 1))
        if tier == 0:
            geo.leaf(start, top, UP.cross(right), .026, tint(color, .91), 2, weights=(.79, 1))


def grass_cells():
    rng = Random(8513)
    cells = {}
    for side in (-1, 1):
        for group in range(8):
            z = group * 11 + 3
            for tuft in range(43):
                x = side * rng.uniform(5.03, 10.96)
                depth = z + rng.uniform(-4.4, 4.4)
                if side < 0 and 33 < depth < 46 and x < -5.32:
                    continue
                if rng.random() < .08:
                    continue
                center = Vector((x, depth, .019))
                cells.setdefault((side, group), []).append((center, rng.randrange(65536), tuft))
    return cells


def grass(geo, item, tier):
    center, seed, tuft = item
    rng = Random(seed)
    angle = rng.uniform(0, math.tau)
    height = rng.uniform(.16, .36)
    tone = GRASS[tuft % len(GRASS)]
    count = (5, 4, 3)[tier]
    for blade in range(count):
        bearing = angle + blade * 2.39996 + rng.uniform(-.22, .22)
        direction = Vector((math.cos(bearing), math.sin(bearing), 0))
        right = UP.cross(direction)
        base = center + direction * rng.uniform(.005, .044)
        tall = height * (1 if blade == 0 else rng.uniform(.55, .95))
        tip = base + direction * rng.uniform(.07, .18) + UP * tall
        width = rng.uniform(.019, .037)
        geo.leaf(base, tip, right, width, tint(tone, rng.uniform(.88, 1.15)),
                 tier if blade < 3 else min(2, tier + 1), fold=tier == 0 and blade == 0)


def export(name, meshes, output_dir):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in meshes:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(output_dir / (name + '.fbx')), use_selection=True,
                             object_types={'EMPTY', 'MESH'}, bake_anim=False, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_UNITS', colors_type='LINEAR',
                             prioritize_active_color=True, use_mesh_modifiers=True, add_leaf_bones=False)


def configure_source_view():
    """Open the Blender source in near detail with its authored vertex pigment visible."""
    for obj in bpy.context.scene.objects:
        obj.hide_set(obj.name.endswith(('_Tier1', '_Tier2')))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            view = area.spaces.active
            view.shading.type = 'SOLID'
            view.shading.color_type = 'VERTEX'
            view.region_3d.view_distance = 42
            view.region_3d.view_location = Vector((2, 43, 2.8))
            view.region_3d.view_rotation = Vector((.24, .92, -.33)).to_track_quat('-Z', 'Y')


def main():
    source_file, source_dir, output_dir, audit_file = map(Path, sys.argv[sys.argv.index('--') + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source_file))
    trees = split_trees(bpy.data.objects['Pine'])
    reeds = split_reeds(bpy.data.objects['Reeds'])
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    audit = []
    build_lods('Pine', trees, pine, audit, 0)
    build_lods('Reeds', reeds, reed, audit, 1)
    forest = list(bpy.context.scene.objects)
    build_lods('Grass', grass_cells(), grass, audit, 1)
    grass_objects = [obj for obj in bpy.context.scene.objects if obj.name.startswith('Grass_')]
    source_dir.mkdir(parents=True, exist_ok=True)
    output_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0
    configure_source_view()
    bpy.ops.wm.save_as_mainfile(filepath=str(source_dir / 'SongfengVegetation.blend'), compress=True)
    for obj in bpy.context.scene.objects:
        obj.hide_set(False)
    export('ForestLods', forest, output_dir)
    export('GrassLods', grass_objects, output_dir)
    with audit_file.open('w') as dest:
        json.dump(audit, dest, indent=2)
    for species in ('Pine', 'Reeds', 'Grass'):
        rows = [row for row in audit if row['patch'].startswith(species)]
        print(species, 'patches', len(rows), 'plants', sum(row['plants'] for row in rows),
              'triangles', [sum(row['triangles'][tier] for row in rows) for tier in range(3)])


if __name__ == '__main__':
    main()
