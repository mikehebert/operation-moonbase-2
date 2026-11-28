"""
Standalone Blender 5.3 generator for OperationMoonbase2Unity:
1. Creates weathered taupe-gray lunar EVA suit textures (T_EVA_SuitWeathered_D/N/MS.png),
   mission patch texture (T_EVA_Patch_D.png), and SFX_BootStep.wav.
2. Sculpts a continuous, high-detail 21-bone skinned humanoid EVA spacesuit
   (SM_EVA_AstronautSkinned.fbx) matching Mockups/Main Character Level 1.jpg.
3. Renders a 3-view (Front / Back / Right Side) verification preview including attached
   helmet, chest rig, downward jetpack, wrist pad, and plasma blaster.
"""

import math
import os
import wave
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
import numpy as np

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
UNITY_ROOT = os.path.dirname(TOOLS_DIR)
TEX_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Textures")
MESH_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Meshes")
AUDIO_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Audio")
PREVIEW_OUT = r"C:\Users\mikeh\.gemini\antigravity\brain\9fd7ec46-7574-401e-96b3-775bedd641c3\astronaut_skinned_preview.png"


# ---------------------------------------------------------------------------
# 1. Mockup-Accurate Weathered Suit Textures, Mission Patch & Bootstep WAV
# ---------------------------------------------------------------------------
def save_rgba_png(name, arr_h_w_4, path, non_color=False):
    h, w, _ = arr_h_w_4.shape
    img = bpy.data.images.new(name, width=w, height=h, alpha=True)
    if non_color:
        img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "STRAIGHT"
    img.pixels.foreach_set(np.ascontiguousarray(arr_h_w_4, dtype=np.float32).ravel())
    scene = bpy.context.scene
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    img.save_render(path, scene=scene)
    bpy.data.images.remove(img)


def generate_suit_textures_and_audio():
    os.makedirs(TEX_DIR, exist_ok=True)
    os.makedirs(AUDIO_DIR, exist_ok=True)

    # A. Weathered taupe-gray EVA suit albedo + Sobel normal + Unity MS map
    base_path = os.path.join(TEX_DIR, "T_AstronautSuit_D.png")
    src = bpy.data.images.load(base_path, check_existing=False)
    w, h = src.size[0], src.size[1]
    pix = np.empty(w * h * 4, dtype=np.float32)
    src.pixels.foreach_get(pix)
    arr = pix.reshape((h, w, 4))
    bpy.data.images.remove(src)

    yy, xx = np.mgrid[0:h, 0:w]
    weave = 0.018 * np.sin(xx * 0.9) * np.sin(yy * 0.9)
    fold_bands = 0.035 * np.sin(yy * 0.048 + 1.4 * np.sin(xx * 0.018))
    lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    # Warm dusty lunar-regolith off-white/taupe woven fabric matching mockup
    weathered = np.empty((h, w, 4), dtype=np.float32)
    base_tone = np.clip(0.56 + (lum - 0.5) * 0.45 + weave + fold_bands, 0.22, 0.88)
    weathered[:, :, 0] = np.clip(base_tone * 1.04, 0.0, 1.0)
    weathered[:, :, 1] = np.clip(base_tone * 1.00, 0.0, 1.0)
    weathered[:, :, 2] = np.clip(base_tone * 0.93, 0.0, 1.0)
    weathered[:, :, 3] = 1.0

    save_rgba_png(
        "T_EVA_SuitWeathered_D",
        weathered,
        os.path.join(TEX_DIR, "T_EVA_SuitWeathered_D.png"),
        non_color=False,
    )

    # Normal & Metallic-Smoothness
    w_lum = 0.299 * weathered[:, :, 0] + 0.587 * weathered[:, :, 1] + 0.114 * weathered[:, :, 2]
    p = np.pad(w_lum, ((1, 1), (1, 1)), mode="wrap")
    gx = (p[0:h, 2:w+2] + 2.0 * p[1:h+1, 2:w+2] + p[2:h+2, 2:w+2]) - (p[0:h, 0:w] + 2.0 * p[1:h+1, 0:w] + p[2:h+2, 0:w])
    gy = (p[2:h+2, 0:w] + 2.0 * p[2:h+2, 1:w+1] + p[2:h+2, 2:w+2]) - (p[0:h, 0:w] + 2.0 * p[0:h, 1:w+1] + p[0:h, 2:w+2])
    nx, ny, nz = -gx * 3.8, -gy * 3.8, np.ones_like(gx)
    inv_l = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)
    norm = np.empty((h, w, 4), dtype=np.float32)
    norm[:, :, 0] = nx * inv_l * 0.5 + 0.5
    norm[:, :, 1] = ny * inv_l * 0.5 + 0.5
    norm[:, :, 2] = nz * inv_l * 0.5 + 0.5
    norm[:, :, 3] = 1.0
    save_rgba_png("T_EVA_SuitWeathered_N", norm, os.path.join(TEX_DIR, "T_EVA_SuitWeathered_N.png"), non_color=True)

    edge = np.clip(np.sqrt(gx * gx + gy * gy) * 1.6, 0.0, 1.0)
    rough = np.clip(0.76 + (1.0 - w_lum) * 0.14 + edge * 0.08, 0.72, 0.96)
    ms = np.zeros((h, w, 4), dtype=np.float32)
    ms[:, :, 0] = 0.0  # fabric metallic = 0
    ms[:, :, 3] = np.clip(1.0 - rough, 0.04, 0.25)
    save_rgba_png("T_EVA_SuitWeathered_MS", ms, os.path.join(TEX_DIR, "T_EVA_SuitWeathered_MS.png"), non_color=True)

    # B. Procedural "LMC-179" + Tycho-7 circular emblem mission patch texture (512x512)
    pw, ph = 512, 512
    patch = np.zeros((ph, pw, 4), dtype=np.float32)
    patch[:, :, 0] = 0.14
    patch[:, :, 1] = 0.15
    patch[:, :, 2] = 0.17
    patch[:, :, 3] = 1.0

    # Top rectangle UV half (y in [270..480]): burnt-orange border + white stencil stripes/text bars
    py, px = np.mgrid[0:ph, 0:pw]
    top_border = (py >= 285) & (py <= 475) & (px >= 48) & (px <= 464) & ((py <= 300) | (py >= 460) | (px <= 63) | (px >= 449))
    patch[top_border] = [0.76, 0.30, 0.10, 1.0]

    # Simple 5x7 bitmap font for "LMC-179" in upper patch
    font = {
        "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        "C": ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
        "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
        "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        "9": ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
    }
    label = "LMC-179"
    ox = 92
    oy = 425
    cell = 8
    for ch in label:
        bmp = font[ch]
        for r_idx, row in enumerate(bmp):
            for c_idx, val in enumerate(row):
                if val == "1":
                    y0 = oy - r_idx * cell - cell
                    y1 = y0 + cell
                    x0 = ox + c_idx * cell
                    x1 = x0 + cell
                    patch[y0:y1, x0:x1] = [0.88, 0.87, 0.84, 1.0]
        ox += 48

    # Lower circle emblem UV half (center 256, 136, radius 106)
    dist = np.sqrt((px - 256.0) ** 2 + (py - 136.0) ** 2)
    patch[(dist >= 92) & (dist <= 106)] = [0.76, 0.30, 0.10, 1.0]
    patch[(dist >= 78) & (dist < 92)] = [0.82, 0.82, 0.80, 1.0]
    patch[dist < 78] = [0.09, 0.11, 0.15, 1.0]
    # Stylized moon crescent + trajectory arc inside emblem
    moon_d = np.sqrt((px - 235.0) ** 2 + (py - 122.0) ** 2)
    patch[moon_d < 34] = [0.78, 0.78, 0.76, 1.0]
    arc = (dist < 76) & (np.abs((py - 105) - 0.55 * (px - 210)) < 4.5)
    patch[arc] = [0.90, 0.42, 0.16, 1.0]
    save_rgba_png("T_EVA_Patch_D", patch, os.path.join(TEX_DIR, "T_EVA_Patch_D.png"), non_color=False)

    # Derive T_EVA_Patch_N & T_EVA_Patch_MS
    p_lum = 0.299 * patch[:, :, 0] + 0.587 * patch[:, :, 1] + 0.114 * patch[:, :, 2]
    pp = np.pad(p_lum, ((1, 1), (1, 1)), mode="wrap")
    pgx = (pp[0:ph, 2:pw+2] + 2.0 * pp[1:ph+1, 2:pw+2] + pp[2:ph+2, 2:pw+2]) - (pp[0:ph, 0:pw] + 2.0 * pp[1:ph+1, 0:pw] + pp[2:ph+2, 0:pw])
    pgy = (pp[2:ph+2, 0:pw] + 2.0 * pp[2:ph+2, 1:pw+1] + pp[2:ph+2, 2:pw+2]) - (pp[0:ph, 0:pw] + 2.0 * pp[0:ph, 1:pw+1] + pp[0:ph, 2:pw+2])
    pnx, pny, pnz = -pgx * 2.5, -pgy * 2.5, np.ones_like(pgx)
    pinv = 1.0 / np.sqrt(pnx * pnx + pny * pny + pnz * pnz)
    pnorm = np.empty((ph, pw, 4), dtype=np.float32)
    pnorm[:, :, 0] = pnx * pinv * 0.5 + 0.5
    pnorm[:, :, 1] = pny * pinv * 0.5 + 0.5
    pnorm[:, :, 2] = pnz * pinv * 0.5 + 0.5
    pnorm[:, :, 3] = 1.0
    save_rgba_png("T_EVA_Patch_N", pnorm, os.path.join(TEX_DIR, "T_EVA_Patch_N.png"), non_color=True)

    pms = np.zeros((ph, pw, 4), dtype=np.float32)
    pms[:, :, 0] = 0.02
    pms[:, :, 3] = 0.28
    save_rgba_png("T_EVA_Patch_MS", pms, os.path.join(TEX_DIR, "T_EVA_Patch_MS.png"), non_color=True)

    # C. Synthesize SFX_BootStep.wav (0.22s low thump + lunar regolith crunch)
    sr = 44100
    dur = 0.22
    t = np.linspace(0.0, dur, int(sr * dur), endpoint=False)
    rng = np.random.default_rng(77)
    thump = np.sin(2.0 * np.pi * (68.0 - 36.0 * (t / dur)) * t) * np.exp(-t * 28.0) * 0.72
    noise = rng.normal(0.0, 1.0, len(t))
    # Simple 1-pole lowpass for dusty grit
    lp = np.zeros_like(noise)
    alpha = 0.18
    for i in range(1, len(noise)):
        lp[i] = lp[i - 1] + alpha * (noise[i] - lp[i - 1])
    grit = lp * np.exp(-np.abs(t - 0.055) * 32.0) * 0.42
    sig = np.clip((thump + grit) * 0.85, -0.98, 0.98)
    pcm = (sig * 32767.0).astype(np.int16)
    wav_path = os.path.join(AUDIO_DIR, "SFX_BootStep.wav")
    with wave.open(wav_path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())
    print(f"[Assets] Saved suit textures, T_EVA_Patch_D.png, and {wav_path}")


# ---------------------------------------------------------------------------
# 2. Continuous Sculpted Helpers + UV/Armature Skinning
# ---------------------------------------------------------------------------
def assign_box_uv_faces(bm, faces, scale=0.65):
    uv_layer = bm.loops.layers.uv.verify()
    for f in faces:
        if not f.is_valid:
            continue
        f.normal_update()
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x / scale, co.y / scale)
            elif ax >= ay and ax >= az:
                loop[uv_layer].uv = (co.y / scale, co.z / scale)
            else:
                loop[uv_layer].uv = (co.x / scale, co.z / scale)


def add_loft(bm, rings, segs=24, mat_index=0, cap_ends=True, wrinkle_amp=0.0, wrinkle_freq=6.0):
    """
    Create a continuous multi-ring lofted mesh part.
    Each ring is (center_xyz, rx, ry, euler_deg_xyz) in Blender local space.
    """
    ring_verts = []
    for r_idx, (center, rx, ry, rot_deg) in enumerate(rings):
        rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix()
        c_vec = Vector(center)
        verts = []
        w_off = wrinkle_amp * math.sin(r_idx * wrinkle_freq)
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            p_var = 1.0 + w_off * (0.65 + 0.35 * math.cos(ang * 3.0 + r_idx))
            lp = Vector((math.cos(ang) * rx * p_var, math.sin(ang) * ry * p_var, 0.0))
            wp = c_vec + (rot_m @ lp)
            verts.append(bm.verts.new(wp))
        ring_verts.append(verts)

    uv_layer = bm.loops.layers.uv.verify()
    n_rings = len(ring_verts)
    for r in range(n_rings - 1):
        v0s = ring_verts[r]
        v1s = ring_verts[r + 1]
        v_coord0 = r / max(1, n_rings - 1)
        v_coord1 = (r + 1) / max(1, n_rings - 1)
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((v0s[s], v0s[sn], v1s[sn], v1s[s]))
            f.material_index = mat_index
            u0 = s / segs
            u1 = (s + 1) / segs
            uvs = [(u0, v_coord0), (u1, v_coord0), (u1, v_coord1), (u0, v_coord1)]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_layer].uv = uv

    if cap_ends and n_rings >= 2:
        f_bot = bm.faces.new(list(reversed(ring_verts[0])))
        f_bot.material_index = mat_index
        f_top = bm.faces.new(ring_verts[-1])
        f_top.material_index = mat_index
        assign_box_uv_faces(bm, [f_bot, f_top])


def add_box(bm, center, size, rot_deg=(0, 0, 0), bevel=0.0, mat_index=0):
    ret = bmesh.ops.create_cube(bm, size=1.0)
    verts = ret["verts"]
    scale_m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    trans_m = Matrix.Translation(Vector(center))
    bmesh.ops.transform(bm, matrix=trans_m @ rot_m @ scale_m, verts=verts)

    faces = list({f for v in verts for f in v.link_faces})
    for f in faces:
        f.material_index = mat_index
    if bevel > 0.0:
        edges = list({e for v in verts for e in v.link_edges})
        bev = bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        for f in bev.get("faces", []):
            if f.is_valid:
                f.material_index = mat_index
        faces = [f for f in faces if f.is_valid] + [f for f in bev.get("faces", []) if f.is_valid]
    assign_box_uv_faces(bm, faces)


def add_cyl(bm, center, r1, r2, height, segs=20, rot_deg=(0, 0, 0), mat_index=0):
    ret = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=height)
    verts = ret["verts"]
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    trans_m = Matrix.Translation(Vector(center))
    bmesh.ops.transform(bm, matrix=trans_m @ rot_m, verts=verts)
    faces = list({f for v in verts for f in v.link_faces})
    for f in faces:
        f.material_index = mat_index
    assign_box_uv_faces(bm, faces)


def add_tube(bm, pts, radius, segs=12, mat_index=0):
    rings = []
    for i, p in enumerate(pts):
        p_vec = Vector(p)
        if i == 0:
            tan = (Vector(pts[1]) - p_vec).normalized()
        elif i == len(pts) - 1:
            tan = (p_vec - Vector(pts[-2])).normalized()
        else:
            tan = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        q = tan.to_track_quat("Z", "Y")
        rings.append((p, radius, radius, [math.degrees(a) for a in q.to_euler("XYZ")]))
    add_loft(bm, rings, segs=segs, mat_index=mat_index, cap_ends=True)


def add_curved_patch_plate(bm, center, width, height, cyl_r, facing_sign_x, uv_v_min, uv_v_max, mat_index=4):
    """Curved upper-arm sleeve patch curved slightly around outer X of upper arm."""
    uv_layer = bm.loops.layers.uv.verify()
    nx, nz = 6, 4
    grid = []
    for iz in range(nz + 1):
        row = []
        tz = iz / nz - 0.5
        z = center[2] + tz * height
        for ix in range(nx + 1):
            tx = ix / nx - 0.5
            ang = tx * (width / cyl_r)
            lx = math.cos(ang) * cyl_r
            ly = math.sin(ang) * cyl_r
            # Front/back wraps along Y; outer faces along +/- X
            px = center[0] - facing_sign_x * (cyl_r - lx)
            py = center[1] + ly
            row.append(bm.verts.new((px, py, z)))
        grid.append(row)

    for iz in range(nz):
        for ix in range(nx):
            v00 = grid[iz][ix]
            v10 = grid[iz][ix + 1]
            v11 = grid[iz + 1][ix + 1]
            v01 = grid[iz + 1][ix]
            verts = (v00, v10, v11, v01) if facing_sign_x > 0 else (v00, v01, v11, v10)
            f = bm.faces.new(verts)
            f.material_index = mat_index
            u0, u1 = ix / nx, (ix + 1) / nx
            v0 = uv_v_min + (iz / nz) * (uv_v_max - uv_v_min)
            v1 = uv_v_min + ((iz + 1) / nz) * (uv_v_max - uv_v_min)
            coords = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)] if facing_sign_x > 0 else [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]
            for loop, uv in zip(f.loops, coords):
                loop[uv_layer].uv = uv


def build_armature():
    arm_data = bpy.data.armatures.new("AstronautArmature")
    arm_obj = bpy.data.objects.new("AstronautArmature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones
    bone_defs = [
        # Name, Parent, Head, Tail
        ("Hips", None, (0.0, 0.0, 0.95), (0.0, 0.0, 1.05)),
        ("Spine", "Hips", (0.0, 0.0, 1.05), (0.0, 0.0, 1.22)),
        ("Spine1", "Spine", (0.0, 0.0, 1.22), (0.0, 0.0, 1.38)),
        ("Chest", "Spine1", (0.0, 0.0, 1.38), (0.0, 0.0, 1.53)),
        ("Neck", "Chest", (0.0, -0.01, 1.53), (0.0, -0.01, 1.62)),
        ("Head", "Neck", (0.0, -0.01, 1.62), (0.0, -0.01, 1.82)),
    ]

    for s, sfx in ((1.0, "L"), (-1.0, "R")):
        bone_defs.extend([
            (f"Shoulder_{sfx}", "Chest", (s * 0.09, 0.0, 1.44), (s * 0.225, 0.0, 1.44)),
            (f"UpperArm_{sfx}", f"Shoulder_{sfx}", (s * 0.225, 0.0, 1.44), (s * 0.265, 0.02, 1.17)),
            (f"Forearm_{sfx}", f"UpperArm_{sfx}", (s * 0.265, 0.02, 1.17), (s * 0.285, -0.01, 0.93)),
            (f"Hand_{sfx}", f"Forearm_{sfx}", (s * 0.285, -0.01, 0.93), (s * 0.29, -0.03, 0.80)),
            (f"Thigh_{sfx}", "Hips", (s * 0.11, 0.0, 0.91), (s * 0.115, 0.0, 0.50)),
            (f"Shin_{sfx}", f"Thigh_{sfx}", (s * 0.115, 0.0, 0.50), (s * 0.115, 0.01, 0.12)),
            (f"Foot_{sfx}", f"Shin_{sfx}", (s * 0.115, 0.01, 0.12), (s * 0.115, -0.13, 0.04)),
            (f"Toe_{sfx}", f"Foot_{sfx}", (s * 0.115, -0.13, 0.04), (s * 0.115, -0.22, 0.02)),
        ])

    created = {}
    for name, parent_name, head, tail in bone_defs:
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.use_deform = True
        if parent_name:
            b.parent = created[parent_name]
        created[name] = b

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj, bone_defs


def build_suit_mesh():
    """
    Continuous multi-slot EVA suit sculpted to match Mockups/Main Character Level 1.jpg:
    Slots:
      0 = SuitFabric (weathered taupe-gray)
      1 = OrangeTrim (burnt-rust orange trim bands & stripes)
      2 = DarkBellows (ribbed neck/knee/elbow bellows, belt, hoses, boot soles)
      3 = MetalHardware (disconnect ports, clasps, collar ring, wrist seals, toe caps)
      4 = MissionPatch (LMC-179 + circular Tycho-7 emblem on both arms)
      5 = SuitLED (tiny chest status LEDs)
    """
    bm = bmesh.new()

    # --- A. Continuous Torso + Hips Shell (z = 0.86 .. 1.54) ---
    torso_rings = [
        ((0.0, 0.00, 0.86), 0.165, 0.125, (0, 0, 0)),
        ((0.0, 0.00, 0.93), 0.180, 0.138, (0, 0, 0)),
        ((0.0, 0.00, 1.00), 0.174, 0.135, (0, 0, 0)),
        ((0.0, 0.00, 1.09), 0.184, 0.144, (0, 0, 0)),
        ((0.0, 0.00, 1.18), 0.194, 0.150, (0, 0, 0)),
        ((0.0, 0.00, 1.28), 0.208, 0.156, (0, 0, 0)),
        ((0.0, 0.01, 1.38), 0.222, 0.155, (0, 0, 0)),
        ((0.0, 0.00, 1.46), 0.205, 0.142, (0, 0, 0)),
        ((0.0, -0.01, 1.51), 0.152, 0.135, (0, 0, 0)),
    ]
    add_loft(bm, torso_rings, segs=28, mat_index=0, cap_ends=True, wrinkle_amp=0.022, wrinkle_freq=1.8)

    # Ribbed dark neck seal bellows (3 stacked rings) + metal locking collar
    for nz in (1.505, 1.530, 1.555):
        add_cyl(bm, (0.0, -0.01, nz), 0.146, 0.146, 0.022, segs=28, mat_index=2)
    add_cyl(bm, (0.0, -0.01, 1.572), 0.144, 0.138, 0.024, segs=28, mat_index=3)

    # Waist tactical belt, buckle, orange side hip tabs & dark hip pouches
    add_box(bm, (0.0, 0.005, 0.985), (0.375, 0.285, 0.068), bevel=0.018, mat_index=2)
    add_box(bm, (0.0, -0.145, 0.985), (0.085, 0.036, 0.055), bevel=0.008, mat_index=3)
    for s in (-1.0, 1.0):
        # Burnt-orange shoulder collar saddle stripes
        add_box(bm, (s * 0.145, -0.01, 1.475), (0.075, 0.23, 0.038), rot_deg=(0, s * -12, 0), bevel=0.010, mat_index=1)
        # Burnt-orange front groin / hip gusset accent tabs (clearly visible in Front view)
        add_box(bm, (s * 0.105, -0.118, 0.925), (0.068, 0.055, 0.088), rot_deg=(12, 0, s * -14), bevel=0.012, mat_index=1)
        # Dark hip pouches on belt
        add_box(bm, (s * 0.195, -0.02, 0.985), (0.055, 0.095, 0.092), bevel=0.012, mat_index=2)

    # Front chest air-hose metallic disconnect ports + 2 glowing chest indicator LEDs
    for s in (-1.0, 1.0):
        for px, pz in ((s * 0.078, 1.235), (s * 0.105, 1.155)):
            add_cyl(bm, (px, -0.148, pz), 0.022, 0.022, 0.032, segs=16, rot_deg=(90, 0, 0), mat_index=3)
        add_box(bm, (s * 0.052, -0.148, 1.29), (0.018, 0.014, 0.009), bevel=0.002, mat_index=5)

    # 4 draped braided dark umbilical hoses routing around waist back toward jetpack
    for s in (-1.0, 1.0):
        add_tube(bm, [
            (s * 0.105, -0.155, 1.155),
            (s * 0.185, -0.110, 1.045),
            (s * 0.205, 0.020, 0.955),
            (s * 0.155, 0.160, 0.995),
            (s * 0.115, 0.195, 1.100),
        ], radius=0.013, segs=10, mat_index=2)
        add_tube(bm, [
            (s * 0.078, -0.155, 1.235),
            (s * 0.165, -0.125, 1.105),
            (s * 0.215, 0.000, 1.015),
            (s * 0.165, 0.165, 1.045),
            (s * 0.105, 0.200, 1.150),
        ], radius=0.011, segs=10, mat_index=2)

    # --- B. Continuous Sculpted Arms + Mockup Patches + Gloves ---
    for s in (1.0, -1.0):
        # Upper Arm + Forearm continuous sleeve
        arm_rings = [
            ((s * 0.205, 0.00, 1.44), 0.090, 0.088, (0, s * 10, 0)),
            ((s * 0.235, 0.00, 1.38), 0.088, 0.086, (0, s * 8, 0)),
            ((s * 0.250, 0.01, 1.29), 0.082, 0.080, (0, s * 6, 0)),
            ((s * 0.265, 0.02, 1.18), 0.074, 0.074, (0, s * 4, 0)),  # elbow
            ((s * 0.275, 0.01, 1.07), 0.072, 0.070, (0, s * 4, 0)),
            ((s * 0.285, -0.01, 0.94), 0.060, 0.058, (0, 0, 0)),      # wrist
        ]
        add_loft(bm, arm_rings, segs=22, mat_index=0, cap_ends=True, wrinkle_amp=0.028, wrinkle_freq=2.2)

        # Wide burnt-orange upper-arm bicep band + forearm wrist trim + metallic wrist ring
        add_cyl(bm, (s * 0.244, 0.005, 1.315), 0.091, 0.088, 0.115, segs=22, rot_deg=(0, s * 8, 0), mat_index=1)
        add_cyl(bm, (s * 0.281, -0.002, 0.985), 0.066, 0.068, 0.042, segs=20, mat_index=1)
        add_cyl(bm, (s * 0.285, -0.010, 0.945), 0.064, 0.064, 0.022, segs=20, mat_index=3)

        # Curved LMC-179 + circular emblem mission patch plates seated proud on outer upper arm
        add_curved_patch_plate(bm, (s * 0.339, 0.005, 1.345), 0.084, 0.046, 0.092, s, 0.52, 0.96, mat_index=4)
        add_curved_patch_plate(bm, (s * 0.337, 0.005, 1.275), 0.070, 0.064, 0.090, s, 0.04, 0.50, mat_index=4)

        # Dark ribbed elbow pad
        add_box(bm, (s * 0.272, 0.078, 1.18), (0.088, 0.036, 0.082), bevel=0.012, mat_index=2)

        # Pressurized EVA Glove (palm + thumb + fingers)
        add_box(bm, (s * 0.288, -0.015, 0.885), (0.062, 0.084, 0.095), bevel=0.018, mat_index=0)
        add_box(bm, (s * 0.288, -0.022, 0.818), (0.056, 0.068, 0.056), bevel=0.014, mat_index=2)
        add_box(bm, (s * 0.258, -0.055, 0.870), (0.026, 0.042, 0.055), rot_deg=(18, 0, s * -18), bevel=0.008, mat_index=2)

    # --- C. Continuous Sculpted Legs + 7-Rib Knee Pads + Heavy Treaded Boots ---
    for s in (1.0, -1.0):
        leg_rings = [
            ((s * 0.112, 0.00, 0.94), 0.118, 0.118, (0, 0, 0)),  # hip root
            ((s * 0.115, 0.00, 0.80), 0.114, 0.114, (0, 0, 0)),
            ((s * 0.116, 0.00, 0.65), 0.105, 0.105, (0, 0, 0)),
            ((s * 0.116, 0.00, 0.51), 0.098, 0.102, (0, 0, 0)),  # knee
            ((s * 0.116, 0.01, 0.36), 0.096, 0.098, (0, 0, 0)),
            ((s * 0.116, 0.01, 0.21), 0.088, 0.090, (0, 0, 0)),
            ((s * 0.116, 0.01, 0.12), 0.082, 0.085, (0, 0, 0)),  # ankle
        ]
        add_loft(bm, leg_rings, segs=24, mat_index=0, cap_ends=True, wrinkle_amp=0.032, wrinkle_freq=2.1)

        # Outer thigh & calf vertical burnt-orange accent stripes + ankle trim ring
        add_box(bm, (s * 0.212, 0.00, 0.72), (0.022, 0.062, 0.28), bevel=0.006, mat_index=1)
        add_box(bm, (s * 0.198, 0.01, 0.34), (0.020, 0.054, 0.24), bevel=0.006, mat_index=1)
        add_cyl(bm, (s * 0.116, 0.01, 0.145), 0.089, 0.089, 0.032, segs=22, mat_index=1)

        # Dark thigh cargo flap (front-outer)
        add_box(bm, (s * 0.132, -0.098, 0.72), (0.092, 0.030, 0.082), bevel=0.008, mat_index=2)

        # Sculpted 7-rib accordion knee pad (signature front detail from mockup!)
        add_box(bm, (s * 0.116, -0.095, 0.51), (0.124, 0.042, 0.165), bevel=0.016, mat_index=2)
        for kz in (-0.060, -0.036, -0.012, 0.012, 0.036, 0.060):
            add_box(bm, (s * 0.116, -0.112, 0.51 + kz), (0.114, 0.020, 0.016), bevel=0.004, mat_index=0)

        # Heavy ribbed EVA Lunar Boots resting squarely on Z = 0.0m!
        add_box(bm, (s * 0.116, -0.045, 0.068), (0.146, 0.275, 0.104), bevel=0.032, mat_index=0)  # boot upper
        add_box(bm, (s * 0.116, -0.048, 0.016), (0.158, 0.295, 0.032), bevel=0.008, mat_index=2)  # heavy lugged sole (bottom Z = 0.0!)
        add_box(bm, (s * 0.116, -0.172, 0.056), (0.132, 0.046, 0.072), bevel=0.016, mat_index=3)  # reinforced toe cap
        for bz in (0.095, 0.116):
            add_box(bm, (s * 0.116, -0.088, bz), (0.095, 0.045, 0.016), bevel=0.004, mat_index=2)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_l = bm.loops.layers.uv.verify()
    need_uv = []
    for f in bm.faces:
        pts = [loop[uv_l].uv for loop in f.loops]
        xs = [p.x for p in pts]
        ys = [p.y for p in pts]
        if (max(xs) - min(xs) < 1e-5) and (max(ys) - min(ys) < 1e-5):
            need_uv.append(f)
    if need_uv:
        assign_box_uv_faces(bm, need_uv)

    zero_uv = 0
    for f in bm.faces:
        pts = [loop[uv_l].uv for loop in f.loops]
        xs = [p.x for p in pts]
        ys = [p.y for p in pts]
        if (max(xs) - min(xs) < 1e-5) and (max(ys) - min(ys) < 1e-5):
            zero_uv += 1
    assert zero_uv == 0, f"EVA_SuitMesh has {zero_uv} collapsed UV faces!"
    # Sort faces by material_index so Unity ModelImporter (materialImportMode=None) preserves slot order 0..5
    bm.faces.sort(key=lambda f: f.material_index)
    bm.faces.index_update()
    mesh = bpy.data.meshes.new("EVA_SuitMesh")
    bm.to_mesh(mesh)
    bm.free()

    for p in mesh.polygons:
        p.use_smooth = True

    mat_names = ["SuitFabric", "OrangeTrim", "DarkBellows", "MetalHardware", "MissionPatch", "SuitLED"]
    for mn in mat_names:
        m = bpy.data.materials.get(mn) or bpy.data.materials.new(mn)
        mesh.materials.append(m)

    obj = bpy.data.objects.new("EVA_AstronautMesh", mesh)
    bpy.context.collection.objects.link(obj)
    return obj


# ---------------------------------------------------------------------------
# 3. Smooth Analytical Skin Weight Assignment Across 21 Bones
# ---------------------------------------------------------------------------
def dist_point_to_segment(p, a, b):
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-8:
        return (p - a).length, 0.0
    t = max(0.0, min(1.0, (p - a).dot(ab) / len_sq))
    proj = a + ab * t
    return (p - proj).length, t


def assign_smooth_skin_weights(mesh_obj, arm_obj, bone_defs):
    vg_map = {}
    for name, _, _, _ in bone_defs:
        vg_map[name] = mesh_obj.vertex_groups.new(name=name)

    segs = {name: (Vector(head), Vector(tail)) for name, _, head, tail in bone_defs}

    # Precompute spine boundaries
    def smoothstep(edge0, edge1, x):
        t = max(0.0, min(1.0, (x - edge0) / max(1e-5, edge1 - edge0)))
        return t * t * (3.0 - 2.0 * t)

    unweighted = 0
    for v in mesh_obj.data.vertices:
        p = v.co
        weights = {}

        # Region-aware capsule distance weighting prevents arm <-> torso or leg <-> leg bleed
        if p.z >= 1.50 and abs(p.x) < 0.165:
            # Neck / upper collar -> smooth blend Chest -> Neck -> Head
            t_nh = smoothstep(1.50, 1.59, p.z)
            weights["Chest"] = 1.0 - t_nh
            weights["Neck"] = t_nh * (1.0 - smoothstep(1.56, 1.63, p.z))
            weights["Head"] = smoothstep(1.56, 1.63, p.z)

        elif abs(p.x) > 0.185 and p.z > 0.74 and abs(p.y) < 0.135:
            # Arm chain (_L if p.x > 0, _R if p.x < 0)
            sfx = "L" if p.x > 0.0 else "R"
            arm_bones = [f"Shoulder_{sfx}", f"UpperArm_{sfx}", f"Forearm_{sfx}", f"Hand_{sfx}"]
            # Shoulder transition into Chest near x = ±0.185..0.225
            for bname in arm_bones:
                a, b = segs[bname]
                d, _ = dist_point_to_segment(p, a, b)
                weights[bname] = math.exp(-d * d * 180.0)
            if abs(p.x) < 0.235 and p.z > 1.32:
                blend_chest = 1.0 - smoothstep(0.185, 0.235, abs(p.x))
                weights["Chest"] = weights.get("Chest", 0.0) + blend_chest * 1.4

        elif p.z < 0.96 and (abs(p.x) > 0.015 or p.z < 0.86) and p.z > -0.05 and abs(p.y) < 0.24:
            # Leg chain (_L if p.x > 0, _R if p.x < 0) — note hip transition at z = 0.87..0.96
            sfx = "L" if p.x >= 0.0 else "R"
            if p.z < 0.135 and p.y < -0.105:
                # Boot toe / forefoot
                t_ft = smoothstep(-0.08, -0.16, p.y)
                weights[f"Foot_{sfx}"] = 1.0 - t_ft
                weights[f"Toe_{sfx}"] = t_ft
            elif p.z < 0.135:
                t_af = smoothstep(0.15, 0.08, p.z)
                weights[f"Shin_{sfx}"] = 1.0 - t_af
                weights[f"Foot_{sfx}"] = t_af
            elif p.z < 0.54:
                t_ks = smoothstep(0.46, 0.55, p.z)
                weights[f"Shin_{sfx}"] = 1.0 - t_ks
                weights[f"Thigh_{sfx}"] = t_ks
            else:
                t_ht = smoothstep(0.86, 0.96, p.z)
                weights[f"Thigh_{sfx}"] = 1.0 - t_ht
                weights["Hips"] = t_ht

        else:
            # Torso + Waist Hoses blended smoothly across Hips -> Spine -> Spine1 -> Chest
            spine_bands = [
                ("Hips", 0.95),
                ("Spine", 1.09),
                ("Spine1", 1.25),
                ("Chest", 1.41),
            ]
            for bname, cz in spine_bands:
                dz = (p.z - cz) / 0.135
                weights[bname] = math.exp(-dz * dz * 1.35)

        total = sum(weights.values())
        if total < 1e-6:
            unweighted += 1
            weights = {"Hips": 1.0}
            total = 1.0

        for bname, w in weights.items():
            nw = w / total
            if nw > 0.002:
                vg_map[bname].add([v.index], nw, "REPLACE")

    if unweighted > 0:
        raise RuntimeError(f"Found {unweighted} unweighted vertices!")

    mod = mesh_obj.modifiers.new("ArmatureDeform", "ARMATURE")
    mod.object = arm_obj
    mesh_obj.parent = arm_obj
    print(f"[Skinning] Weighted {len(mesh_obj.data.vertices)} vertices across {len(bone_defs)} bones (unweighted=0)")


# ---------------------------------------------------------------------------
# 4. 3-View Verification Render (Front / Back / Right Side + Attached Gear)
# ---------------------------------------------------------------------------
def configure_preview_materials():
    def load_tex(fname, colorspace="sRGB"):
        p = os.path.join(TEX_DIR, fname)
        if not os.path.exists(p):
            return None
        img = bpy.data.images.load(p, check_existing=True)
        img.colorspace_settings.name = colorspace
        return img

    def set_mat(mname, base_col, roughness=0.75, metallic=0.0, tex_file=None, norm_file=None, emit_col=None):
        mat = bpy.data.materials.get(mname) or bpy.data.materials.new(mname)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = (*base_col, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if emit_col:
            bsdf.inputs["Emission Color"].default_value = (*emit_col, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 4.0

        if tex_file:
            img = load_tex(tex_file)
            if img:
                tex_n = nt.nodes.new("ShaderNodeTexImage")
                tex_n.image = img
                nt.links.new(tex_n.outputs["Color"], bsdf.inputs["Base Color"])
        if norm_file:
            img = load_tex(norm_file, "Non-Color")
            if img:
                tn = nt.nodes.new("ShaderNodeTexImage")
                tn.image = img
                nmap = nt.nodes.new("ShaderNodeNormalMap")
                nt.links.new(tn.outputs["Color"], nmap.inputs["Color"])
                nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
        return mat

    set_mat("SuitFabric", (0.58, 0.56, 0.53), 0.85, 0.0, "T_EVA_SuitWeathered_D.png", "T_EVA_SuitWeathered_N.png")
    set_mat("OrangeTrim", (0.74, 0.28, 0.09), 0.72, 0.05)
    set_mat("DarkBellows", (0.20, 0.19, 0.18), 0.80, 0.08)
    set_mat("MetalHardware", (0.45, 0.47, 0.50), 0.38, 0.82)
    set_mat("MissionPatch", (0.20, 0.20, 0.22), 0.72, 0.02, "T_EVA_Patch_D.png")
    set_mat("SuitLED", (1.0, 0.96, 0.90), 0.2, 0.1, emit_col=(1.0, 0.96, 0.90))

    mat_cer = set_mat("Ceramic", (0.74, 0.73, 0.70), 0.55, 0.15)
    mat_met = set_mat("Metal", (0.46, 0.48, 0.52), 0.35, 0.82)
    mat_vis = set_mat("VisorChrome", (0.04, 0.05, 0.06), 0.06, 0.96)
    mat_org = set_mat("OrangeTrim", (0.74, 0.28, 0.09), 0.72, 0.05)
    mat_led = set_mat("HeadlightLED", (1.0, 0.96, 0.90), 0.2, 0.0, emit_col=(1.0, 0.96, 0.90))
    mat_hose = set_mat("HoseRubber", (0.16, 0.16, 0.17), 0.78, 0.15)
    mat_en = set_mat("EnergyBlue", (0.22, 0.88, 1.0), 0.2, 0.1, emit_col=(0.22, 0.88, 1.0))
    mat_grip = set_mat("DarkGrip", (0.14, 0.15, 0.16), 0.72, 0.2)

    return {
        "Ceramic": mat_cer, "Metal": mat_met, "VisorChrome": mat_vis,
        "OrangeTrim": mat_org, "HeadlightLED": mat_led, "HoseRubber": mat_hose,
        "Energy": mat_en, "EnergyBlue": mat_en, "DarkGrip": mat_grip,
    }


def render_three_view_preview(arm_obj, mesh_obj):
    prev_mats = configure_preview_materials()

    # Load matching gear FBXs temporarily for the render composite (never included in SM_EVA_AstronautSkinned.fbx!)
    gear_objs = []

    def import_gear(fbx_name, loc, delta_rot_deg=(0, 0, 0)):
        fp = os.path.join(MESH_DIR, fbx_name)
        bpy.ops.import_scene.fbx(filepath=fp)
        imported = [o for o in bpy.context.selected_objects if o.type == "MESH"]
        for o in imported:
            # Keep imported upright rotation intact; apply optional delta rotation in world space
            if any(abs(a) > 0.01 for a in delta_rot_deg):
                d_mat = Euler([math.radians(a) for a in delta_rot_deg], "XYZ").to_matrix().to_4x4()
                o.matrix_world = Matrix.Translation(Vector(loc)) @ d_mat @ o.matrix_world
            else:
                o.location = Vector(loc)
            for idx, m in enumerate(o.data.materials):
                if m and m.name in prev_mats:
                    o.data.materials[idx] = prev_mats[m.name]
            gear_objs.append(o)

    import_gear("SM_EVA_Helmet.fbx", (0.0, -0.01, 1.66))
    import_gear("SM_EVA_ChestRig.fbx", (0.0, -0.02, 1.25))
    import_gear("SM_SuitJetpack.fbx", (0.0, 0.22, 1.27))
    import_gear("SM_EVA_WristPad.fbx", (0.31, -0.02, 1.04), (0, 90, 0))
    import_gear("SM_PlasmaBlaster.fbx", (-0.31, -0.14, 0.86), (-38, 0, 0))

    # Lighting + backdrop (even soft studio lighting to inspect all details clearly)
    world = bpy.data.worlds.new("PreviewWorld")
    bpy.context.scene.world = world
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.04, 0.045, 0.055, 1.0)
    bg.inputs["Strength"].default_value = 1.4

    for lname, loc, rot, energy in (
        ("KeySun", (2.5, -4.5, 4.0), (52, 0, 28), 3.6),
        ("FillSun", (-2.5, -3.5, 2.5), (68, 0, -35), 2.2),
        ("BackSun", (0.0, 4.5, 3.5), (60, 0, 180), 3.0),
    ):
        ld = bpy.data.lights.new(lname, "SUN")
        ld.energy = energy
        lo = bpy.data.objects.new(lname, ld)
        lo.location = loc
        lo.rotation_euler = [math.radians(a) for a in rot]
        bpy.context.collection.objects.link(lo)
        gear_objs.append(lo)

    # Render Front, Back, Right views and stitch side-by-side via numpy
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.cycles.device = "CPU"
    scene.render.resolution_x = 420
    scene.render.resolution_y = 600
    scene.render.image_settings.file_format = "PNG"

    cam_d = bpy.data.cameras.new("PrevCam")
    cam_d.lens = 58
    cam_o = bpy.data.objects.new("PrevCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    panels = []
    views = [
        ("front", (0.0, -3.2, 1.02), (90, 0, 0)),
        ("back", (0.0, 3.2, 1.02), (90, 0, 180)),
        ("right", (-3.2, 0.0, 1.02), (90, 0, -90)),
    ]
    for vname, cloc, crot in views:
        tmp_p = os.path.join(TOOLS_DIR, f"_tmp_{vname}.png")
        cam_o.location = cloc
        cam_o.rotation_euler = [math.radians(a) for a in crot]
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(tmp_p, check_existing=False)
        arr = np.empty(420 * 600 * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        panels.append(arr.reshape((600, 420, 4)))
        bpy.data.images.remove(img)
        os.remove(tmp_p)

    comp = np.concatenate(panels, axis=1)
    save_rgba_png("PreviewComp", comp, PREVIEW_OUT, non_color=False)
    print(f"[Preview] Rendered 3-view comparison to {PREVIEW_OUT}")


def main():
    generate_suit_textures_and_audio()

    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm_obj, bone_defs = build_armature()
    mesh_obj = build_suit_mesh()
    assign_smooth_skin_weights(mesh_obj, arm_obj, bone_defs)

    # Export clean skinned FBX BEFORE adding temporary preview gear
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    fbx_out = os.path.join(MESH_DIR, "SM_EVA_AstronautSkinned.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
    )
    print(f"[Skinning] Exported {fbx_out}")

    render_three_view_preview(arm_obj, mesh_obj)


if __name__ == "__main__":
    main()
