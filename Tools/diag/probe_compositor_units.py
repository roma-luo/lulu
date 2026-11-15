"""One-off: what units the 5.2 compositor uses (Image Coordinates outputs, Displace, Translate, Blur, noise on a
compositor vector), so the brush-edge pass in scene_layers.py can be written in pixels that scale with --size.

    bash Tools/cli/blender.sh --background --python Tools/diag/probe_compositor_units.py -- <abs out dir>

Renders a 200x100 workbench frame (only to drive the compositor) through several small trees and prints the values
read back from the saved float EXRs.
"""
import os
import sys

import bpy

out_dir = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out_dir, exist_ok=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 200, 100, 100
scene.render.image_settings.file_format = "OPEN_EXR"
scene.render.image_settings.color_depth = "32"
scene.view_settings.view_transform = "Standard"
if scene.camera is None:
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(cam)
    scene.camera = cam

# a test picture: a vertical edge at x = 100 (left black, right white), a horizontal one at y = 50 in green
img = bpy.data.images.new("test", 200, 100, float_buffer=True)
px = []
for y in range(100):
    for x in range(200):
        px += [1.0 if x >= 100 else 0.0, 1.0 if y >= 50 else 0.0, 0.0, 1.0]
img.pixels = px


def run(tag, build):
    g = bpy.data.node_groups.new(tag, "CompositorNodeTree")
    g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    im = g.nodes.new("CompositorNodeImage")
    im.image = img
    o = g.nodes.new("NodeGroupOutput")
    sock = build(g, im.outputs["Image"])
    g.links.new(sock, o.inputs[0])
    scene.compositing_node_group = g
    scene.render.filepath = os.path.join(out_dir, tag + ".exr")
    bpy.ops.render.render(write_still=True)
    r = bpy.data.images.load(scene.render.filepath)
    w, h = r.size
    p = list(r.pixels)

    def at(x, y):
        i = (y * w + x) * 4
        return tuple(round(v, 3) for v in p[i:i + 3])
    print(f"[probe] {tag} ({w}x{h}): (0,0)={at(0, 0)} (199,0)={at(199, 0)} (0,99)={at(0, 99)} (199,99)={at(199, 99)} "
          f"(100,50)={at(100, 50)} row50 x95..110 R={[at(x, 50)[0] for x in range(94, 112)]} col100 y44..58 G={[at(100, y)[1] for y in range(44, 58)]}")


def coords(kind):
    def b(g, image):
        ic = g.nodes.new("CompositorNodeImageCoordinates")
        g.links.new(image, ic.inputs[0])
        if kind == "Pixel":
            sep = g.nodes.new("ShaderNodeSeparateXYZ")
            g.links.new(ic.outputs[kind], sep.inputs[0])
            cc = g.nodes.new("CompositorNodeCombineColor")
            for i in range(3):
                g.links.new(sep.outputs[i], cc.inputs[i])
            return cc.outputs[0]
        sep = g.nodes.new("ShaderNodeSeparateXYZ")
        g.links.new(ic.outputs[kind], sep.inputs[0])
        cc = g.nodes.new("CompositorNodeCombineColor")
        for i in range(3):
            g.links.new(sep.outputs[i], cc.inputs[i])
        return cc.outputs[0]
    return b


def displace(vx, vy):
    def b(g, image):
        d = g.nodes.new("CompositorNodeDisplace")
        d.inputs["Displacement"].default_value = (vx, vy)
        g.links.new(image, d.inputs["Image"])
        return d.outputs[0]
    return b


def translate(vx, vy):
    def b(g, image):
        d = g.nodes.new("CompositorNodeTranslate")
        d.inputs["X"].default_value = vx
        d.inputs["Y"].default_value = vy
        g.links.new(image, d.inputs["Image"])
        return d.outputs[0]
    return b


def blur(s):
    def b(g, image):
        d = g.nodes.new("CompositorNodeBlur")
        d.inputs["Size"].default_value = (s, s)
        g.links.new(image, d.inputs["Image"])
        return d.outputs[0]
    return b


def noise_on_pixel(g, image):
    ic = g.nodes.new("CompositorNodeImageCoordinates")
    g.links.new(image, ic.inputs[0])
    n = g.nodes.new("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value = 0.05
    g.links.new(ic.outputs["Pixel"], n.inputs["Vector"])
    return n.outputs["Color"]


def mapuv_shift(g, image):
    ic = g.nodes.new("CompositorNodeImageCoordinates")
    g.links.new(image, ic.inputs[0])
    vm = g.nodes.new("ShaderNodeVectorMath")
    vm.operation = "ADD"
    vm.inputs[1].default_value = (0.05, 0.0, 0.0)
    g.links.new(ic.outputs["Normalized"], vm.inputs[0])
    m = g.nodes.new("CompositorNodeMapUV")
    g.links.new(image, m.inputs["Image"])
    g.links.new(vm.outputs[0], m.inputs["UV"])
    return m.outputs[0]


run("coords_uniform", coords("Uniform"))
run("coords_normalized", coords("Normalized"))
run("coords_pixel", coords("Pixel"))
run("displace_10_0", displace(10.0, 0.0))
run("displace_0_5", displace(0.0, 5.0))
run("translate_10_5", translate(10.0, 5.0))
run("blur_4", blur(4.0))
run("noise_pixel", noise_on_pixel)
run("mapuv_norm_plus005", mapuv_shift)
