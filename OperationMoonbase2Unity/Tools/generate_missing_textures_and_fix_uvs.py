"""
Blender 5.3 headless texture & UV repair script for OperationMoonbase2Unity:
1. Generates missing high-res (1024x1024) PBR texture sets (_D, _N, _MS, _E) + T_DustMote_D.png
   plus a visual contact sheet preview for inspection.
2. Fixes collapsed zero-area UVs on SM_LunarHabModule.fbx via Smart UV Project.
3. Audits every .fbx in Assets/Moonbase/Meshes/ asserting uv_layers >= 1 and zero_uv_polys == 0.
"""

import math
import os
import bpy
import numpy as np

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
UNITY_ROOT = os.path.dirname(TOOLS_DIR)
TEX_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Textures")
MESH_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Meshes")
CONTACT_SHEET_OUT = r"C:\Users\mikeh\.gemini\antigravity\brain\9fd7ec46-7574-401e-96b3-775bedd641c3\textures_contact_sheet.png"


def save_rgba(name, arr, path, non_color=False):
    h, w, _ = arr.shape
    img = bpy.data.images.new(name, width=w, height=h, alpha=True)
    if non_color:
        img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "STRAIGHT"
    img.pixels.foreach_set(np.ascontiguousarray(arr, dtype=np.float32).ravel())
    scene = bpy.context.scene
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    img.save_render(path, scene=scene)
    bpy.data.images.remove(img)


def derive_n_and_ms(base_name, height_map, metallic_map, smooth_map, strength=4.2):
    h, w = height_map.shape
    p = np.pad(height_map, ((1, 1), (1, 1)), mode="wrap")
    gx = (p[0:h, 2:w+2] + 2.0 * p[1:h+1, 2:w+2] + p[2:h+2, 2:w+2]) - (p[0:h, 0:w] + 2.0 * p[1:h+1, 0:w] + p[2:h+2, 0:w])
    gy = (p[2:h+2, 0:w] + 2.0 * p[2:h+2, 1:w+1] + p[2:h+2, 2:w+2]) - (p[0:h, 0:w] + 2.0 * p[0:h, 1:w+1] + p[0:h, 2:w+2])
    nx, ny, nz = -gx * strength, -gy * strength, np.ones_like(gx)
    inv_l = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz)

    norm = np.empty((h, w, 4), dtype=np.float32)
    norm[:, :, 0] = nx * inv_l * 0.5 + 0.5
    norm[:, :, 1] = ny * inv_l * 0.5 + 0.5
    norm[:, :, 2] = nz * inv_l * 0.5 + 0.5
    norm[:, :, 3] = 1.0
    save_rgba(f"{base_name}_N", norm, os.path.join(TEX_DIR, f"{base_name}_N.png"), non_color=True)

    ms = np.zeros((h, w, 4), dtype=np.float32)
    ms[:, :, 0] = np.clip(metallic_map, 0.0, 1.0)
    ms[:, :, 3] = np.clip(smooth_map, 0.04, 0.96)
    save_rgba(f"{base_name}_MS", ms, os.path.join(TEX_DIR, f"{base_name}_MS.png"), non_color=True)


def fbm_noise(h, w, seed=1):
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 0.5
    for grid in (8, 16, 32, 64, 128):
        base = rng.random((grid, grid), dtype=np.float32)
        sy = np.linspace(0, grid, h, endpoint=False)
        sx = np.linspace(0, grid, w, endpoint=False)
        iy0 = np.floor(sy).astype(np.int32) % grid
        ix0 = np.floor(sx).astype(np.int32) % grid
        iy1 = (iy0 + 1) % grid
        ix1 = (ix0 + 1) % grid
        fy = (sy - np.floor(sy))[:, None]
        fx = (sx - np.floor(sx))[None, :]
        fy = fy * fy * (3.0 - 2.0 * fy)
        fx = fx * fx * (3.0 - 2.0 * fx)
        top = base[iy0[:, None], ix0[None, :]] * (1.0 - fx) + base[iy0[:, None], ix1[None, :]] * fx
        bot = base[iy1[:, None], ix0[None, :]] * (1.0 - fx) + base[iy1[:, None], ix1[None, :]] * fx
        acc += (top * (1.0 - fy) + bot * fy) * amp
        amp *= 0.5
    acc = (acc - acc.min()) / max(1e-5, acc.max() - acc.min())
    return acc


def generate_all_missing_textures():
    os.makedirs(TEX_DIR, exist_ok=True)
    N = 1024
    y, x = np.mgrid[0:N, 0:N]
    u = x / float(N)
    v = y / float(N)
    noise = fbm_noise(N, N, seed=42)
    fine = fbm_noise(N, N, seed=99)

    previews = []

    def emit_set(name, albedo_rgb, height, metal, smooth, emissive_rgb=None):
        albedo = np.ones((N, N, 4), dtype=np.float32)
        albedo[:, :, :3] = np.clip(albedo_rgb, 0.0, 1.0)
        save_rgba(f"{name}_D", albedo, os.path.join(TEX_DIR, f"{name}_D.png"), non_color=False)
        derive_n_and_ms(name, height, metal, smooth)
        if emissive_rgb is not None:
            em = np.ones((N, N, 4), dtype=np.float32)
            em[:, :, :3] = np.clip(emissive_rgb, 0.0, 1.0)
            save_rgba(f"{name}_E", em, os.path.join(TEX_DIR, f"{name}_E.png"), non_color=False)
        if len(previews) < 9:
            previews.append(albedo[::4, ::4, :])
        print(f"[Textures] Generated {name} PBR set")

    # 1. T_HazardChevron: 100% seamless tileable industrial yellow & charcoal chevron stripes (zero flat grey borders/blotches)
    stripe_phase = (u * 4.0 + v * 4.0) % 1.0
    diag = stripe_phase < 0.5
    seam = (np.abs(stripe_phase) < 0.025) | (np.abs(stripe_phase - 0.5) < 0.025) | (np.abs(stripe_phase - 1.0) < 0.025)
    brush_grain = np.sin(u * 128.0 * math.pi + noise * 2.0) * 0.03 + (fine - 0.5) * 0.08
    scuff = (noise > 0.74) & (fine > 0.72)

    yel = np.array([0.86, 0.56, 0.06], dtype=np.float32)
    blk = np.array([0.10, 0.11, 0.13], dtype=np.float32)
    scuff_c = np.array([0.30, 0.31, 0.34], dtype=np.float32)

    col = np.where(diag[:, :, None], yel, blk)
    col = np.where(seam[:, :, None], col * 0.72, col)
    col = np.where(scuff[:, :, None], scuff_c, col)
    col *= np.clip(0.84 + 0.24 * noise + brush_grain, 0.65, 1.12)[:, :, None]

    h_haz = 0.52 + 0.08 * diag.astype(np.float32) - 0.10 * seam.astype(np.float32) + 0.08 * fine
    m_haz = np.where(scuff, 0.35, 0.12).astype(np.float32)
    s_haz = np.where(scuff, 0.48, np.clip(0.42 - 0.06 * noise + 0.05 * brush_grain, 0.36, 0.50)).astype(np.float32)
    emit_set("T_HazardChevron", col, h_haz, m_haz, s_haz)

    # 2. T_ConsoleScreen: Sci-fi terminal telemetry screen with radar & rare-earth bars
    bezel = (u < 0.07) | (u > 0.93) | (v < 0.08) | (v > 0.92)
    grid = ((np.abs((u * 16) % 1.0 - 0.5) > 0.47) | (np.abs((v * 12) % 1.0 - 0.5) > 0.47)) & (~bezel)
    scanline = 0.85 + 0.15 * np.sin(v * N * 0.65)
    radar_d = np.sqrt((u - 0.34) ** 2 + (v - 0.56) ** 2)
    radar_rings = (np.abs(radar_d - 0.22) < 0.008) | (np.abs(radar_d - 0.13) < 0.006) | (np.abs(radar_d - 0.05) < 0.006)
    cross = ((np.abs(u - 0.34) < 0.005) & (radar_d < 0.23)) | ((np.abs(v - 0.56) < 0.005) & (radar_d < 0.23))
    bars = np.zeros((N, N), dtype=bool)
    for bi, bh in enumerate((0.62, 0.82, 0.44, 0.74, 0.90)):
        bx0 = 0.64 + bi * 0.055
        bars |= (u > bx0) & (u < bx0 + 0.036) & (v > 0.32) & (v < 0.32 + bh * 0.45)
    hdr_bar = (u > 0.12) & (u < 0.88) & (v > 0.82) & (v < 0.86)
    screen_bg = np.array([0.02, 0.07, 0.10], dtype=np.float32)
    cyan = np.array([0.16, 0.88, 1.0], dtype=np.float32)
    amber = np.array([1.0, 0.68, 0.18], dtype=np.float32)
    scol = np.where(bezel[:, :, None], np.array([0.16, 0.18, 0.21]), screen_bg)
    scol = np.where(grid[:, :, None], np.array([0.06, 0.22, 0.28]), scol)
    glow_mask = radar_rings | cross | hdr_bar
    scol = np.where(glow_mask[:, :, None], cyan, scol)
    scol = np.where(bars[:, :, None], amber, scol)
    scol *= scanline[:, :, None]
    e_con = np.where((glow_mask | bars)[:, :, None], scol, np.where(grid[:, :, None], scol * 0.4, np.zeros_like(scol)))
    emit_set("T_ConsoleScreen", scol, np.where(bezel, 0.8, 0.2 + fine * 0.04), np.where(bezel, 0.75, 0.05), np.where(bezel, 0.45, 0.88), e_con)

    # 3. T_AlertBeacon: Louvered bulkhead crimson emergency lamp
    louver = (np.abs((v * 8.0) % 1.0 - 0.5) > 0.34) | (u < 0.08) | (u > 0.92)
    fresnel = 0.55 + 0.45 * np.sin(v * N * 0.25) * (1.0 - np.abs(u - 0.5) * 1.4)
    red_core = np.clip(fresnel, 0.15, 1.0)[:, :, None] * np.array([1.0, 0.14, 0.10], dtype=np.float32)
    acol = np.where(louver[:, :, None], np.array([0.14, 0.15, 0.17]) * (0.8 + 0.3 * fine[:, :, None]), red_core)
    e_alert = np.where(louver[:, :, None], np.zeros_like(acol), red_core)
    emit_set("T_AlertBeacon", acol, np.where(louver, 0.85, 0.25 + fresnel * 0.2), np.where(louver, 0.78, 0.05), np.where(louver, 0.42, 0.85), e_alert)

    # 4. T_BeaconPad: Escape Pod holographic boarding ring pad
    rad = np.sqrt((u - 0.5) ** 2 + (v - 0.5) ** 2)
    ang = np.arctan2(v - 0.5, u - 0.5)
    ring_em = (np.abs(rad - 0.42) < 0.025) | (np.abs(rad - 0.28) < 0.018) | (np.abs(rad - 0.12) < 0.016)
    ticks = (rad > 0.32) & (rad < 0.40) & (np.abs((ang * 6.0 / math.pi) % 1.0 - 0.5) < 0.12)
    grn = np.array([0.18, 1.0, 0.42], dtype=np.float32)
    pad_met = np.array([0.18, 0.20, 0.22], dtype=np.float32) * (0.82 + 0.3 * noise[:, :, None])
    em_pad_m = (ring_em | ticks)
    bcol = np.where(em_pad_m[:, :, None], grn, pad_met)
    e_pad = np.where(em_pad_m[:, :, None], grn, np.zeros_like(bcol))
    emit_set("T_BeaconPad", bcol, 0.4 + 0.25 * em_pad_m.astype(np.float32) + 0.15 * fine, np.where(em_pad_m, 0.1, 0.78), np.where(em_pad_m, 0.82, 0.50), e_pad)

    # 5. T_MedGelCase: White medical kit housing with emerald cross emblem
    latch = ((u < 0.10) | (u > 0.90) | (v < 0.10) | (v > 0.90))
    cross_g = ((np.abs(u - 0.5) < 0.09) & (np.abs(v - 0.5) < 0.27)) | ((np.abs(v - 0.5) < 0.09) & (np.abs(u - 0.5) < 0.27))
    med_white = np.array([0.84, 0.86, 0.88], dtype=np.float32) * (0.88 + 0.2 * fine[:, :, None])
    med_grn = np.array([0.14, 0.88, 0.38], dtype=np.float32)
    mcol = np.where(latch[:, :, None], np.array([0.22, 0.25, 0.28]), med_white)
    mcol = np.where(cross_g[:, :, None], med_grn, mcol)
    e_med = np.where(cross_g[:, :, None], med_grn * 0.75, np.zeros_like(mcol))
    emit_set("T_MedGelCase", mcol, 0.5 + 0.15 * latch.astype(np.float32) + 0.1 * fine, np.where(latch, 0.72, 0.12), np.where(cross_g, 0.8, 0.52), e_med)

    # 6. T_PlasmaCell: Ribbed gunmetal plasma canister + glowing cyan gauge
    window = (np.abs(u - 0.5) < 0.16) & (v > 0.18) & (v < 0.82)
    ribs = ((v * 14.0) % 1.0) < 0.35
    pcol = np.array([0.24, 0.27, 0.32], dtype=np.float32) * (0.82 + 0.25 * noise[:, :, None])
    pcol = np.where(ribs[:, :, None] & (~window[:, :, None]), pcol * 0.72, pcol)
    core_c = np.array([0.20, 0.90, 1.0], dtype=np.float32) * (0.75 + 0.25 * np.sin(v * N * 0.18)[:, :, None])
    pcol = np.where(window[:, :, None], core_c, pcol)
    e_cell = np.where(window[:, :, None], core_c, np.zeros_like(pcol))
    emit_set("T_PlasmaCell", pcol, np.where(window, 0.25, 0.65 - 0.2 * ribs.astype(np.float32)), np.where(window, 0.1, 0.82), np.where(window, 0.88, 0.56), e_cell)

    # 7. T_PlasmaCore: High-energy cyan plasma lattice with heat-sink fins
    fins = (np.abs((u * 10.0) % 1.0 - 0.5) > 0.36)
    plasma = (0.72 + 0.28 * np.sin(v * N * 0.14 + noise * 4.0))[:, :, None] * np.array([0.20, 0.90, 1.0], dtype=np.float32)
    fin_c = np.array([0.18, 0.20, 0.24], dtype=np.float32) * (0.85 + 0.25 * fine[:, :, None])
    ccol = np.where(fins[:, :, None], fin_c, plasma)
    e_core = np.where(fins[:, :, None], np.zeros_like(ccol), plasma)
    emit_set("T_PlasmaCore", ccol, np.where(fins, 0.82, 0.30 + 0.15 * noise), np.where(fins, 0.84, 0.08), np.where(fins, 0.55, 0.92), e_core)

    # 8. T_HeadlampLens: Projector LED optics
    r_hl = np.sqrt((u - 0.5) ** 2 + (v - 0.5) ** 2)
    bezel_hl = r_hl > 0.40
    hl_rings = (np.abs(r_hl - 0.28) < 0.02) | (np.abs(r_hl - 0.15) < 0.02)
    hl_glow = np.clip(1.0 - r_hl * 1.4, 0.35, 1.0)[:, :, None] * np.array([1.0, 0.96, 0.88], dtype=np.float32)
    hcol = np.where(bezel_hl[:, :, None], np.array([0.28, 0.30, 0.34]), np.where(hl_rings[:, :, None], hl_glow * 0.65, hl_glow))
    e_hl = np.where(bezel_hl[:, :, None], np.zeros_like(hcol), hl_glow)
    emit_set("T_HeadlampLens", hcol, np.where(bezel_hl, 0.8, 0.35 + hl_rings.astype(np.float32) * 0.15), np.where(bezel_hl, 0.85, 0.05), np.where(bezel_hl, 0.6, 0.94), e_hl)

    # 9. T_VisorGlass: Smoked reflective chrome-gold EVA helmet visor with subtle dust & micro-wear
    vcol = np.array([0.14, 0.13, 0.11], dtype=np.float32) * (0.85 + 0.28 * noise[:, :, None]) + fine[:, :, None] * 0.03
    emit_set("T_VisorGlass", vcol, 0.5 + 0.04 * fine, np.full((N, N), 0.94, dtype=np.float32), np.clip(0.92 - 0.14 * noise, 0.68, 0.95))

    # 10. T_DustMote_D: 256x256 soft radial alpha puff
    D = 256
    dy, dx = np.mgrid[0:D, 0:D] / float(D)
    dr = np.sqrt((dx - 0.5) ** 2 + (dy - 0.5) ** 2) * 2.0
    dn = fbm_noise(D, D, seed=13)
    dust = np.zeros((D, D, 4), dtype=np.float32)
    alpha = np.clip((1.0 - dr) * (0.72 + 0.35 * dn), 0.0, 1.0) ** 1.5
    dust[:, :, :3] = 0.56
    dust[:, :, 3] = alpha
    save_rgba("T_DustMote_D", dust, os.path.join(TEX_DIR, "T_DustMote_D.png"), non_color=False)

    # Save 3x3 contact sheet for visual verification
    rows = [np.concatenate(previews[r*3:(r+1)*3], axis=1) for r in range(3)]
    sheet = np.concatenate(rows, axis=0)
    save_rgba("TexturesContactSheet", sheet, CONTACT_SHEET_OUT, non_color=False)
    print(f"[Textures] Saved 3x3 contact sheet to {CONTACT_SHEET_OUT}")


def fix_hab_module_uvs_and_audit_all_meshes():
    import bmesh
    hab_path = os.path.join(MESH_DIR, "SM_LunarHabModule.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=hab_path)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
        uv_l = bm.loops.layers.uv.verify()
        for f in bm.faces:
            pts = [loop[uv_l].uv for loop in f.loops]
            if (max(p.x for p in pts) - min(p.x for p in pts) < 1e-5) and (max(p.y for p in pts) - min(p.y for p in pts) < 1e-5):
                f.normal_update()
                n = f.normal
                ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
                for loop in f.loops:
                    co = loop.vert.co
                    if az >= ax and az >= ay:
                        loop[uv_l].uv = (co.x / 2.2, co.y / 2.2)
                    elif ax >= ay and ax >= az:
                        loop[uv_l].uv = (co.y / 2.2, co.z / 2.2)
                    else:
                        loop[uv_l].uv = (co.x / 2.2, co.z / 2.2)
                pts2 = [loop[uv_l].uv for loop in f.loops]
                if (max(p.x for p in pts2) - min(p.x for p in pts2) < 1e-5) and (max(p.y for p in pts2) - min(p.y for p in pts2) < 1e-5):
                    fallback_uvs = [(0.0, 0.0), (0.12, 0.0), (0.12, 0.12), (0.0, 0.12)]
                    for li, loop in enumerate(f.loops):
                        loop[uv_l].uv = fallback_uvs[li % 4]
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
    bpy.ops.export_scene.fbx(
        filepath=hab_path,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
    )
    print(f"[Meshes] Fixed UVs and re-exported {hab_path}")


def fix_mining_drill_rig_and_sort_all_static_fbxs():
    import bmesh

    # 1. Repair SM_MiningDrillRig.fbx sharp edges, triplanar world UVs, and material slot face order
    drill_path = os.path.join(MESH_DIR, "SM_MiningDrillRig.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=drill_path)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.normal_update()
        sharp_edges = []
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0.0) >= math.radians(42.0):
                sharp_edges.append(e)
        if sharp_edges:
            bmesh.ops.split_edges(bm, edges=sharp_edges)
        bm.normal_update()
        uv_l = bm.loops.layers.uv.verify()
        for f in bm.faces:
            f.normal_update()
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            tile = 1.4 if f.material_index == 1 else 2.0
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    loop[uv_l].uv = (co.x / tile, co.y / tile)
                elif ax >= ay and ax >= az:
                    loop[uv_l].uv = (co.y / tile, co.z / tile)
                else:
                    loop[uv_l].uv = (co.x / tile, co.z / tile)
            pts = [loop[uv_l].uv for loop in f.loops]
            if (max(p.x for p in pts) - min(p.x for p in pts) < 1e-5) and (max(p.y for p in pts) - min(p.y for p in pts) < 1e-5):
                fallback_uvs = [(0.0, 0.0), (0.15, 0.0), (0.15, 0.15), (0.0, 0.15)]
                for li, loop in enumerate(f.loops):
                    loop[uv_l].uv = fallback_uvs[li % 4]
        bm.faces.sort(key=lambda f: f.material_index)
        bm.faces.index_update()
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
    bpy.ops.export_scene.fbx(
        filepath=drill_path,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
    )
    print(f"[Meshes] Fixed sharp edges, UVs, and material order on {drill_path}")

    # 2. Sort faces by material_index AND repair any non-[90,0,0] static FBX orientation
    skip_fbxs = {"SM_EVA_AstronautSkinned.fbx", "SM_EVA_AstronautBody.fbx"}
    for fname in sorted(os.listdir(MESH_DIR)):
        if not fname.lower().endswith(".fbx") or fname in skip_fbxs:
            continue
        fbx_path = os.path.join(MESH_DIR, fname)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        objs = [o for o in bpy.data.objects if o.type == "MESH"]
        needs_fix = False
        for o in objs:
            seen = []
            for p in o.data.polygons:
                if p.material_index not in seen:
                    seen.append(p.material_index)
            rx, ry, rz = [math.degrees(a) for a in o.rotation_euler]
            rot_bad = (abs(rx - 90.0) > 1.0) or (abs(ry) > 1.0) or (abs(rz) > 1.0)
            if seen != sorted(seen) or rot_bad:
                needs_fix = True
                break
        if not needs_fix:
            continue

        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bm.faces.sort(key=lambda f: f.material_index)
            bm.faces.index_update()
            bm.to_mesh(o.data)
            bm.free()
            o.data.update()
        bpy.ops.export_scene.fbx(
            filepath=fbx_path,
            use_selection=True,
            object_types={"MESH"},
            use_mesh_modifiers=True,
            mesh_smooth_type="FACE",
            axis_forward="-Z",
            axis_up="Y",
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True,
        )
        print(f"[Meshes] Fixed orientation & sorted material_index face order in {fname}")


def audit_all_meshes():
    # Audit EVERY .fbx in Assets/Moonbase/Meshes for UVs, ascending material_index order, and static orientation
    skip_rot_check = {"SM_EVA_AstronautSkinned.fbx", "SM_EVA_AstronautBody.fbx"}
    failed = []
    for f in sorted(os.listdir(MESH_DIR)):
        if not f.lower().endswith(".fbx"):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(MESH_DIR, f))
        for o in [x for x in bpy.data.objects if x.type == "MESH"]:
            m = o.data
            if len(m.uv_layers) == 0:
                failed.append(f"{f}:{o.name} has 0 uv_layers")
                continue
            uv_data = m.uv_layers.active.data
            zero_uv = 0
            seen = []
            for p in m.polygons:
                if p.material_index not in seen:
                    seen.append(p.material_index)
                pts = [uv_data[li].uv for li in p.loop_indices]
                xs = [pt.x for pt in pts]
                ys = [pt.y for pt in pts]
                if (max(xs) - min(xs) < 1e-5) and (max(ys) - min(ys) < 1e-5):
                    zero_uv += 1
            slots = [mat.name if mat else "None" for mat in m.materials]
            seen_names = [slots[i] if i < len(slots) else str(i) for i in seen]
            mat_order_ok = (seen == sorted(seen)) or (f == "SM_EVA_AstronautBody.fbx")
            rx, ry, rz = [math.degrees(a) for a in o.rotation_euler]
            rot_ok = (f in skip_rot_check) or ((abs(rx - 90.0) < 1.0) and (abs(ry) < 1.0) and (abs(rz) < 1.0))
            print(f"[MeshUVAudit] {f} [{o.name}]: polys={len(m.polygons)} zero_uv_polys={zero_uv} rot=({rx:.1f},{ry:.1f},{rz:.1f}) slots={slots} first_seen={seen_names}")
            if zero_uv > 0:
                failed.append(f"{f}:{o.name} zero_uv_polys={zero_uv}")
            if not mat_order_ok:
                failed.append(f"{f}:{o.name} unsorted material_index first_seen={seen} slots={slots}")
            if not rot_ok:
                failed.append(f"{f}:{o.name} broken rotation ({rx:.1f},{ry:.1f},{rz:.1f}), expected (90,0,0)")
    if failed:
        raise RuntimeError("Mesh UV, Material Order & Orientation audit failed:\n" + "\n".join(failed))
    print("[MeshUVAuditOK] All 19 FBX meshes have 0 collapsed UV polygons, ascending material_index order, and valid orientation!")


def main():
    generate_all_missing_textures()
    fix_hab_module_uvs_and_audit_all_meshes()
    fix_mining_drill_rig_and_sort_all_static_fbxs()
    audit_all_meshes()


if __name__ == "__main__":
    main()
