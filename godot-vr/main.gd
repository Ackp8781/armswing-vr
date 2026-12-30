extends Node3D
# Arm Swing VR: native OpenXR game for Quest.
# Swing both arms like jogging to walk the way your head faces.
# Left thumbstick also walks. Right thumbstick left/right snap-turns 30 degrees.

const VERSION_CODE := 3  # keep in step with version/code in export_presets.cfg
const UPDATE_URL := "https://ackp8781.github.io/armswing-vr/version.json"
const MAX_SPEED := 4.5   # metres per second
const GAIN := 2.5        # arm speed to walk speed
const SMOOTH := 5.0      # how fast walk speed follows arm speed
const SWING_DEADZONE := 0.3  # arm speed in m/s below which you stand still

var update_label: Label3D
var update_url := ""
var a_was_down := false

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
	_check_for_update()

# Asks the website for the newest version. If newer, shows a notice;
# pressing A opens the APK download, which installs over this app and keeps it.
func _check_for_update() -> void:
	update_label = Label3D.new()
	update_label.position = Vector3(0, -0.35, -0.8)
	update_label.pixel_size = 0.001
	update_label.font_size = 36
	update_label.modulate = Color(1, 0.85, 0.2)
	update_label.no_depth_test = true
	camera.add_child(update_label)
	var req := HTTPRequest.new()
	add_child(req)
	req.request_completed.connect(func(result, code, _h, body):
		if result != HTTPRequest.RESULT_SUCCESS or code != 200:
			return
		var info = JSON.parse_string(body.get_string_from_utf8())
		if info is Dictionary and int(info.get("code", 0)) > VERSION_CODE:
			update_url = str(info.get("apk", ""))
			update_label.text = "Update %s available - press A to download" % info.get("name", ""))
	req.request(UPDATE_URL)

func _poll_update_button() -> void:
	if update_url == "":
		return
	for c in hands:
		if c.tracker == "right_hand":
			var down := c.is_button_pressed("ax_button")
			if down and not a_was_down:
				OS.shell_open(update_url)
			a_was_down = down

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
	_poll_update_button()
	_update_robot(dt)
	_update_orbs()

func _arm_swing(dt: float) -> void:
	# Swing both arms like jogging: no button needed.
	# Each hand is measured relative to the head, so head bob and walking do not count.
	var motion := 0.0
	var count := 0
	var stick_x := 0.0
	var stick_move := Vector2.ZERO
	for i in hands.size():
		var c := hands[i]
		if not c.get_has_tracking_data():
			last_y[i] = null
			continue
		var stick: Vector2 = c.get_vector2("primary")
		if c.tracker == "right_hand":
			stick_x = stick.x
		else:
			stick_move = stick
		var rel: Vector3 = c.position - camera.position
		if last_y[i] != null:
			motion += (rel - last_y[i]).length()
			count += 1
		last_y[i] = rel
	var arm_speed := 0.0
	if count > 0:
		arm_speed = motion / count / dt
	var target := 0.0
	if arm_speed > SWING_DEADZONE:
		target = min(MAX_SPEED, (arm_speed - SWING_DEADZONE) * GAIN)
	speed += (target - speed) * min(1.0, dt * SMOOTH)
	var fwd := -camera.global_transform.basis.z
	fwd.y = 0
	fwd = fwd.normalized()
	if speed > 0.05:
		origin.global_position += fwd * speed * dt
	# Left thumbstick: backup smooth walking
	if stick_move.length() > 0.2:
		var right := fwd.cross(Vector3.UP)
		origin.global_position += (fwd * stick_move.y + right * stick_move.x) * 2.5 * dt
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
