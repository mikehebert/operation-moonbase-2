"""
Blender 5.3 headless asset preparation for OperationMoonbase2Unity:
1. Generates Unity URP Metallic-Smoothness maps (*_MS.png: R=Metallic, A=1-Roughness) from *_R.png.
2. Normalizes and exports all 18 FBX meshes from OperationMoonbase2/Tools/GeneratedMeshes/ into
   OperationMoonbase2Unity/Assets/Moonbase/Meshes/, verifying upward normals on SM_LunarCraterTerrain.
3. Sculpts a hierarchical, articulated photoreal NASA EVA Astronaut body (SM_EVA_AstronautBody.fbx)
   matching Mockups/Main Character Level 1.jpg.
"""

import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
import numpy as np

UNITY_TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
UNITY_ROOT = os.path.dirname(UNITY_TOOLS_DIR)
UNITY_TEX_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Textures")
UNITY_MESH_DIR = os.path.join(UNITY_ROOT, "Assets", "Moonbase", "Meshes")

REPO_ROOT = os.path.dirname(UNITY_ROOT)
SRC_MESH_DIR = os.path.join(REPO_ROOT, "OperationMoonbase2", "Tools", "GeneratedMeshes")


def generate_metallic_smoothness_maps():
    os.makedirs(UNITY_TEX_DIR, exist_ok=True)
    specs = [
        ("T_LunarRegolith", 0.00),
        ("T_LunarRock", 0.00),
        ("T_MoonbaseHull", 0.72),
        ("T_IndustrialMetal", 0.80),
        ("T_WeatheredCeramic", 0.20),
        ("T_AstronautSuit", 0.00),
        ("T_AlienBioArmor", 0.45),
        ("T_AlienChitin", 0.45),
        ("T_MineralCrystal", 0.35),
    ]
    created = 0
    for base_name, metallic in specs:
        rough_path = os.path.join(UNITY_TEX_DIR, f"{base_name}_R.png")
        ms_path = os.path.join(UNITY_TEX_DIR, f"{base_name}_MS.png")
        if not os.path.exists(rough_path):
            raise FileNotFoundError(f"Missing roughness map: {rough_path}")

        r_img = bpy.data.images.load(rough_path, check_existing=False)
        w, h = r_img.size[0], r_img.size[1]
        r_pix = np.empty(w * h * 4, dtype=np.float32)
        r_img.pixels.foreach_get(r_pix)
        r_arr = r_pix.reshape((h, w, 4))
        rough = np.clip(r_arr[:, :, 0], 0.02, 0.98)
        bpy.data.images.remove(r_img)

        out_ms = np.zeros((h, w, 4), dtype=np.float32)
        out_ms[:, :, 0] = metallic
        out_ms[:, :, 3] = np.clip(1.0 - rough, 0.02, 0.96)

        ms_img = bpy.data.images.new(f"{base_name}_MS", width=w, height=h, alpha=True)
        ms_img.colorspace_settings.name = "Non-Color"
        ms_img.alpha_mode = "STRAIGHT"
        ms_img.pixels.foreach_set(out_ms.ravel())
        ms_img.filepath_raw = ms_path
        ms_img.file_format = "PNG"

        scene = bpy.context.scene
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGBA"
        scene.render.image_settings.color_depth = "8"
        ms_img.save_render(ms_path, scene=scene)
        bpy.data.images.remove(ms_img)

        # Verify saved alpha channel is non-zero
        chk = bpy.data.images.load(ms_path, check_existing=False)
        chk_arr = np.empty(w * h * 4, dtype=np.float32)
        chk.pixels.foreach_get(chk_arr)
        alpha_max = float(chk_arr.reshape((h, w, 4))[:, :, 3].max())
        bpy.data.images.remove(chk)
        if alpha_max <= 0.01:
            raise RuntimeError(f"Alpha channel collapsed when saving {ms_path}")
        created += 1
        print(f"[Textures] Saved {base_name}_MS.png ({w}x{h}, M={metallic:.2f}, maxS={alpha_max:.2f})")
    print(f"[Textures] Generated {created} Unity Metallic-Smoothness maps.")


def normalize_and_export_existing_meshes():
    os.makedirs(UNITY_MESH_DIR, exist_ok=True)
    # Meshes whose forward (+X in Unreal Blender) should rotate -90 deg around Z to align +Z forward in Unity
    rotate_neg_90_z = {
        "SM_Alien_Enforcer",
        "SM_Alien_Spitter",
        "SM_Alien_Stalker",
        "SM_EVA_ChestRig",
        "SM_EVA_Helmet",
        "SM_LunarRover",
        "SM_PlasmaBlaster",
        "SM_SciFiConsole",
        "SM_SuitJetpack",
    }

    fbxs = sorted(f for f in os.listdir(SRC_MESH_DIR) if f.lower().endswith(".fbx"))
    for fname in fbxs:
        name = os.path.splitext(fname)[0]
        src_fbx = os.path.join(SRC_MESH_DIR, fname)
        dst_fbx = os.path.join(UNITY_MESH_DIR, fname)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=src_fbx)
        mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
        if not mesh_objs:
            raise RuntimeError(f"No mesh objects in {src_fbx}")

        bpy.ops.object.select_all(action="DESELECT")
        for obj in mesh_objs:
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

            if name in rotate_neg_90_z:
                rot = Matrix.Rotation(math.radians(-90.0), 4, "Z")
                obj.data.transform(rot)
                obj.data.update()

            if name == "SM_LunarCraterTerrain":
                bm = bmesh.new()
                bm.from_mesh(obj.data)
                bm.normal_update()
                flipped = 0
                for f in bm.faces:
                    if f.normal.z < 0.0:
                        f.normal_flip()
                        flipped += 1
                bm.normal_update()
                nz = [f.normal.z for f in bm.faces]
                avg_nz = sum(nz) / len(nz)
                neg_cnt = sum(1 for z in nz if z <= 0.0)
                if neg_cnt > 0 or avg_nz < 0.85:
                    raise RuntimeError(f"SM_LunarCraterTerrain normal check failed: avg_nz={avg_nz}, neg={neg_cnt}")
                bm.to_mesh(obj.data)
                bm.free()
                obj.data.update()
                print(f"[Meshes] {name}: verified {len(nz)} faces avg_nz={avg_nz:.4f} neg={neg_cnt} flipped={flipped}")

        bpy.ops.export_scene.fbx(
            filepath=dst_fbx,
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
        print(f"[Meshes] Exported {dst_fbx}")

    # Re-import SM_LunarCraterTerrain from UNITY_MESH_DIR to verify exported FBX normals
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(UNITY_MESH_DIR, "SM_LunarCraterTerrain.fbx"))
    o = [o for o in bpy.data.objects if o.type == "MESH"][0]
    m = o.data
    mw = o.matrix_world.to_3x3().normalized()
    nz = [(mw @ p.normal).z for p in m.polygons]
    print(f"[Meshes] Re-import check SM_LunarCraterTerrain: count={len(nz)} avg_nz={sum(nz)/len(nz):.4f} neg={sum(1 for z in nz if z <= 0)}")


# ---------------------------------------------------------------------------
# Articulated Photoreal NASA EVA Astronaut Body (SM_EVA_AstronautBody.fbx)
# ---------------------------------------------------------------------------
def bm_box(bm, center, size, rot_deg=(0, 0, 0), bevel=0.0, mat_index=0):
    ret = bmesh.ops.create_cube(bm, size=1.0)
    verts = ret["verts"]
    scale_m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    trans_m = Matrix.Translation(Vector(center))
    xform = trans_m @ rot_m @ scale_m
    bmesh.ops.transform(bm, matrix=xform, verts=verts)

    for v in verts:
        for f in v.link_faces:
            f.material_index = mat_index

    if bevel > 0.0:
        edges = list({e for v in verts for e in v.link_edges})
        bev = bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        for v in bev.get("verts", []):
            if v.is_valid:
                for f in v.link_faces:
                    f.material_index = mat_index


def bm_cyl(bm, center, r1, r2, height, segs=20, rot_deg=(0, 0, 0), mat_index=0):
    ret = bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=r1,
        radius2=r2,
        depth=height,
    )
    verts = ret["verts"]
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    trans_m = Matrix.Translation(Vector(center))
    bmesh.ops.transform(bm, matrix=trans_m @ rot_m, verts=verts)
    for v in verts:
        for f in v.link_faces:
            f.material_index = mat_index


def bm_sphere(bm, center, radii, segs=20, rings=12, mat_index=0):
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    verts = ret["verts"]
    scale_m = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    trans_m = Matrix.Translation(Vector(center))
    bmesh.ops.transform(bm, matrix=trans_m @ scale_m, verts=verts)
    for v in verts:
        for f in v.link_faces:
            f.material_index = mat_index


def ensure_eva_materials(obj):
    names = ["SuitFabric", "OrangeTrim", "Metal", "HoseRubber"]
    for mname in names:
        mat = bpy.data.materials.get(mname)
        if mat is None:
            mat = bpy.data.materials.new(mname)
        obj.data.materials.append(mat)


def create_limb_object(name, bm, parent, world_pivot):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    ensure_eva_materials(obj)

    for p in mesh.polygons:
        p.use_smooth = True

    if parent is not None:
        obj.parent = parent
        parent_world = parent.matrix_world.translation if hasattr(parent, "matrix_world") else Vector((0, 0, 0))
        obj.location = Vector(world_pivot) - parent_world
    else:
        obj.location = Vector(world_pivot)

    bpy.context.view_layer.update()

    if len(mesh.polygons) > 0:
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.015)
        bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def convert_node_to_y_up(obj):
    """Rotate vertex buffer & local translation by -90 deg X so Blender (-Y fwd, +Z up) becomes Unity (+Z fwd, +Y up) with zero object rotation."""
    rx = Matrix.Rotation(math.radians(-90.0), 4, "X")
    if obj.type == "MESH" and obj.data is not None:
        obj.data.transform(rx)
        obj.data.update()
    obj.location = (rx @ obj.location.to_4d()).to_3d()


def build_eva_astronaut_body():
    """
    Articulated NASA EVA pressurized spacesuit exported directly in (+Z forward, +Y up) space
    with use_space_transform=False so every joint keeps zero rotation and boots sit on Y = 0.0m.
    Slots: 0=SuitFabric, 1=OrangeTrim, 2=Metal, 3=HoseRubber.
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Pelvis (pivot at Z = 0.94m)
    bm = bmesh.new()
    bm_cyl(bm, (0.0, 0.0, 0.01), 0.165, 0.175, 0.19, segs=22, mat_index=0)
    bm_box(bm, (0.0, 0.0, 0.075), (0.37, 0.27, 0.065), bevel=0.016, mat_index=3)  # waist belt
    bm_box(bm, (0.0, -0.145, 0.075), (0.09, 0.035, 0.055), bevel=0.008, mat_index=2)  # buckle
    for s in (-1.0, 1.0):
        bm_box(bm, (s * 0.175, 0.0, 0.0), (0.045, 0.16, 0.13), bevel=0.01, mat_index=1)  # orange hip tabs
        bm_box(bm, (s * 0.185, -0.04, 0.065), (0.05, 0.085, 0.08), bevel=0.01, mat_index=2)  # belt pouches
    pelvis = create_limb_object("Pelvis", bm, None, (0.0, 0.0, 0.94))

    # 2. Torso (child of Pelvis, pivot at Z = 1.02m)
    bm = bmesh.new()
    bm_cyl(bm, (0.0, 0.0, 0.17), 0.175, 0.215, 0.36, segs=24, mat_index=0)
    bm_box(bm, (0.0, 0.01, 0.34), (0.43, 0.28, 0.22), bevel=0.05, mat_index=0)  # upper chest / shoulders
    for z_ring in (0.06, 0.13, 0.20):
        bm_cyl(bm, (0.0, 0.0, z_ring), 0.188, 0.188, 0.024, segs=22, mat_index=0)
    bm_cyl(bm, (0.0, -0.01, 0.51), 0.142, 0.138, 0.065, segs=24, mat_index=2)  # helmet neck seal ring
    bm_cyl(bm, (0.0, -0.01, 0.475), 0.165, 0.155, 0.032, segs=24, mat_index=1)  # orange collar trim ring
    for s in (-1.0, 1.0):
        bm_box(bm, (s * 0.155, -0.02, 0.445), (0.085, 0.24, 0.035), bevel=0.01, mat_index=1)
        bm_box(bm, (s * 0.165, -0.115, 0.29), (0.05, 0.04, 0.24), rot_deg=(8, 0, s * -6), bevel=0.008, mat_index=3)
        bm_cyl(bm, (s * 0.215, 0.0, 0.405), 0.095, 0.095, 0.035, segs=18, rot_deg=(0, 90, 0), mat_index=2)
    torso = create_limb_object("Torso", bm, pelvis, (0.0, 0.0, 1.02))

    # HeadPivot empty under Torso at Z = 1.58m
    head_pivot = bpy.data.objects.new("HeadPivot", None)
    bpy.context.collection.objects.link(head_pivot)
    head_pivot.parent = torso
    head_pivot.location = Vector((0.0, -0.01, 1.58)) - torso.matrix_world.translation
    bpy.context.view_layer.update()

    # Arms (In Blender facing -Y: +X becomes Unity -X Left, -X becomes Unity +X Right)
    for side_sign, suffix in ((1.0, "L"), (-1.0, "R")):
        sh_x = side_sign * 0.255
        sh_z = 1.43
        bm = bmesh.new()
        bm_sphere(bm, (0.0, 0.0, 0.0), (0.082, 0.082, 0.082), segs=16, rings=10, mat_index=0)
        bm_cyl(bm, (0.0, 0.0, -0.145), 0.072, 0.082, 0.26, segs=18, mat_index=0)
        bm_cyl(bm, (0.0, 0.0, -0.085), 0.084, 0.084, 0.055, segs=18, mat_index=1)
        bm_box(bm, (side_sign * 0.072, 0.0, -0.13), (0.022, 0.078, 0.085), bevel=0.005, mat_index=3)
        upper = create_limb_object(f"UpperArm_{suffix}", bm, torso, (sh_x, 0.0, sh_z))

        el_z = sh_z - 0.29
        bm = bmesh.new()
        bm_sphere(bm, (0.0, 0.0, 0.0), (0.068, 0.068, 0.068), segs=14, rings=10, mat_index=3)
        bm_cyl(bm, (0.0, 0.0, -0.125), 0.058, 0.068, 0.23, segs=18, mat_index=0)
        bm_cyl(bm, (0.0, 0.0, -0.225), 0.063, 0.063, 0.032, segs=18, mat_index=2)
        fore = create_limb_object(f"Forearm_{suffix}", bm, upper, (sh_x, 0.0, el_z))

        wr_z = el_z - 0.245
        bm = bmesh.new()
        bm_box(bm, (0.0, -0.005, -0.045), (0.068, 0.082, 0.105), bevel=0.018, mat_index=0)
        bm_box(bm, (0.0, -0.025, -0.105), (0.058, 0.062, 0.055), bevel=0.012, mat_index=3)
        bm_box(bm, (-side_sign * 0.038, -0.035, -0.05), (0.026, 0.045, 0.055), bevel=0.008, mat_index=3)
        create_limb_object(f"Hand_{suffix}", bm, fore, (sh_x, 0.0, wr_z))

    # Legs
    for side_sign, suffix in ((1.0, "L"), (-1.0, "R")):
        hip_x = side_sign * 0.118
        hip_z = 0.89
        bm = bmesh.new()
        bm_sphere(bm, (0.0, 0.0, 0.0), (0.105, 0.105, 0.095), segs=16, rings=10, mat_index=0)
        bm_cyl(bm, (0.0, 0.0, -0.20), 0.092, 0.108, 0.38, segs=20, mat_index=0)
        bm_box(bm, (side_sign * 0.092, 0.0, -0.19), (0.028, 0.065, 0.26), bevel=0.008, mat_index=1)
        bm_box(bm, (0.0, -0.096, -0.375), (0.135, 0.065, 0.13), bevel=0.02, mat_index=3)
        thigh = create_limb_object(f"Thigh_{suffix}", bm, pelvis, (hip_x, 0.0, hip_z))

        knee_z = hip_z - 0.395
        bm = bmesh.new()
        bm_cyl(bm, (0.0, 0.0, -0.19), 0.082, 0.094, 0.37, segs=20, mat_index=0)
        bm_box(bm, (side_sign * 0.082, 0.0, -0.17), (0.024, 0.055, 0.22), bevel=0.006, mat_index=1)
        bm_cyl(bm, (0.0, 0.0, -0.345), 0.090, 0.088, 0.055, segs=18, mat_index=3)
        shin = create_limb_object(f"Shin_{suffix}", bm, thigh, (hip_x, 0.0, knee_z))

        ankle_z = knee_z - 0.365
        bm = bmesh.new()
        bm_box(bm, (0.0, -0.045, -0.072), (0.145, 0.285, 0.115), bevel=0.032, mat_index=0)
        bm_box(bm, (0.0, -0.048, -0.115), (0.155, 0.30, 0.030), bevel=0.008, mat_index=3)
        bm_box(bm, (0.0, -0.16, -0.075), (0.135, 0.06, 0.085), bevel=0.02, mat_index=2)
        create_limb_object(f"Boot_{suffix}", bm, shin, (hip_x, 0.0, ankle_z))

    # Transform all nodes to Unity-native (+Z forward, +Y up) before exporting without space transform
    for obj in bpy.data.objects:
        convert_node_to_y_up(obj)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = pelvis

    dst = os.path.join(UNITY_MESH_DIR, "SM_EVA_AstronautBody.fbx")
    bpy.ops.export_scene.fbx(
        filepath=dst,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_space_transform=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
    )
    print(f"[Meshes] Exported articulated astronaut rig: {dst}")


def main():
    generate_metallic_smoothness_maps()
    normalize_and_export_existing_meshes()
    build_eva_astronaut_body()
    print("[PrepareUnity] All PBR maps, normalized FBX meshes, and SM_EVA_AstronautBody completed.")


if __name__ == "__main__":
    main()
