extends Node3D
# Legless low-poly monkey used for both the player and the buddy. The model is made in
# Claude 3D Builds. Chest and arms are one skin that bends with bones, so the arms never
# come away from the body. Head and hands are separate. Give it a neck and two hands in
# world space, and the arms bend to fit.

# left joints from the neck in the resting model, which faces +Z; same points as in stl_to_glb.py
const SHOULDER := Vector3(0.15, -0.07, 0.0)
const ELBOW := Vector3(0.29, -0.311, -0.034)
const HAND_JOINT := Vector3(0.36, -0.658, -0.01)
const WRIST := Vector3(0, 0.047, 0.09)          # wrist from the palm, in hand space
const BODY_LENGTH := 0.52                       # neck to the bottom of the torso
const PALM_HEIGHT := 0.025                      # palm centre above the surface it rests on

static var material: StandardMaterial3D
static var face_material: StandardMaterial3D

var head: Node3D
var skeleton: Skeleton3D
var neck := Transform3D.IDENTITY
var hands := []
var rest := {}  # bone name: its frame in the resting model

func _init() -> void:
	if material == null:
		material = StandardMaterial3D.new()
		material.albedo_texture = load("res://models/body.png")
		material.roughness = 0.9
		face_material = StandardMaterial3D.new()
		face_material.albedo_texture = load("res://models/face.png")
		face_material.roughness = 0.85
	var model: Node3D = load("res://models/ape.glb").instantiate()
	skeleton = model.find_child("Skeleton3D")
	var skin: MeshInstance3D = skeleton.find_child("Skin")
	skeleton.get_parent().remove_child(skeleton)
	skeleton.owner = null
	skin.owner = null
	skeleton.transform = Transform3D.IDENTITY
	add_child(skeleton)
	skin.material_override = material
	skin.extra_cull_margin = 2.0  # the arms reach far outside the resting shape
	head = _take(model, "Head")
	var face := _take(model, "Face")
	face.material_override = face_material
	face.reparent(head, false)
	for side in ["L", "R"]:
		hands.append(_take(model, "Hand" + side))
		var m := Vector3(1.0 if side == "L" else -1.0, 1, 1)
		rest["Upper" + side] = _frame(SHOULDER * m, ELBOW * m, Vector3.FORWARD, 1.0)
		rest["Fore" + side] = _frame(ELBOW * m, HAND_JOINT * m, Vector3.FORWARD, 1.0)
	model.free()

func _take(model: Node, part: String) -> MeshInstance3D:
	var n: MeshInstance3D = model.find_child(part)
	n.get_parent().remove_child(n)
	n.owner = null
	add_child(n)
	n.material_override = material
	return n

# For the player: hides the head and tucks the neck into the chest, so neither blocks the view.
func hide_head() -> void:
	head.visible = false
	var b := skeleton.find_bone("Neck")
	skeleton.set_bone_global_pose(b, Transform3D(Basis(), Vector3(0, -0.055, 0)) * skeleton.get_bone_global_rest(b))

# Lets an arm hang when its controller is not tracked.
func hang_arm(i: int) -> void:
	var side := 1.0 if i == 0 else -1.0
	var spot := neck * Vector3(side * 0.27, -0.55, 0.12)
	pose_arm(i, Transform3D(neck.basis * Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, -1.2), spot))

# neck: where the neck is, with +Z out of the chest.
func pose_body(at: Transform3D) -> void:
	neck = at
	skeleton.global_transform = at

# hand: palm centre, fingers along -Z, back of the hand along +Y. i is 0 for left, 1 for right.
func pose_arm(i: int, hand: Transform3D) -> void:
	hands[i].global_transform = hand
	var side := 1.0 if i == 0 else -1.0
	var mirror := Vector3(side, 1, 1)
	# all arm maths is in the space of the body
	var to_body := neck.affine_inverse()
	var upper_length := SHOULDER.distance_to(ELBOW)
	var fore_length := ELBOW.distance_to(HAND_JOINT)
	var from := SHOULDER * mirror
	var wrist: Vector3 = to_body * (hand * WRIST)
	var line := wrist - from
	var dist := maxf(line.length(), 0.02)
	var dir := line / dist
	# a long reach stretches the arm a little instead of letting go of the hand
	var stretch := maxf(1.0, dist / (upper_length + fore_length))
	var a := upper_length * stretch
	var b := fore_length * stretch
	var along := clampf((a * a - b * b + dist * dist) / (2.0 * dist), -a, a)
	var bend := Vector3(side * 0.45, -0.35, -0.8)
	bend -= dir * bend.dot(dir)
	if bend.length() < 0.01:
		bend = dir.cross(Vector3.RIGHT)
	bend = bend.normalized()
	var elbow := from + dir * along + bend * sqrt(maxf(0.0, a * a - along * along))
	var s := "L" if i == 0 else "R"
	_bend("Upper" + s, _frame(from, elbow, bend, upper_length))
	_bend("Fore" + s, _frame(elbow, wrist, bend, fore_length))

# Moves one bone so that its resting frame lands on the new frame.
func _bend(bone: String, frame: Transform3D) -> void:
	var b := skeleton.find_bone(bone)
	skeleton.set_bone_global_pose(b, frame * rest[bone].affine_inverse() * skeleton.get_bone_global_rest(b))

# Frame of a limb: it runs along +Y with the elbow side on +Z. A length of 1 means no stretch.
func _frame(from: Vector3, to: Vector3, back: Vector3, length: float) -> Transform3D:
	var y := (to - from).normalized()
	var z := (back - y * back.dot(y)).normalized()
	var stretch := 1.0 if length == 1.0 else from.distance_to(to) / length
	return Transform3D(Basis(y.cross(z), y * stretch, z), from)
