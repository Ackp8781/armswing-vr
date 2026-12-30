extends Node3D
# Arm Swing VR: native OpenXR game for Quest.
# Hold a grip button and pump your arms to walk the way your head faces.
# Right thumbstick left/right snap-turns 30 degrees.

const MAX_SPEED := 4.5   # metres per second
const GAIN := 1.6        # arm speed to walk speed
const SMOOTH := 4.0      # how fast walk speed follows arm speed

var xr: XRInterface
var origin: XROrigin3D
var camera: XRCamera3D
var hands: Array[XRController3D] = []
var last_y := [null, null]
var speed := 0.0
var snap_ready := true
var robot: Node3D
var robot_parts := {}
var orbs: Array[MeshInstance3D] = []
var score := 0
var score_label: Label3D
var t := 0.0

func _ready() -> void:
	xr = XRServer.find_interface("OpenXR")
	if xr and xr.is_initialized():
		get_viewport().use_xr = true
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	else:
		push_warning("OpenXR not ready")
	_build_world()
	_build_player()
	robot = _build_robot()
	robot.position = Vector3(0, 0, -4)
	add_child(robot)

func _mat(c: Color, emit := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	if emit:
		m.emission_enabled = true
		m.emission = c
		m.emission_energy_multiplier = 2.0
	return m

func _mesh(mesh: Mesh, mat: Material, pos: Vector3, parent: Node) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	return mi

func _build_world() -> void:
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.53, 0.72, 0.91)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.7, 0.75, 0.8)
	e.ambient_light_energy = 0.6
	e.fog_enabled = true
	e.fog_light_color = Color(0.53, 0.72, 0.91)
	e.fog_density = 0.02
	env.environment = e
	add_child(env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 30, 0)
	sun.light_energy = 1.1
	add_child(sun)

	var ground := PlaneMesh.new()
	ground.size = Vector2(200, 200)
	_mesh(ground, _mat(Color(0.36, 0.6, 0.29)), Vector3.ZERO, self)

	var trunk_m := _mat(Color(0.48, 0.32, 0.19))
	var leaf_m := _mat(Color(0.18, 0.49, 0.2))
	var trunk := CylinderMesh.new(); trunk.top_radius = 0.15; trunk.bottom_radius = 0.2; trunk.height = 1.5
	var leaf := CylinderMesh.new(); leaf.top_radius = 0.0; leaf.bottom_radius = 1.0; leaf.height = 2.5
	var rng := RandomNumberGenerator.new(); rng.seed = 7
	for i in 80:
		var a := rng.randf() * TAU
		var r := 6.0 + rng.randf() * 50.0
		var p := Vector3(cos(a) * r, 0, sin(a) * r)
		_mesh(trunk, trunk_m, p + Vector3(0, 0.75, 0), self)
		_mesh(leaf, leaf_m, p + Vector3(0, 2.5, 0), self)

	var orb := SphereMesh.new(); orb.radius = 0.25; orb.height = 0.5
	var orb_m := _mat(Color(1, 0.8, 0.1), true)
	for i in 10:
		var a := rng.randf() * TAU
		var r := 5.0 + rng.randf() * 30.0
		orbs.append(_mesh(orb, orb_m, Vector3(cos(a) * r, 1.2, sin(a) * r), self))

func _build_player() -> void:
	origin = XROrigin3D.new()
	add_child(origin)
	camera = XRCamera3D.new()
	camera.position.y = 1.6
	origin.add_child(camera)
	score_label = Label3D.new()
	score_label.text = "Orbs: 0/10"
	score_label.position = Vector3(0, -0.25, -0.8)
	score_label.pixel_size = 0.001
	score_label.font_size = 48
	score_label.no_depth_test = true
	camera.add_child(score_label)
	var box := BoxMesh.new(); box.size = Vector3(0.05, 0.05, 0.12)
	for tracker in ["left_hand", "right_hand"]:
		var c := XRController3D.new()
		c.tracker = tracker
		origin.add_child(c)
		_mesh(box, _mat(Color(0.31, 0.82, 0.65)), Vector3.ZERO, c)
		hands.append(c)

func _build_robot() -> Node3D:
	var g := Node3D.new()
	var body := _mat(Color(0.95, 0.65, 0.25))
	var dark := _mat(Color(0.17, 0.18, 0.22))
	var glow := _mat(Color(0.31, 0.82, 0.65), true)
	var torso := CapsuleMesh.new(); torso.radius = 0.28; torso.height = 1.0
	_mesh(torso, body, Vector3(0, 0.75, 0), g)
	var head_m := SphereMesh.new(); head_m.radius = 0.26; head_m.height = 0.52
	var head := _mesh(head_m, body, Vector3(0, 1.38, 0), g)
	var visor := BoxMesh.new(); visor.size = Vector3(0.34, 0.12, 0.05)
	_mesh(visor, dark, Vector3(0, 0.02, 0.23), head)
	var eye := SphereMesh.new(); eye.radius = 0.04; eye.height = 0.08
	_mesh(eye, glow, Vector3(-0.08, 0.03, 0.26), head)
	_mesh(eye, glow, Vector3(0.08, 0.03, 0.26), head)
	var ant := CylinderMesh.new(); ant.top_radius = 0.015; ant.bottom_radius = 0.015; ant.height = 0.2
	_mesh(ant, dark, Vector3(0, 0.34, 0), head)
	var tip_m := SphereMesh.new(); tip_m.radius = 0.05; tip_m.height = 0.1
	robot_parts.tip = _mesh(tip_m, glow, Vector3(0, 0.46, 0), head)
	var limb := CapsuleMesh.new(); limb.radius = 0.07; limb.height = 0.54
	# arm pivots at shoulder so it can wave
	for side in [-1, 1]:
		var shoulder := Node3D.new(); shoulder.position = Vector3(0.38 * side, 1.05, 0); g.add_child(shoulder)
		_mesh(limb, dark, Vector3(0, -0.25, 0), shoulder)
		robot_parts["arm%d" % side] = shoulder
	var leg := CapsuleMesh.new(); leg.radius = 0.09; leg.height = 0.48
	_mesh(leg, dark, Vector3(-0.13, 0.2, 0), g)
	_mesh(leg, dark, Vector3(0.13, 0.2, 0), g)
	robot_parts.head = head
	return g

func _physics_process(dt: float) -> void:
	t += dt
	_arm_swing(dt)
	_update_robot(dt)
	_update_orbs()

func _arm_swing(dt: float) -> void:
	var gripping := false
	var motion := 0.0
	var count := 0
	var stick_x := 0.0
	for i in hands.size():
		var c := hands[i]
		if c.get_float("grip") > 0.5:
			gripping = true
		var sx: float = c.get_vector2("primary").x
		if abs(sx) > abs(stick_x):
			stick_x = sx
		# controller position is local to the origin, so walking itself does not count
		var y := c.position.y
		if last_y[i] != null:
			motion += abs(y - last_y[i])
			count += 1
		last_y[i] = y
	var target := 0.0
	if gripping and count > 0:
		target = min(MAX_SPEED, motion / dt * GAIN)
	speed += (target - speed) * min(1.0, dt * SMOOTH)
	if speed > 0.05:
		var fwd := -camera.global_transform.basis.z
		fwd.y = 0
		origin.global_position += fwd.normalized() * speed * dt
	if abs(stick_x) > 0.7 and snap_ready:
		_snap_turn(-sign(stick_x) * PI / 6)
		snap_ready = false
	if abs(stick_x) < 0.3:
		snap_ready = true

func _snap_turn(angle: float) -> void:
	# rotate around the head, not the origin, so the player does not slide
	var head := camera.global_position
	var t3 := origin.global_transform
	t3.origin -= head
	t3 = t3.rotated(Vector3.UP, angle)
	t3.origin += head
	origin.global_transform = t3

func _update_robot(dt: float) -> void:
	var head := camera.global_position
	var to_p := head - robot.global_position
	to_p.y = 0
	var dist := to_p.length()
	if dist > 0.01:
		robot.rotation.y = atan2(to_p.x, to_p.z)
	if dist > 2.5:
		robot.global_position += to_p.normalized() * min(dist - 2.5, 3.0 * dt)
	robot.position.y = abs(sin(t * 3.0)) * 0.05
	robot_parts.arm1.rotation.z = sin(t * 6.0) * 0.6 + 2.2
	robot_parts.head.rotation.y = sin(t * 1.5) * 0.3

func _update_orbs() -> void:
	var head := camera.global_position
	for o in orbs:
		if not o.visible:
			continue
		o.position.y = 1.2 + sin(t * 2.0 + o.position.x) * 0.15
		var flat := o.global_position
		flat.y = head.y
		if flat.distance_to(head) < 0.8:
			o.visible = false
			score += 1
			score_label.text = "Orbs: %d/10" % score
