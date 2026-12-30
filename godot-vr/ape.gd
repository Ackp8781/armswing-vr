extends Node3D
# Legless low-poly ape used for both the player and the buddy. The model is made in
# Claude 3D Builds. Each part is posed in world space: give it a neck and two hands,
# and the arms bend to fit.

const SHOULDER := Vector3(0.195, -0.07, 0.005)  # left shoulder from the neck; the model faces +Z
const WRIST := Vector3(0, 0.047, 0.09)          # wrist from the palm, in hand space
const UPPER := 0.281                            # arm bone lengths in metres
const FORE := 0.319
const BODY_LENGTH := 0.52                       # neck to the bottom of the torso
const PALM_HEIGHT := 0.025                      # palm centre above the surface it rests on

static var material: StandardMaterial3D
static var face_material: StandardMaterial3D

var head: Node3D
var body: Node3D
var hands := []
var upper := []
var fore := []

func _init() -> void:
	if material == null:
		material = StandardMaterial3D.new()
		material.vertex_color_use_as_albedo = true  # colours are stored in the model
		material.roughness = 0.9
		face_material = StandardMaterial3D.new()
		face_material.albedo_texture = load("res://models/face.png")
		face_material.roughness = 0.85
	var model: Node3D = load("res://models/ape.glb").instantiate()
	body = _take(model, "Body")
	head = _take(model, "Head")
	var face := _take(model, "Face")
	face.material_override = face_material
	face.reparent(head, false)
	for side in ["L", "R"]:
		hands.append(_take(model, "Hand" + side))
		upper.append(_take(model, "Upper" + side))
		fore.append(_take(model, "Fore" + side))
	model.free()

func _take(model: Node, part: String) -> MeshInstance3D:
	var n: MeshInstance3D = model.find_child(part)
	n.get_parent().remove_child(n)
	n.owner = null
	add_child(n)
	n.material_override = material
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
