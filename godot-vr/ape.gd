extends Node3D
# Legless chimpanzee used for both the player and the buddy. The model is made in
# Claude 3D Builds; hair strands are real geometry. Each part is posed in world space:
# give it a neck and two hands, and the arms bend to fit.

const SHOULDER := Vector3(0.195, -0.07, 0.005)  # left shoulder from the neck; the model faces +Z
const WRIST := Vector3(0, 0.047, 0.09)          # wrist from the palm, in hand space
const UPPER := 0.281                            # arm bone lengths in metres
const FORE := 0.319
const BODY_LENGTH := 0.52                       # neck to the bottom of the torso
const PALM_HEIGHT := 0.025                      # palm centre above the surface it rests on

const FUR_SHADER := "
shader_type spatial;
render_mode cull_disabled;
// Each strip of geometry carries a small lock of hair. UV.x runs across it.
void fragment() {
	// Light both sides like the outside of the coat.
	if (!FRONT_FACING) NORMAL = -NORMAL;
	float lock = 0.75 + 0.35 * sin(UV.x * 19.0) * sin(UV.x * 43.0 + 1.3);
	ALBEDO = COLOR.rgb * lock;
	ROUGHNESS = 0.62;
	SPECULAR = 0.12;
}"

static var materials := {}

var head: Node3D
var body: Node3D
var hands := []
var upper := []
var fore := []

func _init() -> void:
	if materials.is_empty():
		_make_materials()
	var model: Node3D = load("res://models/chimp.glb").instantiate()
	body = _take(model, "Body")
	head = _take(model, "Head")
	for side in ["L", "R"]:
		hands.append(_take(model, "Hand" + side))
		upper.append(_take(model, "Upper" + side))
		fore.append(_take(model, "Fore" + side))
	model.free()

static func _make_materials() -> void:
	var fur := ShaderMaterial.new()
	fur.shader = Shader.new()
	fur.shader.code = FUR_SHADER
	var skin := StandardMaterial3D.new()
	skin.vertex_color_use_as_albedo = true
	skin.roughness = 0.5
	skin.metallic_specular = 0.4
	# fine leathery creases
	var n := FastNoiseLite.new()
	n.noise_type = FastNoiseLite.TYPE_CELLULAR
	n.cellular_return_type = FastNoiseLite.RETURN_DISTANCE2_SUB
	n.frequency = 0.06
	var tex := NoiseTexture2D.new()
	tex.width = 256; tex.height = 256
	tex.seamless = true
	tex.as_normal_map = true
	tex.bump_strength = 6.0
	tex.noise = n
	skin.normal_enabled = true
	skin.normal_texture = tex
	skin.normal_scale = 0.45
	skin.uv1_triplanar = true
	skin.uv1_scale = Vector3.ONE * 22.0
	var eye := StandardMaterial3D.new()
	eye.vertex_color_use_as_albedo = true
	eye.roughness = 0.12
	eye.metallic_specular = 0.35
	materials = {"fur": fur, "skin": skin, "eye": eye}

func _take(model: Node, part: String) -> Node3D:
	var n: MeshInstance3D = model.find_child(part)
	n.get_parent().remove_child(n)
	n.owner = null
	add_child(n)
	for i in n.mesh.get_surface_count():
		n.set_surface_override_material(i, materials[n.mesh.surface_get_material(i).resource_name])
	return n

func show_arm(i: int, on: bool) -> void:
	for part in [hands[i], upper[i], fore[i]]:
		part.visible = on

# neck: where the neck is, with +Z out of the chest.
func pose_body(neck: Transform3D) -> void:
	body.global_transform = neck

# hand: palm centre, fingers along -Z, back of the hand along +Y. i is 0 for left, 1 for right.
func pose_arm(i: int, hand: Transform3D) -> void:
	hands[i].global_transform = hand
	var side := 1.0 if i == 0 else -1.0
	var from: Vector3 = body.global_transform * (SHOULDER * Vector3(side, 1, 1))
	var wrist: Vector3 = hand * WRIST
	var line := wrist - from
	var dist := maxf(line.length(), 0.02)
	var dir := line / dist
	# a long reach stretches the arm a little instead of letting go of the hand
	var stretch := maxf(1.0, dist / (UPPER + FORE))
	var a := UPPER * stretch
	var b := FORE * stretch
	var along := clampf((a * a - b * b + dist * dist) / (2.0 * dist), -a, a)
	var bend: Vector3 = body.global_basis * Vector3(side * 0.45, -0.35, -0.8)
	bend -= dir * bend.dot(dir)
	if bend.length() < 0.01:
		bend = dir.cross(Vector3.RIGHT)
	bend = bend.normalized()
	var elbow := from + dir * along + bend * sqrt(maxf(0.0, a * a - along * along))
	_place(upper[i], from, elbow, bend, UPPER)
	_place(fore[i], elbow, wrist, bend, FORE)

# Limb meshes run along their own +Y, with the elbow side on +Z.
func _place(limb: Node3D, from: Vector3, to: Vector3, back: Vector3, length: float) -> void:
	var y := (to - from).normalized()
	var z := (back - y * back.dot(y)).normalized()
	limb.global_transform = Transform3D(Basis(y.cross(z), y * from.distance_to(to) / length, z), from)
