extends SceneTree
# Saves the code-built look of the fixed props as editable models: assets/props/<Name>.glb.
# Once a file is there, the prop uses it instead of its code meshes (see Prop.UseModel, Assets.cs and assets/README.md).
# Never overwrites: delete a .glb to export it again from code.
# Usage: godot-mono --headless --path . --script tools/export_props.gd   (then --import, so the game can load them)

# Props whose look never changes. Left out: ones built from settings, seasons, state or random seeds
# (Rock, TownTree, TownGround, MineFloor, FarmPlot, FestivalBooth, Maker, CraftStation, Portal, ...), and
# MerchantCart, which builds nothing outside the editor on days the merchant is away.
const PROPS = ["AnimalPen", "ArenaSign", "FishingSpot", "FlowerPatch", "Mailbox", "MuseumBoard",
	"RequestBoard", "SellCrate", "ShopStall", "TownFountain"]
const DIR = "res://assets/props/"

func _init():
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(DIR))
	await process_frame
	for name in PROPS:
		var path = DIR + name + ".glb"
		if FileAccess.file_exists(path):
			print("keep   ", path)
			continue
		var prop: Node3D = load("res://scripts/world/%s.cs" % name).new()
		root.add_child(prop)
		await process_frame
		var out = Node3D.new()
		out.name = name
		var n = copy_looks(prop, prop, out, 0)
		if n == 0:
			print("skip   %s: built no meshes" % name)
			prop.free()
			out.free()
			continue
		root.add_child(out)
		var doc = GLTFDocument.new()
		var state = GLTFState.new()
		var err = doc.append_from_scene(out, state)
		if err == OK:
			err = doc.write_to_filesystem(state, ProjectSettings.globalize_path(path))
		print("%s %s (%d meshes)" % ["wrote " if err == OK else "FAILED", path, n])
		prop.free()
		out.free()
	quit()

# Copies every look mesh (not inside a collider) as an ArrayMesh with a plain material the glTF exporter understands:
# the toon albedo as its color, named "noline" when the code mesh had no outline.
func copy_looks(prop: Node3D, n: Node, out: Node3D, count: int) -> int:
	for c in n.get_children():
		if c is CollisionObject3D:
			continue
		if c is MeshInstance3D and c.mesh is PrimitiveMesh:
			var toon: ShaderMaterial = c.mesh.material
			var mat = StandardMaterial3D.new()
			mat.albedo_color = toon.get_shader_parameter("albedo")
			mat.resource_name = "toon" if toon.next_pass else "noline"
			var mesh = ArrayMesh.new()
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, c.mesh.get_mesh_arrays())
			mesh.surface_set_material(0, mat)
			var mi = MeshInstance3D.new()
			mi.name = "part%d" % count
			mi.mesh = mesh
			mi.transform = prop.global_transform.affine_inverse() * c.global_transform
			out.add_child(mi)
			count += 1
		count = copy_looks(prop, c, out, count)
	return count
